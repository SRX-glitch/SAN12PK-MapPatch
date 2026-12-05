"""수정한 모든 변형의 AI 자료를 맵과 대조해 훑는다(정적 점검).  python aicheck.py
 지점 위치(통행 칸·물체), 층 구성(관문을 건너뛰는 전선 — ANALYSIS 51·54절), 경로 순번, 거리표(C 청크), 성벽 위 수비 자리(45-x·55절)."""
import json, struct, sys
import numpy as np
from collections import deque
import aidump, newmap, genmap, s12map
g = aidump.g
cfg = json.load(open(newmap.CFG, encoding='utf-8'))
STEP = {0: ((0, 5), (0, -5)), 1: ((0, -5), (0, 5)), 2: ((-5, 0), (5, 0)), 3: ((5, 0), (-5, 0))}
BASE = {0: ((0, 6), (0, -6)), 1: ((0, -6), (0, 6)), 2: ((-5, 1), (6, 1)), 3: ((5, 1), (-6, 1))}

def rd(c, ids, k):
    return open(c[k], 'rb').read() if k in c else g.read(ids[k])
def objects(o):
    n = struct.unpack_from('<I', o, 8)[0]; out = {}; gate = 0
    for i in range(n):
        r = struct.unpack_from('<16i', o, 12 + i * 64); k = r[1]; pos = (r[2] - 64, r[3] - 64)
        if k in (0, 1, 8, 9, 10, 11): nm = '본진'
        elif 22 <= k <= 33:
            if any(v.startswith('성문') and max(abs(p[0] - pos[0]), abs(p[1] - pos[1])) <= 2 for p, v in out.items()): continue
            nm = '성문%d' % gate; gate += 1
        elif 2 <= k <= 7 or 83 <= k <= 94: nm = '거점'
        else: continue
        out.setdefault(pos, nm)
    return out
def flood(ok, lay, src):
    seen = np.zeros((128, 128), bool)
    if not ok[src]:                                   # 본진 터가 불가 칸이면 가장 가까운 통행 칸에서
        c = np.argwhere(ok); src = tuple(c[np.argmin(((c - src) ** 2).sum(1))])
    q = deque([src]); seen[src] = True
    while q:
        r, c = q.popleft()
        for dr in (-1, 0, 1):
            for dc in (-1, 0, 1):
                rr, cc = r + dr, c + dc
                if 0 <= rr < 128 and 0 <= cc < 128 and ok[rr, cc] and not seen[rr, cc] and abs(lay[rr, cc] - lay[r, c]) <= 1:
                    seen[rr, cc] = True; q.append((rr, cc))
    return seen
def near_seen(seen, p, r=2):
    return bool(seen[max(0, p[0] - r):p[0] + r + 1, max(0, p[1] - r):p[1] + r + 1].any())

def check(v, c, patched=True):
    src = c.get('clone', v); b = newmap.cf_num(src)
    ids = newmap.source_ids(g, src)
    cc = c if patched else {}
    info = rd(cc, ids, 'MapInfo'); st = rd(cc, ids, 'Stage'); ob = objects(rd(cc, ids, 'ObjS12'))
    B = np.frombuffer(info[0x800:0x8800], np.uint8).reshape(128, 128, 2).astype(int)
    C = np.frombuffer(info[0x8800:0x108800], np.uint8).reshape(1024, 1024).astype(int)
    D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128)
    E = np.frombuffer(info[0x10c800:0x10c800 + 32768], '<u2').reshape(128, 128)
    T = np.frombuffer(st[16 + 257 * 257 * 4 + 8:], np.uint8).reshape(256, 256, 4)[64:192, 64:192, 2]
    lay = genmap.layers(T); pas = D != 127
    m = c.get('AiMap', 27 + b - 1 if b else c.get('fbase', g.fbase[v]) - 1)
    f = aidump.B[m * 600:m * 600 + 600]; rec = bytearray(f[:540] + bytes(360) + f[540:])
    if patched:
        for i, val in c.get('AiPatch', []): rec[i] = val
    P = {}
    for k in range(16):
        r = rec[k * 60:k * 60 + 60]
        if not any(r[:8]): continue
        x, y = struct.unpack_from('<2i', r); fl, f2c, f30, f34 = struct.unpack_from('<4i', r, 0x28)
        P[k] = dict(p=(x - 64, y - 64), L=r[8:16], atk=r[24:32], nx=r[32:40], fl=fl, dir=f34)
    msg = []; W = lambda s: msg.append('  ⚠ ' + s); I = lambda s: msg.append('    ' + s)
    def cell_ok(p): return 0 <= p[0] < 128 and 0 <= p[1] < 128
    gates = {}
    for k, q in P.items():
        p = q['p']
        if not cell_ok(p): W('지점 %d %s 가 맵 밖' % (k, p)); continue
        d, nm = min(((max(abs(a - p[0]), abs(bb - p[1])), n) for (a, bb), n in ob.items()), default=(99, '-'))
        q['obj'] = nm if d <= 4 else None; q['od'] = d
        if nm.startswith('성문') and d <= 4: gates[k] = nm
        if not pas[max(0, p[0] - 2):p[0] + 3, max(0, p[1] - 2):p[1] + 3].any(): W('지점 %d %s 둘레 2칸에 통행 칸이 없음(가장 가까운 물체 %s, %d칸)' % (k, p, nm, d))
        if q['fl'] & 0xc0 and not (nm.startswith('성문') and d <= 4): W('지점 %d %s 에 성벽 수비 표시(0x40/0x80)가 있는데 4칸 안에 성문이 없음' % (k, p))
    if 0 not in P or 15 not in P: W('수비 본진(0) 또는 공격 본진(15) 지점이 없음'); return msg, None
    # 성문을 하나도 안 부순 상태에서 공격 측이 닿는 곳
    open0 = flood(pas & ((E & 1) == 1), lay, P[15]['p'])
    reach = {k: near_seen(open0, q['p']) for k, q in P.items() if cell_ok(q['p'])}
    nlay = max((L for q in P.values() for L in range(7) if q['L'][L]), default=0) + 1
    layers = {L: [k for k, q in P.items() if q['L'][L]] for L in range(7)}
    gate_layers = [L for L in range(7) if any(k in gates for k in layers[L])]
    skip = []
    for L in range(7):
        for k in layers[L]:
            q = P[k]
            if k in gates or k in (0, 15) or not reach.get(k) or q['fl'] & 0x10: continue
            outer = [j for j in gate_layers if j > L]
            if outer: skip.append((k, L, outer))
    for k, L, outer in skip:
        W('전선 건너뜀: 지점 %d %s(층 %d, 0x10 없음)은 성문을 안 부숴도 닿는데 바깥 층 %s 에 성문이 있음' % (k, P[k]['p'], L, outer))
    # 경로
    routes = {}
    for R in range(8):
        seq = sorted((q['nx'][R], k) for k, q in P.items() if q['nx'][R])
        if not seq: continue
        routes[R] = [k for _, k in seq]; nums = [a for a, _ in seq]
        if nums != list(range(1, len(nums) + 1)): W('경로 %d 순번이 이어지지 않음 %s' % (R, nums))
        if seq[0][1] != 0 or seq[-1][1] != 15: W('경로 %d 가 수비 본진(0)에서 공격 본진(15)으로 끝나지 않음 %s' % (R, routes[R]))
    # 거리표
    def node(p):
        if not pas[p]:
            cs = np.argwhere(pas); p = tuple(cs[np.argmin(((cs - p) ** 2).sum(1))])
        return B[p][0] * 32 + B[p][1]
    def dist(a, bb): return C[node(P[a]['p']), node(P[bb]['p'])]
    for k in P:
        if k != 15 and cell_ok(P[k]['p']) and dist(15, k) == 255: W('거리표: 공격 본진 → 지점 %d %s 가 «못 감»(255)' % (k, P[k]['p']))
    for R, seq in routes.items():
        for a, bb in zip(seq, seq[1:]):
            if dist(a, bb) == 255: W('거리표: 경로 %d 의 %d → %d 가 «못 감»' % (R, a, bb))
    # 성벽 위 수비 자리
    cap = 3 * sum(bool(q['fl'] & 0x40) + bool(q['fl'] & 0x80) for k, q in P.items() if k in gates)
    used = 0
    for k in gates:
        q = P[k]
        for side, bit in ((0, 0x40), (1, 0x80)):
            if not q['fl'] & bit: continue
            got = 0
            for i in range(3):
                cx = q['p'][0] + BASE[q['dir']][side][0] + STEP[q['dir']][side][0] * i; cy = q['p'][1] + BASE[q['dir']][side][1] + STEP[q['dir']][side][1] * i
                if cell_ok((cx, cy)) and T[cx, cy] in (9, 27, 31, 13): got += 1
            used += got
            if got == 0: msg.append('    · 성문 지점 %d 의 수비 표시 %#x: 잡히는 성벽 자리 0' % (k, bit))
    ws = c.get('WallSlots', []) if patched else []
    for x, y, k in ws:
        if T[x, y] not in (9, 27, 31, 13): W('WallSlots (%d,%d) 가 성벽 윗면이 아님(종류 %d)' % (x, y, T[x, y]))
        if k not in gates: W('WallSlots (%d,%d) 의 지점 %d 가 성문 지점이 아님' % (x, y, k))
    if used + len(ws) > cap: W('성벽 수비 자리 %d + 덧붙임 %d > 용량 %d (넘는 만큼은 무시됨)' % (used, len(ws), cap))
    ng = c.get('NoGate', int(bool(b))) if patched else 0
    ngates = len([1 for n in ob.values() if n.startswith('성문')])
    if ng == 0 and ngates == 0: W('성문 물체가 없는데 NoGate 0 → 「城門突破」 연출 가능')
    if ng == 1 and ngates: W('성문 물체가 %d개 있는데 NoGate 1' % ngates)
    summ = dict(m=m, pts=len(P), gates=sorted(gates), layers={L: ks for L, ks in layers.items() if ks}, routes=routes, slots=(used, len(ws), cap),
                reach=[k for k, r in reach.items() if r], skip=[(k, L) for k, L, _ in skip], ng=ng, ngates=ngates)
    return msg, summ

bad = 0
for v, c in sorted(cfg.items(), key=lambda t: int(t[0])):
    v = int(v)
    msg, s = check(v, c)
    edited = any(k in c for k in ('AiPatch', 'MapInfo', 'Stage', 'WallSlots'))
    base_msg, bs = check(v, c, patched=False) if edited else (None, None)
    print('== 변형 %d(%s) ← %s  AI 자료 %s%s' % (v, s12map.NAMES[v], c.get('clone', v), s and s['m'], '  [맵/AI 수정]' if edited else ''))
    if s:
        print('    지점 %d개, 성문 지점 %s(물체 %d), 층 %s' % (s['pts'], s['gates'], s['ngates'], s['layers']))
        print('    경로 %s' % s['routes'])
        print('    성문 안 부수고 닿는 지점 %s · 성벽 수비 자리 %d(+%d)/%d · NoGate %d' % (s['reach'], *s['slots'], s['ng']))
    for x in msg:
        new = base_msg is None or x not in base_msg
        print(x + ('' if (not edited or new) else '   (손대기 전에도 같음)'))
        if x.startswith('  ⚠') and (new and edited or not edited): bad += 1
print('\n경고 %d건(수정한 맵은 «손대기 전에도 같음» 제외)' % bad)
