"""대전맵(cf1~cf5)을 도시 전투맵으로 쓰기 위한 보조 파일 만들기.

  python cfclone.py            export/cfcity/cfN/ 에 MidMap.bin(전장 확인 지도)·icons.json(거점 아이콘 사각형)·미리보기 생성

대전맵에는 중간맵이 없어서 원화를 줄여 만든다(중간맵 화소 (mx,my) = 원화 (312+mx/0.205, 546+my/0.205)).
아이콘 사각형: [0] 공격 측 본진, [1] 수비 측 본진, [2~7] 거점(파일 순서), 뒤 4개는 성문 표지(대전맵엔 없음).
"""
import json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import s12map, newmap

OUT = os.path.join(newmap.HERE, '..', 'export', 'cfcity')
SC = 0.205


def make(g, b):
    ids = newmap.source_ids(g, 'cf%d' % b)
    d = os.path.join(OUT, 'cf%d' % b)
    os.makedirs(d, exist_ok=True)
    col = s12map.rgb565_to_img(g.read(ids['Color']))
    box = (312, 546, 312 + 512 / SC, 546 + 354 / SC)
    small = np.asarray(col.crop(tuple(int(round(x)) for x in box)).resize((512, 354), Image.LANCZOS)).astype(float) * 0.93
    a = np.zeros((512, 512, 4), np.uint8)
    a[:354, :, :3] = small.clip(0, 255)[:, :, ::-1]            # BGRA
    a[:354, :, 3] = 255
    head = g.read(g.tbl['MidMap'][30])[:44]
    open(os.path.join(d, 'MidMap.bin'), 'wb').write(head + a.tobytes())

    obj = g.read(ids['ObjS12'])
    n = struct.unpack_from('<I', obj, 8)[0]
    recs = [struct.unpack_from('<16i', obj, 12 + i * 64) for i in range(n)]
    st = g.read(ids['Stage'])
    H = np.frombuffer(st, '<f4', 257 * 257, 16).reshape(257, 257)

    def rect(r):
        cx = (r[4] + r[8] / 2 - 312) * SC
        cy = (r[5] + r[10] / 2 - 546) * SC
        return [int(round(cx - 36)), int(round(cy - 36)), 72, 64]
    bases, pts = [], []
    for r in recs:
        site = (r[2], r[3])
        if r[1] in (0, 1, 8, 9, 10, 11):
            if site not in [s for s, _ in bases]:
                bases.append((site, r))
        elif 2 <= r[1] <= 7 or 83 <= r[1] <= 94:
            if site not in [s for s, _ in pts]:
                pts.append((site, r))
    assert len(bases) == 2 and len(pts) <= 6, (len(bases), len(pts))
    h0, h1 = (float(H[s[0], s[1]]) for s, _ in bases)
    dfn, atk = (bases[0], bases[1]) if int(h0) >= int(h1) else (bases[1], bases[0])   # 엔진: 높은 쪽(같으면 첫째)이 [+0x7ffe0]
    rects = [rect(atk[1]), rect(dfn[1])] + [rect(r) for _, r in pts]
    rects += [[0, 0, 72, 64]] * (8 - len(rects)) + [[0, 0, 60, 20]] * 4
    icons = [x for r in rects for x in r]
    json.dump(icons, open(os.path.join(d, 'icons.json'), 'w'))
    pv = Image.fromarray(a[:354, :, 2::-1].copy())
    dr = ImageDraw.Draw(pv)
    for i, r in enumerate(rects[:2 + len(pts)]):
        dr.rectangle([r[0], r[1], r[0] + r[2], r[1] + r[3]], outline=[(255, 60, 60), (60, 120, 255)][i] if i < 2 else (255, 255, 0))
    pv.save(os.path.join(d, 'preview.png'))
    print('cf%d' % b, s12map.NAMES[44 + b], '본진 높이 %.0f/%.0f' % (h0, h1), '거점 %d' % len(pts), '레코드 %d' % n)
    return pv


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    g = s12map.Game()
    pvs = [make(g, b) for b in range(1, 6)]
    sheet = Image.new('RGB', (512 * 3 + 20, 354 * 2 + 10), (30, 30, 30))
    for i, p in enumerate(pvs):
        sheet.paste(p, ((i % 3) * 522, (i // 3) * 364))
    sheet.save(os.path.join(OUT, 'sheet.png'))
