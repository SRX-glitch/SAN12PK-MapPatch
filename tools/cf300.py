"""이식한 대전맵(cf1~cf4)에 병법진(«300진», 거점 종류 0, 물체 83~86) 하나씩 추가.
  python cf300.py        export/cfcity/cfN/ 에 ObjS12.bin·ObjLZP.bin·Stage.bin·icons300.json·with300.png, newmaps.json 갱신
그림은 진양(변형 6)의 거점A 레코드 4장(스프라이트·깊이 그림)을 옮겨 쓴다. 거점 터 = 레코드 칸에서 6×6칸, 지형 3.
자리는 수비 본진에서 공격 본진 쪽으로 FRAC 만큼 간 곳에 가장 가까운 «평지 8×8»."""
import json, os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import s12map, newmap, lzp2, mkxy
from mkxy import ZD, ZH

g = s12map.Game()
OUT = os.path.join(newmap.HERE, '..', 'export', 'cfcity')
CITY = {1: 31, 2: 33, 3: 30, 4: 32}
FRAC = float(os.environ.get('FRAC', 0.38))
POS = json.loads(os.environ.get('POS', '{}'))            # {"1": [x, y]} 256격자 칸으로 강제
SRC_V, SRC_CELL = 6, (119, 99)

def P(cx, cy, h):
    r, c = mkxy.project(cx * 50.0, cy * 50.0, h); return 2 * c, 2 * r

def load_src():
    obj = g.read(0x6b2 + g.fbase[SRC_V]); n = struct.unpack_from('<I', obj, 8)[0]
    recs = [struct.unpack_from('<16i', obj, 12 + i * 64) for i in range(n)]
    C, D = lzp2.split(lzp2.unpack(g.read(0x697 + g.fbase[SRC_V])), n)
    st = g.read(0x45c + g.fbase[SRC_V]); H = np.frombuffer(st, '<f4', 257 * 257, 16).reshape(257, 257)
    rs = [r for r in recs if (r[2], r[3]) == SRC_CELL and 83 <= r[1] <= 86]; assert len(rs) == 4
    px, py = P(SRC_CELL[0], SRC_CELL[1], float(H[SRC_CELL]))
    return [(r, C[r[12]], D[r[0]], r[4] - px, r[5] - py) for r in rs], float(H[SRC_CELL])

def make(b, src, h_src):
    ids = newmap.source_ids(g, 'cf%d' % b); d = os.path.join(OUT, 'cf%d' % b)
    obj = g.read(ids['ObjS12']); n = struct.unpack_from('<I', obj, 8)[0]
    recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
    st = bytearray(g.read(ids['Stage'])); H = np.frombuffer(bytes(st), '<f4', 257 * 257, 16).reshape(257, 257)
    o = 16 + 257 * 257 * 4 + 8
    cell = np.frombuffer(bytes(st[o:]), np.uint8).reshape(256, 256, 4).copy(); ty = cell[..., 2]
    bases, pts = [], []
    for r in recs:
        s = (r[2], r[3])
        if r[1] in (0, 1) and s not in bases: bases.append(s)
        if 2 <= r[1] <= 7 and s not in pts: pts.append(s)
    h0, h1 = (float(H[s]) for s in bases)
    dfn, atk = (bases[0], bases[1]) if int(h0) >= int(h1) else (bases[1], bases[0])
    if str(b) in POS: cx, cy = POS[str(b)]
    else:
        tx, ty_ = dfn[0] + 3 + FRAC * (atk[0] - dfn[0]), dfn[1] + 3 + FRAC * (atk[1] - dfn[1])
        best = None
        for x in range(66, 184):
            for y in range(66, 184):
                blk = ty[x - 1:x + 7, y - 1:y + 7]; hb = H[x - 1:x + 8, y - 1:y + 8]
                if (blk == 4).all() and hb.max() - hb.min() < 2:
                    far = min(np.hypot(x - s[0], y - s[1]) for s in pts + bases)
                    if far < 14: continue
                    dd = np.hypot(x + 3 - tx, y + 3 - ty_)
                    if best is None or dd < best[0]: best = (dd, x, y)
        assert best, '자리 없음'; cx, cy = best[1], best[2]
    hn = float(H[cx, cy])
    print('cf%d(변형 %d): 수비 %s 공격 %s 기존 거점 %d개 → 300진 칸 (%d,%d) 높이 %.0f' % (b, CITY[b], dfn, atk, len(pts), cx, cy, hn))
    assert len(pts) < 6
    C, D = lzp2.split(lzp2.unpack(g.read(ids['ObjLZP'])), n)
    C, D = list(C), list(D)
    px, py = P(cx, cy, hn)
    dz = int(round(ZD * ((cx - SRC_CELL[0]) - (cy - SRC_CELL[1])) * 50 - ZH * (hn - h_src)))
    col = s12map.rgb565_to_img(g.read(ids['Color'])).convert('RGB')
    newrecs = []
    for r, c_, d_, ox, oy in src:
        q = list(r); q[0] = len(recs) + len(newrecs); q[2], q[3] = cx, cy
        q[4], q[5] = int(round(px + ox)), int(round(py + oy)); q[12] = len(C)
        C.append(c_); dm = d_.astype(np.int64); D.append(np.where(dm > 0, dm + dz, 0).astype('<u4'))
        newrecs.append(q)
    recs += newrecs
    q = newrecs[0]; im = Image.fromarray(np.ascontiguousarray(src[0][1][..., [2, 1, 0, 3]]))
    col.paste(im, (q[4], q[5]), im)
    col.crop((max(0, q[4] - 500), max(0, q[5] - 400), q[4] + 740, q[5] + 600)).save(os.path.join(d, 'with300.png'))
    col.resize((768, 672), Image.LANCZOS).save(os.path.join(d, 'with300_all.png'))
    cell[cx:cx + 6, cy:cy + 6, 2] = 3
    st[o:] = cell.tobytes()
    files = {'ObjS12': obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs),
             'ObjLZP': lzp2.pack(lzp2.join(C, D)), 'Stage': bytes(st)}
    cfgp = os.path.join(newmap.HERE, '..', 'newmaps.json'); cfg = json.load(open(cfgp, encoding='utf-8'))
    e = cfg[str(CITY[b])]
    for k, bb in files.items():
        p = os.path.abspath(os.path.join(d, k + '.bin')); open(p, 'wb').write(bb); e[k] = p.replace(os.sep, '/')
    icons = json.load(open(os.path.join(d, 'icons.json')))
    SC = 0.205
    icons[4 * (2 + len(pts)):4 * (3 + len(pts))] = [int(round((q[4] + q[8] / 2 - 312) * SC - 36)), int(round((q[5] + q[10] / 2 - 546) * SC - 36)), 72, 64]
    e['Icons'] = icons
    e['LzpDonor'] = SRC_V
    e['Kyoten'] = [9] * len(pts) + [0] + [-1] * (5 - len(pts))
    json.dump(cfg, open(cfgp, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)

if __name__ == '__main__':
    src, hs = load_src()
    for b in (1, 2, 3, 4): make(b, src, hs)
