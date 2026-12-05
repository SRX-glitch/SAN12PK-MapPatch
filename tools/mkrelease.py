"""배포용 패치 묶음 만들기 — 게임 자료를 넣지 않고, 받는 사람의 게임 파일에서 조립하게 한다.

  python mkrelease.py <출력 폴더>

newmaps.json 의 각 파일을 «원본 아카이브의 어느 파일 + 어떤 변경»으로 풀어 적는다.
  copy    원본 그대로
  runs    원본 + 바뀐 구간 목록(u32 위치, u32 길이, 바이트…)  — 크기가 같은 파일
  lzpapp  원본 LZP2 압축열 뒤에 «그대로 복사» 토큰으로 꼬리를 덧붙임  — 깊이 그림을 추가한 스프라이트 파일
  file    통째로 넣음(새로 만든 중간맵, 물체 배치표)
적용기(patch.ps1)가 같은 조립을 하고 SHA1 로 원본·결과를 모두 확인한다.
"""
import hashlib, json, os, struct, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import s12map, newmap, lzp2

sha = lambda b: hashlib.sha1(b).hexdigest()
TARGETS = ['San12PK CostModZ.exe', 'San12PK.exe']      # 와룡패치판, 일본판 PK 1.0.0.7


def lzp_end(b):
    """LZP2 압축열의 끝 표시(0) 위치"""
    i = 16
    while True:
        c = b[i]
        if c == 0:
            return i
        i += 2 if c & 0x80 else 3 if c & 0x40 else 1 + c


def lzp_append(b, tail):
    e = lzp_end(b)
    out = bytearray(b[:e])
    for k in range(0, len(tail), 63):
        c = tail[k:k + 63]
        out.append(len(c)); out += c
    out.append(0)
    struct.pack_into('<II', out, 8, struct.unpack_from('<I', b, 8)[0] + len(tail), len(out) - 16)
    return bytes(out)


def runs(old, new, gap=16):
    x = np.flatnonzero(np.frombuffer(old, np.uint8) != np.frombuffer(new, np.uint8)).tolist()
    out, s, p = bytearray(), None, None
    for i in x + [None]:
        if s is not None and (i is None or i - p > gap):
            out += struct.pack('<II', s, p + 1 - s) + new[s:p + 1]; s = None
        if i is not None:
            if s is None: s = i
            p = i
    return bytes(out)


def main(out):
    os.makedirs(os.path.join(out, 'data'), exist_ok=True)
    exe0 = os.path.join(newmap.ORIG, TARGETS[0])
    s12map.EXE = exe0
    g = s12map.Game()
    cfg = {int(k): v for k, v in json.load(open(newmap.CFG, encoding='utf-8')).items()}
    lines, blobs = [], []
    for v, c in sorted(cfg.items()):
        src = newmap.source_ids(g, c.get('clone', v))
        for t in newmap.TYPES:
            name = 'v%02d_%s.bin' % (v, t)
            if src[t] is None:
                new = open(c[t], 'rb').read()
                op, arc, idx, s0, data = 'file', '-', 0, '-', new
            else:
                path, _, _ = g.locate(src[t])
                arc = os.path.basename(path)
                idx = src[t] - g.base[g.arch.index(arc)]
                old = g.read(src[t]); s0 = sha(old)
                if t not in c:
                    new, op, data = old, 'copy', None
                else:
                    new = s12map.img_to_rgb565(Image.open(c[t])) if t == 'Color' else open(c[t], 'rb').read()
                    if new == old:
                        op, data = 'copy', None
                    elif len(new) == len(old):
                        op, data = 'runs', runs(old, new)
                    elif t == 'ObjLZP':
                        uo, un = lzp2.unpack(old), lzp2.unpack(new)
                        assert un[:len(uo)] == uo
                        op, data = 'lzpapp', un[len(uo):]
                        new = lzp_append(old, data)
                        assert lzp2.unpack(new) == un
                    else:
                        op, arc, idx, s0, data = 'file', '-', 0, '-', new
            if data is None:
                name = '-'
            else:
                open(os.path.join(out, 'data', name), 'wb').write(data)
            lines.append('E\t%s\t%s\t%d\t%s\t%s\t%s\t%d\t%s' % (op, arc, idx, s0, sha(new), name, len(new), new[:8].hex()))
            blobs.append(new)
    # 기준 아카이브(newmap.py 와 같은 배치)와 exe 는 게임 폴더 밖에 만들어 대조용으로 쓴다
    ref = os.path.join(out, '..', '_ref')
    os.makedirs(ref, exist_ok=True)
    full = blobs + [b''] * (newmap.NPAD - len(blobs))
    hdr = 16 + 8 * len(full)
    pos = (hdr + 15) & ~15
    tab, body = [], []
    for b in full:
        tab.append((pos, len(b))); p = (-len(b)) & 15
        body.append(b + bytes(p)); pos += len(b) + p
    arcb = b'LINK' + struct.pack('<3I', len(full), 1, 0) + b''.join(struct.pack('<II', *t) for t in tab)
    arcb += bytes(((hdr + 15) & ~15) - hdr) + b''.join(body)
    open(os.path.join(ref, 'resfiles_newmap.bin'), 'wb').write(arcb)
    # 실행 파일: 판마다 따로 패치 기록을 만든다. 길이가 달라지는 판(구역을 덧붙이는 일본판)은
    # 긴 쪽에 맞춰 0 으로 채운 뒤 비교한다 — 첫 줄 «L 원본길이 결과길이».
    newmap.OUT = ref
    os.makedirs(os.path.join(ref, 'nm'), exist_ok=True)
    newmap.ARC = os.path.join(ref, 'nm', 'resfiles_newmap.bin')   # 이름이 exe 에 들어가므로 같은 이름으로
    head = ['NPAD\t%d' % newmap.NPAD, 'ARC\t' + sha(arcb)]
    x = []
    for k, name in enumerate(TARGETS):
        newmap.EXE = os.path.join(newmap.ROOT, name)
        newmap.build()
        a = open(os.path.join(newmap.ORIG, name), 'rb').read(); b = open(os.path.join(ref, name), 'rb').read()
        L = max(len(a), len(b))
        pa, pb = a + bytes(L - len(a)), b + bytes(L - len(b))
        xs = np.flatnonzero(np.frombuffer(pa, np.uint8) != np.frombuffer(pb, np.uint8)).tolist()
        pr, s, p = ['L %d %d' % (len(a), len(b))], None, None
        for i in xs + [None]:
            if s is not None and (i is None or i - p > 8):
                pr.append('%x %s %s' % (s, pa[s:p + 1].hex(), pb[s:p + 1].hex())); s = None
            if i is not None:
                if s is None: s = i
                p = i
        pf = 'exe_patch_%d.txt' % k
        open(os.path.join(out, 'data', pf), 'w', newline='\r\n').write('\n'.join(pr) + '\n')
        head.append('T\t%s\t%s\t%s\t%s' % (name, sha(a), sha(b), pf))
        x += xs
    open(os.path.join(out, 'data', 'manifest.txt'), 'w', newline='\r\n').write('\n'.join(head + lines) + '\n')
    # 적용기·배치 파일·안내문(Windows PowerShell 5.1 이 한글을 읽도록 BOM 을 붙인다)
    tpl = os.path.join(newmap.HERE, 'release_template')
    for f in os.listdir(tpl):
        b = open(os.path.join(tpl, f), 'rb').read()
        if f.endswith(('.ps1', '.txt')):
            t = b.decode('utf-8-sig').replace('\r\n', '\n').replace('\n', '\r\n')
            b = b'\xef\xbb\xbf' + t.encode('utf-8')
        open(os.path.join(out, f), 'wb').write(b)
    sys.stdout.reconfigure(encoding='utf-8')
    from collections import Counter
    print('항목 %d개' % len(lines), dict(Counter(l.split('\t')[1] for l in lines)), 'exe 변경 %d바이트' % len(x))
    print('data 폴더 크기 %.2f MB' % (sum(os.path.getsize(os.path.join(out, 'data', f)) for f in os.listdir(os.path.join(out, 'data'))) / 2**20))


if __name__ == '__main__':
    main(sys.argv[1])
