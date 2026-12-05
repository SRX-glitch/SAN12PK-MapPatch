"""맵별 AI 작전 자료(파일 0x29b, 맵당 지점 10개 × 60B)를 풀어 보여 준다.  python aidump.py [기본맵번호-1 ...]"""
import sys, struct
import s12map, newmap
g = s12map.Game()
B = g.read(0x29b); A = g.read(0x29a); C9 = g.read(0x299)
def objs(v):
    ids = newmap.source_ids(g, v if v < 45 else 'cf%d' % (v - 44))
    o = g.read(ids['ObjS12']); n = struct.unpack_from('<I', o, 8)[0]
    out = {}; gate = 0; ky = 0; seen = set()
    for i in range(n):
        r = struct.unpack_from('<16i', o, 12 + i * 64); k = r[1]; pos = (r[2], r[3])
        if (pos, k // 100) in seen: continue
        if k in (0, 1, 8, 9, 10, 11): nm = '본진(%d)' % k
        elif 22 <= k <= 33:
            if pos in [p for p, _ in out.items() if out[p].startswith('성문')]: continue
            nm = '성문%d' % gate; gate += 1
        elif 2 <= k <= 7 or 83 <= k <= 94:
            if pos in out: continue
            nm = '거점%d(%d)' % (ky, k); ky += 1
        else: continue
        out.setdefault(pos, nm)
    return out
def variant_of(m):
    if m >= 27: return 45 + m - 27
    return [v for v in range(45) if g.fbase[v] - 1 == m][0]
def near(ob, x, y):
    best = None
    for (px, py), nm in ob.items():
        d = max(abs(px - x), abs(py - y))
        if best is None or d < best[0]: best = (d, nm, (px, py))
    return best
def show(m):
    v = variant_of(m); ob = objs(v)
    print('== 자료 %d  변형 %d(%s)  0x29a=%d  0x299=%s  물체 %s' % (m, v, s12map.NAMES[v], struct.unpack_from('<i', A, 4 * m)[0],
          struct.unpack_from('<2i', C9, 8 * m), sorted(ob.values())))
    for k in range(10):
        r = B[m * 600 + k * 60:m * 600 + k * 60 + 60]
        x, y = struct.unpack_from('<2i', r)
        if not (0x40 <= x <= 0xc4 and 0x40 <= y <= 0xc4): print('  %d  (빈 칸)' % k); continue
        nb = near(ob, x, y)
        f, p2c, p30, p34 = struct.unpack_from('<4i', r, 0x28)
        print('  %d (%3d,%3d) L=%s  b10=%s b18=%s  nx=%s  fl=%04x  2c=%3d 30=%3d 34=%d  %s' % (
            k, x, y, r[8:16].hex(), r[16:24].hex(), r[24:32].hex(), r[32:40].hex(), f, p2c, p30, p34,
            '%s d=%d' % (nb[1], nb[0]) if nb else ''))
if __name__ == '__main__':
    for m in ([int(a) for a in sys.argv[1:]] or range(32)): show(m)
