"""북평용 장안②(변형 41) 편집: 탑 언덕 양옆 통로에 Y축 성벽(칸 x=36,37) 두 줄 + 관문 두 개 + 안쪽(+x) 계단.
 - 서쪽 관문: y=56..73 (강물 ~ 탑 언덕), 성문 (36..37, 66..67), 계단 x=38,39 y=58..62.  부품 = 이 맵의 안쪽 성벽(x=105,106)
 - 남쪽 관문: y=82..104 (탑 언덕 절벽 ~ 남쪽 산), 성문 (36..37, 91..92), 계단 x=38,39 y=96..100. 부품 = 바깥 성벽(x=83,84)
 - 성문 한도가 4개라 성의 옆문(성문 2, 칸 (94..95, 82..83))은 문짝 물체를 빼고 늘 열린 통로로 만든다.
   성문 번호: 0 = 바깥 성문, 1 = 안쪽 성문, 2 = 남쪽 관문(새), 3 = 서쪽 관문(새)
 - 바닥 높이가 원본 성벽 자리와 같다(156) → 부품을 높이 이동 없이 옮긴다.
출력: ../export/new41/   (--fast: 그림 견본만)"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
from proj import g, load
import mkxy, genmap, lzp2
import wallparts as wp
from mkxy import KC, KR, ZD

V = 41; OUT = '../export/new41'; os.makedirs(OUT, exist_ok=True)
WX = 36; SGY = 63
#        이름  원본x 성문y  y0   y1  계단쪽 y 범위(대상)  성문번호
WALLS = [('남', 83, 91, 82, 106, (95, 101), 2),
         ('서', 105, 66, 56, 73, (57, 63), 3)]
FLOOR = 156.0

xy, z0, H, st = load(V)
H0 = H.copy(); H = H.copy()
o = 16 + 257 * 257 * 4 + 8
cell = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4).copy()
cell0 = cell.copy()
info = g.read(g.tbl['MapInfo'][V])
D0 = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128).copy()
E0 = np.frombuffer(info[0x10c800:], '<u2').reshape(128, 128).copy()
ty = cell[64:192, 64:192, 2]; fl = cell[64:192, 64:192, 3]
ty0 = cell0[64:192, 64:192, 2]; fl0 = cell0[64:192, 64:192, 3]

# ---- 1. 논리 ------------------------------------------------------------
# (a) 옆문(성문 2)을 없앤다: 구역값의 비트 4 를 지우고, E 는 «성문 2 가 부서진 조합»의 값으로 굳힌다.
D = D0.copy(); m = D != 127; D[m] &= 3
E = np.zeros_like(E0)
for k in range(16):
    E |= ((E0 >> ((k & 3) | 4)) & 1).astype(E.dtype) << k
side = [(x, y) for x in (94, 95) for y in (82, 83)]
for x, y in side:
    assert ty0[x, y] == 11 and D0[x, y] == 6
    ty[x, y] = 4
OUTD = 3                                              # 성 밖 구역값(원래 7 에서 옆문 비트를 뺀 것)
# (b) 성벽 두 줄
gate_cells = {}; stair_cells = []; top_cells = []
for name, SX, GY, Y0, Y1, (SA, SB), gno in WALLS:
    dx, dy = WX - SX, GY - SGY
    land = lambda x, y: D0[x, y] != 127
    for y in range(Y0, Y1 + 1):
        sy = y - dy
        for x in (WX - 1, WX, WX + 1, WX + 2, WX + 3, WX + 4):
            sx = x - dx
            wallrow = x in (WX, WX + 1)
            near_gate = GY - 4 <= y <= GY + 5
            back = x >= WX + 2 and SA <= y <= SB                  # 계단 블록과 그 둘레
            if not (wallrow or near_gate or back or x == WX - 1): continue
            t = int(ty0[sx, sy])
            if wallrow:
                if not land(x, y) and t in (9, 31):               # 물·언덕 속에 묻히는 구간: 통행 불가 그대로
                    D[x, y] = 127; E[x, y] = 0; continue
                ty[x, y] = t; fl[x, y] = fl0[sx, sy]
                if t == 11:
                    D[x, y] = OUTD; E[x, y] = 0xFFFF      # (v0.37) 문 칸은 주변 땅과 같은 값 — 원본 성문·성도 관문의 규칙. 옛 값 OUTD|(1<<gno)·«문이 부서진 조합만»은 길 찾기가 문을 벽으로 봄(64절)
                    gate_cells.setdefault(gno, []).append((x, y))
                elif t == 12: D[x, y] = 127; E[x, y] = 0
                else:
                    assert t in (9, 31), (name, x, y, t)
                    D[x, y] = OUTD; E[x, y] = 0xFFFF; top_cells.append((x, y))
            else:
                if not land(x, y): continue
                if t == 12: ty[x, y] = 12; D[x, y] = 127; E[x, y] = 0; fl[x, y] = 0
                elif t in (13, 14, 15) and back:
                    ty[x, y] = t; fl[x, y] = fl0[sx, sy]; stair_cells.append((x, y))
                elif t == 10 and (back or near_gate or x == WX - 1):
                    ty[x, y] = 10
    # 높이: 원본 성벽·계단의 꼭짓점 높이를 그대로(바닥이 같다). 묻히는 곳은 높은 쪽.
    for vy in range(Y0, Y1 + 2):
        for vx in range(WX - 1, WX + 6):
            hs = H0[64 + vx - dx, 64 + vy - dy]
            if hs < FLOOR + 5: continue
            if vx >= WX + 3 and not (SA <= vy <= SB + 1): continue
            H[64 + vx, 64 + vy] = max(H0[64 + vx, 64 + vy], hs)
for gno, cs in gate_cells.items(): assert len(cs) == 4, (gno, cs)
print('성문 칸', gate_cells, '\n계단 칸', len(stair_cells), ' 윗면 칸', len(top_cells))

def flood(src, ok):
    seen = np.zeros((128, 128), bool); q = deque([src]); seen[src] = True
    while q:
        r, c = q.popleft()
        for dr in (-1, 0, 1):
            for dc in (-1, 0, 1):
                rr, cc = r + dr, c + dc
                if 0 <= rr < 128 and 0 <= cc < 128 and ok[rr, cc] and not seen[rr, cc]:
                    seen[rr, cc] = True; q.append((rr, cc))
    return seen
# 성벽 줄에 틈이 없는지: 윗면·계단을 뺀 «땅» 통행 칸만으로, 두 관문을 닫은 채 성벽 앞(34,68)·(34,90)에서 바로 뒤로 못 넘어가야 한다.
ground = (D != 127)
for x, y in top_cells + stair_cells: ground[x, y] = False
for cs in gate_cells.values():
    for x, y in cs: ground[x, y] = False
band = np.zeros((128, 128), bool); band[30:44, 50:108] = True          # 성벽 근처만 본다(북쪽 다리로 도는 먼 길은 제외)
for (ax, ay), (bx, by) in (((34, 68), (40, 66)), ((34, 90), (40, 91))):
    s = flood((ax, ay), ground & band)
    print('성문 닫고 (%d,%d) -> (%d,%d) 근처 통과:' % (ax, ay, bx, by), bool(s[bx, by]))
    assert not s[bx, by], '성벽에 틈'
s_all = flood((34, 90), ground)
print('맵 전체로 보면 성벽 뒤(40,91) 도달(돌아가는 길):', bool(s_all[40, 91]))
# 계단으로 윗면에 오를 수 있는지
walk = D != 127
for cs in gate_cells.values():
    for x, y in cs: walk[x, y] = False
print('윗면 칸이 통행 칸과 이어짐:', all(flood((40, 91), walk)[x, y] for x, y in top_cells))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

# ---- 물체(성문) ------------------------------------------------------------
fb = g.fbase[V]
obj = g.read(0x6b2 + fb); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
spr_c, spr_d = lzp2.split(lzp2.unpack(g.read(0x697 + fb)), n)
spr_d = list(spr_d)
drop = [i for i, r in enumerate(recs) if (r[2] - 64, r[3] - 64) == (94, 82)]
assert drop == [n - 3, n - 2, n - 1], drop                     # 옆문 = 마지막 레코드 3개
recs = recs[:n - 3]; spr_d = spr_d[:n - 3]
for name, SX, GY, Y0, Y1, _, gno in WALLS:
    dx, dy = WX - SX, GY - SGY
    srcg = [r for r in recs[:n - 3] if (r[2] - 64, r[3] - 64) == (SX, SGY)]; assert len(srcg) == 3, (name, len(srcg))
    dc = int(round(KC * (dx + dy) * 50)); dr = int(round(KR * (dy - dx) * 50)); dz = int(round(ZD * (dx - dy) * 50))
    for r in srcg:
        q = list(r); q[0] = len(recs); q[2], q[3] = WX + 64, GY + 64
        q[4] = r[4] + 2 * dc; q[5] = r[5] + 2 * dr; recs.append(q)
        dm = spr_d[r[0]].astype(np.int64)
        spr_d.append(np.where(dm > 0, dm + dz, 0).astype('<u4'))
gates = [(r[2] - 64, r[3] - 64) for r in recs if 22 <= r[1] <= 33][::3]
print('성문 순서(번호 0~):', gates); assert gates == [(83, 63), (105, 63), (36, 91), (36, 66)]
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
objlzp = lzp2.pack(lzp2.join(spr_c, spr_d))

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
for name, SX, GY, Y0, Y1, (SA, SB), gno in sorted(WALLS, key=lambda w: w[3]):      # 먼 쪽(y 작은 쪽)부터
    dx, dy = WX - SX, GY - SGY
    sy0, sy1 = Y0 - dy, Y1 + 1 - dy
    body = wp.extract(V, SX - 1.6, SX + 2.45, sy0, sy1)                           # 성벽 몸통 + 성문 버팀벽
    cx, cy = body['X'] / 50 - 64, body['Y'] / 50 - 64
    back = wp.extract(V, SX + 2.45, SX + 4.6, SA - dy - 0.6, SB - dy + 1.6, hmax=FLOOR + 135)   # 계단
    n1 = wp.place(cv, body, dx, dy, 0.0, bias=40)
    n2 = wp.place(cv, back, dx, dy, 0.0, bias=40)
    print(name, '부품 화소: 몸통', len(body['r']), '->', n1, ' 계단', len(back['r']), '->', n2)
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
a = P(WX, 56, 156); b = P(WX, 105, 156)
out.crop((int(a[0]) - 260, int(a[1]) - 330, int(b[0]) + 330, int(b[1]) + 200)).save(os.path.join(OUT, 'preview.png'))
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
orig = np.asarray(Image.open('../export/v41/v41_color.png').convert('RGB')).astype(int)
changed = np.abs(np.asarray(out).astype(int) - orig).sum(2) > 12
def patch_g1t(fid, name):
    b = bytearray(g.read(fid)); side_ = int(round(((len(b) - 44) // 4) ** .5))
    old = np.frombuffer(bytes(b[44:44 + side_ * side_ * 4]), np.uint8).reshape(side_, side_, 4).copy()
    ox, oy = 312, 546
    scx, scy = (0.205, 0.205) if side_ == 512 else (0.205 * 192 / 512, 0.205 * 192 / 354)
    w, h = int(round(3072 * scx)), int(round(2688 * scy))
    small = np.asarray(out.resize((w, h), Image.LANCZOS))
    chg = np.asarray(Image.fromarray((changed * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)) > 40
    X0, Y0 = int(round(ox * scx)), int(round(oy * scy))
    hh = min(side_, h - Y0); ww = min(side_, w - X0)
    reg = small[Y0:Y0 + hh, X0:X0 + ww]; cm = chg[Y0:Y0 + hh, X0:X0 + ww] & (old[:hh, :ww, 3] > 0)
    old[:hh, :ww][cm] = np.dstack([reg[..., 2], reg[..., 1], reg[..., 0], np.full(reg.shape[:2], 255, np.uint8)])[cm]
    b[44:44 + side_ * side_ * 4] = old.tobytes()
    Image.fromarray(old[:, :, [2, 1, 0, 3]]).save(os.path.join(OUT, name + '.png'))
    return bytes(b)
# 격자 3종: 원본 파일에 «바뀐 꼭짓점의 이동량»만 더한다. GFlat = 성벽·계단 없음(그대로), GStairs = 계단만, Grids = 전부.
HS = H0.copy()
for x, y in stair_cells:
    HS[64 + x:66 + x, 64 + y:66 + y] = H[64 + x:66 + x, 64 + y:66 + y]
def gshift(fid, Hn):
    a = g.read(fid)
    base = np.frombuffer(mkxy.grids(H0)[8:], '<i4'); new = np.frombuffer(mkxy.grids(Hn)[8:], '<i4')
    arr = np.frombuffer(a[8:], '<i4') + (new - base)
    return a[:8] + arr.astype('<i4').tobytes()
def gate_west(info):
    """(v0.38) 문 칸을 서쪽(공격 측) 마디에 묶는다 — 부대는 «목표 물체 칸이 속한 마디의 대표 칸»으로 간다(65절). 성도 관문도 문 칸의 대표 칸이 공격 측에 있다."""
    b = bytearray(info); B = np.frombuffer(bytes(b[2048:2048 + 32768]), np.uint8).reshape(128, 128, 2).copy()
    for cells in gate_cells.values():
        y = min(c[1] for c in cells); node = tuple(B[WX - 1, y])
        for c in cells: B[c] = node
    b[2048:2048 + 32768] = B.tobytes(); return bytes(b)
files = {'Stage': stage, 'XY': np.clip(np.round(cv.xy), 0, 65535).astype('<u2').tobytes(), 'Z': cv.z.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': gate_west(genmap.make_mapinfo(D, E, ty)),
         'MiniMap': patch_g1t(g.tbl['MiniMap'][V], 'minimap'), 'MidMap': patch_g1t(g.tbl['MidMap'][V], 'midmap'),
         'Grids': gshift(0x414 + fb, H), 'GFlat': g.read(0x3de + fb), 'GStairs': gshift(0x3f9 + fb, HS),
         'ObjS12': objnew, 'ObjLZP': objlzp}
for fn in os.listdir(OUT):
    if fn.endswith('.bin'): os.remove(os.path.join(OUT, fn))
cfg = {'clone': V, 'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, bb in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(bb); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
np.save(os.path.join(OUT, 'D.npy'), D); np.save(os.path.join(OUT, 'E.npy'), E)
print('파일 생성 완료')
