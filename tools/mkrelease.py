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
import s12map, newmap, lzp2, exemap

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


def generic_record(cfg, ref):
    """판과 무관한 패치 기록(generic.txt 의 줄 목록).

    newmap.patch_ops 를 가짜 주소로 두 번 돌려, 기록된 값 가운데 어느 것이 «빈 구역 기준»(c), «코드 자리 기준»(s),
    «자료 표 기준»(p) 주소인지 가려낸다. 적용기는 대상 exe 에서 코드 자리를 서명으로, 자료 표를 내용으로 찾아
    같은 변경을 다시 만든다."""
    newid, k = {}, 0
    for v, c in sorted(cfg.items()):
        for t in newmap.TYPES:
            newid[v, t] = newmap.ARC_BASE + k; k += 1
    CB, SB, PB = (0x10000000, 0x50000000), (0x20000000, 0x70000000), (0x30000000, 0x40000000)
    runs_ = []
    syms = []
    for r in range(2):
        puts, chks = [], []

        def C(va, r=r):
            if va not in syms:
                syms.append(va)
            return SB[r] + 0x100 * syms.index(va)
        names, tbl, info = PB[r], PB[r] + 0x10000, PB[r] + 0x20000
        base = names + 4 * 17 + 4
        P = dict(NAMEPTR16=names + 64, BASE16=base + 64, BASE_END=base + 68, BASETBL=tbl - 180, INFOTBL=info,
                 Color=tbl + 20, XY=tbl + 220, Z=tbl + 420, MiniMap=tbl + 620, MidMap=tbl + 804)
        newmap.patch_ops(lambda va, data: puts.append((va, bytes(data))), lambda va, old: chks.append((va, old)),
                         C, P, CB[r], cfg, newid, False)
        runs_.append((puts, chks))

    def cls(val, r):
        val &= 0xffffffff
        if CB[r] <= val < CB[r] + 0x10000:
            return 'c', 0, val - CB[r]
        if SB[r] <= val < SB[r] + 0x100 * len(syms):
            return 's', (val - SB[r]) >> 8, (val - SB[r]) & 0xff
        if PB[r] - 0x8000 <= val < PB[r] + 0x28000:
            i = (val - PB[r] + 0x8000) >> 16
            return 'p', i, val - PB[r] - (i << 16)
        return None

    def both(va, vb):
        a, b = cls(va, 0), cls(vb, 1)
        assert a is not None and a == b, (hex(va), hex(vb))
        return a
    lines = []
    for va, n in ((v, 160) for v in syms):
        pass
    M = exemap.Mapper(ref, ref)
    for i, va in enumerate(syms):
        b, m = M.sig(va, 160)
        lines.append('SIG %d %s %s' % (i, b.hex(), m.hex()))
    (pa, ca), (pb, cb) = runs_
    assert len(pa) == len(pb) and len(ca) == len(cb)
    for (va, old), (vb, _) in zip(ca, cb):
        t, i, add = both(va, vb)
        assert t == 's'
        lines.append('CHK %d %d %s' % (i, add, old))
    for n, ((va, da), (vb, db)) in enumerate(zip(pa, pb)):
        t, i, add = both(va, vb)
        assert len(da) == len(db)
        if t == 's' and da[:1] == b'\xe9' and da != db:
            tgt = (struct.unpack_from('<i', da, 1)[0] + va + 5) & 0xffffffff
            tt, _, toff = cls(tgt, 0)
            assert tt == 'c' and set(da[5:]) <= {0x90}
            lines.append('HOOK %d %d %d %d' % (i, add, len(da), toff))
            continue
        fix, lit = [], bytearray(da)
        j = 0
        while j < len(da):
            if da[j] != db[j]:
                o = j - 3                                   # 가짜 주소들은 맨 윗바이트만 다르다
                ft, fi, fadd = both(struct.unpack_from('<I', da, o)[0], struct.unpack_from('<I', db, o)[0])
                fix.append('%d:%s:%d:%d' % (o, ft, fi, fadd)); lit[o:o + 4] = bytes(4)
            j += 1
        lines.append('PUT %s %d %d %s %s' % (t, i, add, bytes(lit).hex(), ','.join(fix) or '-'))
    # 대상 exe 가 같은 번호 체계인지 확인할 자료: 아카이브 목록과 변형별 표의 내용
    g = s12map.Game()
    d = ref.d
    lines.append('ARCH ' + '|'.join(g.arch) + ' ' + ','.join('%x' % x for x in g.base))
    lines.append('VER 1 -180 ' + d[g.off_tbl - 180:g.off_tbl + 804 + 180].hex())
    lines.append('VER 2 0 ' + d[g.off_info:g.off_info + 128].hex())
    return lines


def lzp_lit(d):
    """«그대로 복사» 토큰만 쓰는 LZP2 (적용기가 똑같이 만든다)"""
    out = bytearray(b'LZP2' + struct.pack('<fII', 1.01, len(d), 0))
    for k in range(0, len(d), 63):
        c = d[k:k + 63]; out.append(len(c)); out += c
    out.append(0)
    struct.pack_into('<I', out, 12, len(out) - 16)
    return bytes(out)


def lzp_mix(g, uo, un, nrec, donor):
    """새 스프라이트 파일(해제본 un)을 «원본 해제본의 구간 / 다른 맵 스프라이트 파일 해제본의 구간(+깊이 상수) / 글자 그대로»로 풀어 적는다.
    형식: u8 출처 수(1 = 기부 맵) { u8 이름 길이, 이름, u32 번호, 20B SHA1 } 뒤에 조각들:
      0 u32 길이 바이트…  |  1 u8 출처(0 = 원본, 1.. = 기부) u32 위치 u32 길이 i32 더할값(0 이 아닌 u32 낱말에만)"""
    did = newmap.source_ids(g, donor)['ObjLZP']
    path, _, _ = g.locate(did); arc = os.path.basename(path)
    draw = g.read(did); ud = lzp2.unpack(draw)
    out = bytearray([1, len(arc)]) + arc.encode() + struct.pack('<I', did - g.base[g.arch.index(arc)]) + hashlib.sha1(draw).digest()
    def chunks(d, n=None):                     # (위치, 길이) 목록: 머리 8B 를 뺀 그림 자료
        k = struct.unpack_from('<I', d)[0]; o = 4; r = []
        while o < len(d):
            w, h = struct.unpack_from('<II', d, o); r.append((o + 8, w * h * 4, w, h)); o += 8 + w * h * 4
        return r
    dch = chunks(ud)
    lit = bytearray()
    def flush():
        if lit:
            out.append(0); out.extend(struct.pack('<I', len(lit))); out.extend(lit); lit.clear()
    lit += un[:4]; stat = [0, 0, 0]
    for o, ln, w, h in chunks(un):
        lit += un[o - 8:o]; body = un[o:o + ln]
        i = uo.find(body)
        if i >= 0:
            flush(); out.append(1); out.append(0); out.extend(struct.pack('<IIi', i, ln, 0)); stat[0] += ln; continue
        i = ud.find(body)
        if i >= 0:
            flush(); out.append(1); out.append(1); out.extend(struct.pack('<IIi', i, ln, 0)); stat[1] += ln; continue
        a = np.frombuffer(body, '<u4').astype(np.int64); done = False
        for do, dl, dw, dh in dch:
            if (dw, dh) != (w, h): continue
            b = np.frombuffer(ud, '<u4', dl // 4, do).astype(np.int64)
            nz = b != 0
            if nz.any() and ((a != 0) == nz).all():
                dz = int(a[nz][0] - b[nz][0])
                if (a[nz] - b[nz] == dz).all():
                    flush(); out.append(1); out.append(1); out.extend(struct.pack('<IIi', do, dl, dz)); stat[1] += ln; done = True; break
        if not done:
            lit += body; stat[2] += ln
    flush()
    print('  lzpmix: 원본 %d, 기부 %d, 글자 그대로 %d 바이트' % tuple(stat))
    assert stat[2] == 0, '게임 자료가 묶음에 들어감'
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
                        if un[:len(uo)] == uo:
                            op, data = 'lzpapp', un[len(uo):]
                            new = lzp_append(old, data)
                            assert lzp2.unpack(new) == un
                        else:
                            nrec = struct.unpack_from('<I', open(c['ObjS12'], 'rb').read(), 8)[0]
                            op, data = 'lzpmix', lzp_mix(g, uo, un, nrec, c['LzpDonor'])
                            new = lzp_lit(un)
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
    s12map.EXE = exe0
    gl = generic_record(cfg, s12map.PE(exe0))
    open(os.path.join(out, 'data', 'generic.txt'), 'w', newline='\r\n').write('\n'.join(gl) + '\n')
    # 적용기·배치 파일·안내문(Windows PowerShell 5.1 이 한글을 읽도록 BOM 을 붙인다)
    tpl = os.path.join(newmap.HERE, 'release_template')
    for f in os.listdir(tpl):
        b = open(os.path.join(tpl, f), 'rb').read()
        if f.endswith(('.ps1', '.txt')):
            t = b.decode('utf-8-sig').replace('\r\n', '\n').replace('\n', '\r\n')
            b = b'\xef\xbb\xbf' + t.encode('utf-8')
        open(os.path.join(out, f), 'wb').write(b)
    sys.stdout.reconfigure(encoding='utf-8')
    import mkclsrelease                                  # 규칙 스크립트(.cls) 대응 — 선택 항목(ANALYSIS 67·68절)
    mkclsrelease.build(os.path.join(out, '스크립트대응'))
    from collections import Counter
    print('항목 %d개' % len(lines), dict(Counter(l.split('\t')[1] for l in lines)), 'exe 변경 %d바이트' % len(x))
    print('data 폴더 크기 %.2f MB' % (sum(os.path.getsize(os.path.join(out, 'data', f)) for f in os.listdir(os.path.join(out, 'data'))) / 2**20))


if __name__ == '__main__':
    main(sys.argv[1])
