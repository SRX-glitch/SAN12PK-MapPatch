"""신맵 구조 파일 생성기.

  python genmap.py <기증 변형> <출력 폴더> [--stage 새StageData]

입력: StageData(높이 257² + 셀 속성)와 기증 맵의 MapInfo D/E(구역·성문 표).
출력: XY, Z, Bmp2World, Grids, GFlat, GStairs, CellDepth, MapInfo (+ newmaps.json 에 넣을 조각 출력)
Z 의 물체 화소(상위 바이트 0x30)는 기증 맵 것을 유지한다(--no-objz 로 끔).
"""
import os, sys, struct, heapq, math, json
import numpy as np
from proj import g, s12map
import mkxy

def stage_id(v): return 0x212 if v == 14 else 0x45c + g.fbase[v]
def b2w_id(v): return 0x217 if v == 14 else 0x2d0 + g.fbase[v]

def make_xy(H):
    o = mkxy.raycast(H)
    return o, np.clip(np.round(o), 0, 65535).astype('<u2').tobytes()

def make_b2w(H, hdr):
    o = mkxy.raycast(H, rows=336, cols=384, scale=4)
    return hdr + np.clip(np.round(o), 0, 65535).astype('<u2').transpose(1, 0, 2).tobytes()

def make_z(H, xyf, donor_z=None):
    X, Y = xyf[..., 0], xyf[..., 1]
    z = np.round(mkxy.ZD * (X - Y) - mkxy.ZH * mkxy.bil(H, X / 50, Y / 50) + mkxy.Z0).astype('<u4')
    if donor_z is not None:
        m = (donor_z >> 24) != 0
        z[m] = donor_z[m]
    return z.tobytes()

def make_celldepth(H):
    x, y = np.mgrid[0:256, 0:256] * 50.0
    X, Y = x + 25, y + 50
    z = np.round(mkxy.ZD * (X - Y) - mkxy.ZH * mkxy.bil(H, X / 50, Y / 50) + mkxy.Z0).astype('<u4')
    out = np.full((256, 256), 0xFFFFFF, '<u4')
    out[64:192, 64:192] = z[64:192, 64:192]
    return struct.pack('<2I', 256, 256) + out.T.tobytes()

_MOVES = []
for _dr in range(-3, 4):
    for _dc in range(-3, 4):
        if (_dr or _dc) and math.gcd(abs(_dr), abs(_dc)) == 1:
            n = max(abs(_dr), abs(_dc)) * 2
            pts = sorted({(math.floor(_dr * t / n + .5), math.floor(_dc * t / n + .5)) for t in range(n + 1)} |
                         {(math.ceil(_dr * t / n - .5), math.ceil(_dc * t / n - .5)) for t in range(n + 1)})
            _MOVES.append((_dr, _dc, math.hypot(_dr, _dc), pts))

LAYER = {9: 4, 27: 4, 31: 4, 13: 3, 15: 2, 14: 1, 28: 3, 29: 2, 30: 1, 17: 2, 21: 2, 16: 1, 22: 1}   # 18-1 절의 «층»
def layers(ty):
    lay = np.zeros((128, 128), int)
    for k, v in LAYER.items(): lay[ty == k] = v
    return lay

def _dijkstra(pas, srcs, moves, lay=None):
    """srcs: [(r,c)] -> (거리, 출발점 번호)"""
    dist = np.full((128, 128), 1e9); own = np.full((128, 128), -1)
    pq = []
    for i, s in enumerate(srcs):
        dist[s] = 0; own[s] = i; pq.append((0.0, s[0], s[1]))
    heapq.heapify(pq)
    while pq:
        d, r, c = heapq.heappop(pq)
        if d > dist[r, c]: continue
        for dr, dc, w, pts in moves:
            rr, cc = r + dr, c + dc
            if 0 <= rr < 128 and 0 <= cc < 128 and d + w < dist[rr, cc]:
                ok = True
                for a, b in pts:
                    if not pas[r + a, c + b]: ok = False; break
                if ok and lay is not None and abs(lay[rr, cc] - lay[r, c]) > 1: ok = False   # 층 차이 2 이상은 못 넘는다
                if ok:
                    dist[rr, cc] = d + w; own[rr, cc] = own[r, c]; heapq.heappush(pq, (d + w, rr, cc))
    return dist, own

COST = {10: 1.8, 24: 1.8, 11: 2}       # 지형 종류별 이동 비용(역산 근사). 성벽 윗면(9·31)은 층 규칙으로 막으므로 비용 1 (53절)

def _wdij(pas, cost, src, cliff=None, low=None, lay=None):
    dist = np.full((128, 128), 1e9); dist[src] = 0; pq = [(0.0, src[0], src[1])]
    while pq:
        d, r, c = heapq.heappop(pq)
        if d > dist[r, c]: continue
        for dr in (-1, 0, 1):
            for dc in (-1, 0, 1):
                rr, cc = r + dr, c + dc
                if (dr or dc) and 0 <= rr < 128 and 0 <= cc < 128 and pas[rr, cc]:
                    if cliff is not None and cliff[rr, cc] and low[r, c]: continue      # 절벽 비탈은 아래에서 못 오른다
                    if lay is not None and abs(lay[rr, cc] - lay[r, c]) > 1: continue
                    nd = d + cost[rr, cc]
                    if nd < dist[rr, cc]: dist[rr, cc] = nd; heapq.heappush(pq, (nd, rr, cc))
    return dist

def make_mapinfo(D, E, ty, use_layer=True):
    """D(128² 구역값), E(128² u16), ty(128² 지형 종류) -> MapInfo 1,132,544B. A/B/C 는 계산."""
    cost = np.ones((128, 128))
    for k, w in COST.items(): cost[ty == k] = w
    pas = D != 127
    lay = layers(ty) if use_layer else None
    A = np.full((32, 32, 2), 0x80, np.uint8)
    nodes = []
    for i in range(32):
        for j in range(32):
            cells = np.argwhere(pas[4 * i:4 * i + 4, 4 * j:4 * j + 4])
            if len(cells):
                k = np.argmin(((cells - 1.6) ** 2).sum(1))       # 블록 중심(2,2 쪽)에 가까운 칸
                p = (4 * i + int(cells[k][0]), 4 * j + int(cells[k][1]))
                A[i, j] = p; nodes.append((i, j, p))
    near = [m for m in _MOVES if max(abs(m[0]), abs(m[1])) == 1]
    _, own = _dijkstra(pas, [p for _, _, p in nodes], near, lay)
    B = np.zeros((128, 128, 2), np.uint8)
    for r, c in np.argwhere(pas):
        k = own[r, c]
        if k < 0:                                              # 고립 칸: 자기 블록 노드
            B[r, c] = (r // 4, c // 4)
        else:
            B[r, c] = nodes[k][:2]
    # 절벽 비탈(18·20)은 내려가기 전용: 종류 18 에 맞닿은 보통 칸(게임의 0x800 표시)에서는 비탈 칸에 못 들어간다.
    # 원본 표도 방향이 있다(변형 35: 위→아래 5, 아래→위 84).
    cliff = (ty == 18) | (ty == 20); t18 = ty == 18
    low = np.zeros((128, 128), bool)
    for dr in (-1, 0, 1):
        for dc in (-1, 0, 1):
            low[max(0, dr):128 + min(0, dr), max(0, dc):128 + min(0, dc)] |= t18[max(0, -dr):128 + min(0, -dr), max(0, -dc):128 + min(0, -dc)]
    low &= ~cliff
    C = np.full((1024, 1024), 255, np.uint8)
    pos = np.array([p for _, _, p in nodes]); ids = np.array([i * 32 + j for i, j, _ in nodes])
    for k, (i, j, p) in enumerate(nodes):
        dist = _wdij(pas, cost, p, cliff, low, lay)
        d = dist[pos[:, 0], pos[:, 1]]
        C[i * 32 + j, ids] = np.where(d < 1e8, np.minimum(np.round(d) + 1, 254), 255).astype(np.uint8)
    return A.tobytes() + B.tobytes() + C.tobytes() + D.astype(np.uint8).tobytes() + E.astype('<u2').tobytes()

def main():
    a = sys.argv[1:]
    v = int(a[0]); out = a[1]; os.makedirs(out, exist_ok=True)
    st = open(a[a.index('--stage') + 1], 'rb').read() if '--stage' in a else g.read(stage_id(v))
    H = np.frombuffer(st[16:16 + 257 * 257 * 4], '<f4').reshape(257, 257).astype(float)
    ty = np.frombuffer(st[16 + 257 * 257 * 4 + 8:], np.uint8).reshape(256, 256, 4)[64:192, 64:192, 2]
    info = g.read(g.tbl['MapInfo'][v])
    D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128)
    E = np.frombuffer(info[0x10c800:], '<u2').reshape(128, 128)
    dz = None if '--no-objz' in a else np.frombuffer(g.read(g.tbl['Z'][v]), '<u4').reshape(1344, 1536)
    xyf, xyb = make_xy(H)
    gr = mkxy.grids(H)
    files = {'Stage': st, 'XY': xyb, 'Z': make_z(H, xyf, dz), 'Bmp2World': make_b2w(H, g.read(b2w_id(v))[:16]),
             'Grids': gr, 'GFlat': gr, 'GStairs': gr, 'CellDepth': make_celldepth(H), 'MapInfo': make_mapinfo(D, E, ty)}
    cfg = {}
    for k, b in files.items():
        p = os.path.join(out, k + '.bin'); open(p, 'wb').write(b); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
        print('%-10s %9d' % (k, len(b)))
    json.dump(cfg, open(os.path.join(out, 'files.json'), 'w'), indent=1)

if __name__ == '__main__':
    main()
