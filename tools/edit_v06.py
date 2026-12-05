"""진양(변형 6) 편집: 서쪽 숲 통로에 가로 성벽 + 세 번째 성문(관문).
 - 성벽 y=WY,WY+1 (X축 성벽, 바깥 = 남쪽), x=WX0..WX1. 윗면 = 바닥 200 + 100. 서쪽 끝은 바위산, 동쪽 끝은 300진 고지 절벽에 묻힘.
 - 성문 (GX..GX+1). 부품은 진양 자체의 성문0 성벽(바닥 424)에서 떼어 dh = -224 로 놓는다.
 - 숲: 성벽 자리와 그 앞의 나무를 걷어 내고(물체 화소 → 지형), 걷힌 나무는 성벽 뒤에 다시 심는다.
출력: ../export/new06/   (--fast: 그림 견본만)"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image, ImageFilter
from proj import g, load, bil
import mkxy, genmap, wall3d
import wallparts as wp
from mkxy import KC, KR, KH, ZD, ZH, Z0

V = 6; OUT = '../export/new06'; os.makedirs(OUT, exist_ok=True)
WY = int(os.environ.get('WY', 34)); SY = 75
WX0, WX1 = 26, 48
GX = int(os.environ.get('GX', 35)); SGX = 105
FLOOR = 200.0; TOP = FLOOR + 100; DH = FLOOR - 424.0; HILL = 330.0
RAMP0 = 43; WALK0 = GX + 5
CLR = float(os.environ.get('CLR', 3.0))          # 성벽 앞 나무를 걷는 깊이(칸)
ROAD = float(os.environ.get('ROAD', 6.0))        # 성문 앞길을 걷는 깊이(칸)

xy, z0, H, st = load(V)
H0 = H.copy(); H = H.copy()
o = 16 + 257 * 257 * 4 + 8
cell = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4).copy()
info = g.read(g.tbl['MapInfo'][V])
D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128).copy()
E = np.frombuffer(info[0x10c800:], '<u2').reshape(128, 128).copy()
D_org = D.copy()
ty = cell[64:192, 64:192, 2]; fl = cell[64:192, 64:192, 3]

# ---- 1. 논리 ------------------------------------------------------------
# E 를 성문 2개(비트 4개)에서 3개(비트 8개)로 넓힌다: 새 성문은 기존 구역의 출입에 영향이 없다.
E2 = np.zeros_like(E)
for k in range(8):
    E2 |= ((E >> (k & 3)) & 1).astype(E.dtype) << k
E = E2
for x in range(WX0, WX1 + 1):
    for y in (WY, WY + 1):
        if D_org[x, y] != 127 or ty[x, y] in (0, 23, 25):
            ty[x, y] = 12
        D[x, y] = 127; E[x, y] = 0; fl[x, y] = 0
# 버팀벽: 진양 성문0 과 같은 꼴 (y-1, y+2 줄은 안쪽 2칸, 가운데 두 줄은 3칸)
for dx in (-3, -2, -1, 2, 3, 4):
    for y in (WY - 1, WY, WY + 1, WY + 2):
        if y in (WY - 1, WY + 2) and dx in (-3, 4): continue
        D[GX + dx, y] = 127; E[GX + dx, y] = 0; ty[GX + dx, y] = 12; fl[GX + dx, y] = 0
gate_cells = [(GX, WY), (GX, WY + 1), (GX + 1, WY), (GX + 1, WY + 1)]
for x, y in gate_cells:
    D[x, y] = 3 | 4; E[x, y] = 0xF0; ty[x, y] = 11; fl[x, y] = 0          # 새 성문(번호 2)이 부서졌을 때만
# 걷어 낸 숲 칸은 평지로
def front(x):                                   # 칸 x 에서 나무를 걷는 남쪽 한계(칸 y)
    return WY + 2 + np.where(np.abs(x - (GX + 1)) < 2.6, ROAD, CLR)
for x in range(WX0, WX1 + 1):
    for y in range(WY - 1, int(front(x + 0.5)) + 1):
        if ty[x, y] == 6 and D[x, y] != 127: ty[x, y] = 4
def toph(vx):                                   # 윗면 높이: 동쪽 끝 4칸에서 고지 높이(330)로 올라간다
    return TOP + (HILL - TOP) * float(np.clip((vx - RAMP0) / 4.0, 0, 1))
for vx in range(WX0, WX1 + 2):
    if GX <= vx <= GX + 2: continue
    for vy in (WY, WY + 1, WY + 2):
        H[64 + vx, 64 + vy] = max(toph(vx), H0[64 + vx, 64 + vy]) if vx < GX else toph(vx)
# 성문 동쪽 윗면은 걸어다니는 칸(낙양식): 고지와 맞닿은 칸에서 28 → 29 → 30 경사로 지형으로 이어진다
hill = np.zeros((128, 128), bool)
for x in range(128):
    for y in range(128):
        hill[x, y] = D_org[x, y] != 127 and H0[64 + x:66 + x, 64 + y:66 + y].min() > 320
wall = np.zeros((128, 128), bool)
for x in range(WALK0, WX1 + 1):
    for y in (WY, WY + 1):
        D[x, y] = 3; E[x, y] = 0xFF; ty[x, y] = 31 if y == WY else 9; fl[x, y] = 0; wall[x, y] = True
        for yy in (WY - 1, WY + 2):
            if D[x, yy] != 127 and not hill[x, yy]: ty[x, yy] = 10
def grow(m):
    o_ = m.copy()
    o_[1:] |= m[:-1]; o_[:-1] |= m[1:]; o_[:, 1:] |= m[:, :-1]; o_[:, :-1] |= m[:, 1:]
    o_[1:, 1:] |= m[:-1, :-1]; o_[:-1, :-1] |= m[1:, 1:]; o_[1:, :-1] |= m[:-1, 1:]; o_[:-1, 1:] |= m[1:, :-1]
    return o_
hillc = hill & ~wall & (ty != 3)
r28 = grow(wall) & hillc; r29 = grow(r28) & hillc & ~r28; r30 = grow(r29) & hillc & ~r28 & ~r29
ty[r28] = 28; ty[r29] = 29; ty[r30] = 30
print('경사로 칸 28/29/30:', r28.sum(), r29.sum(), r30.sum(), ' 28:', np.argwhere(r28).tolist())
assert r28.sum() >= 2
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
pas = (D != 127)
for x, y in gate_cells: pas[x, y] = False
s = flood((9, 60), pas)
print('성문을 닫은 채 본진에서 닿는 칸', s.sum(), '/', pas.sum(), ' 성벽 바로 뒤(GX,WY-2) 도달:', bool(s[GX, WY - 2]))
assert not any(pas[x, y] for x in range(WX0, WALK0) for y in (WY, WY + 1)), '성벽에 틈'
# ---- 1b. 300진 고지 앞 내리막(일방통행 비탈) --------------------------------
# 원본의 절벽 비탈(변형 0·25·34·35·39·42·44): 높은 쪽 줄 = 종류 20, 낮은 쪽 줄 = 종류 18, 양옆은 통행 불가. 내려가기만 된다.
RPX0, RPX1, RPY = 49, 52, 44                     # 비탈 칸 x=49..52, y=44(종류 20)·45(종류 18). 고지(330) → 성문 앞 평지(190)
RAMP_ON = not os.environ.get('NORAMP')
if RAMP_ON:
    for x in range(RPX0, RPX1 + 1):
        for y in range(39, RPY):                 # 고지 쪽 절벽을 메워 고지로
            if D[x, y] == 127: ty[x, y] = 4; D[x, y] = 3; E[x, y] = 0xFF; fl[x, y] = 0
        for y, k in ((RPY, 20), (RPY + 1, 18)):
            ty[x, y] = k; D[x, y] = 3; E[x, y] = 0xFF; fl[x, y] = 0
        for y in range(RPY + 2, RPY + 7):        # 평지 쪽 절벽을 깎아 평지로
            if D[x, y] == 127: ty[x, y] = 4; D[x, y] = 3; E[x, y] = 0xFF; fl[x, y] = 0
    for x in (RPX0 - 1, RPX1 + 1):               # 비탈 양옆은 막는다
        for y in (RPY, RPY + 1):
            ty[x, y] = 25; D[x, y] = 127; E[x, y] = 0; fl[x, y] = 0
    for vx in range(RPX0, RPX1 + 2):
        for vy in range(39, RPY + 1): H[64 + vx, 64 + vy] = max(H[64 + vx, 64 + vy], HILL)
        H[64 + vx, 64 + RPY + 1] = 265.0
        for vy in range(RPY + 2, RPY + 8): H[64 + vx, 64 + vy] = min(H[64 + vx, 64 + vy], 190.0)
    # 비탈 말고는 고지와 평지가 맞닿은 통행 칸이 없어야 한다
    cm = lambda x, y: H[64 + x:66 + x, 64 + y:66 + y].mean()
    for x in range(RPX0 - 3, RPX1 + 4):
        for y in range(RPY - 6, RPY + 8):
            if D[x, y] == 127 or ty[x, y] in (18, 20): continue
            for dx in (-1, 0, 1):
                for dy_ in (-1, 0, 1):
                    xx, yy = x + dx, y + dy_
                    if D[xx, yy] != 127 and ty[xx, yy] not in (18, 20):
                        assert abs(cm(x, y) - cm(xx, yy)) < 60, ('고지-평지 누수', x, y, xx, yy)
    print('내리막 비탈: 종류 20 칸', int((ty == 20).sum()), ' 종류 18 칸', int((ty == 18).sum()))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

dgr = int(round(KR * ((WY - SY) - (GX - SGX)) * 50 - KH * DH)); dgc = int(round(KC * ((GX - SGX) + (WY - SY)) * 50))
obj = g.read(0x6b2 + g.fbase[V]); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
src_gate = [r for r in recs if (r[2] - 64, r[3] - 64) == (SGX, SY)]; assert len(src_gate) == 3
for r in src_gate:
    q = list(r); q[0] = len(recs); q[2], q[3] = GX + 64, WY + 64
    q[4] = r[4] + 2 * dgc; q[5] = r[5] + 2 * dgr; recs.append(q)
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
import lzp2
spr_c, spr_d = lzp2.split(lzp2.unpack(g.read(0x697 + g.fbase[V])), n)
dgz = int(round(ZD * ((GX - SGX) - (WY - SY)) * 50 - ZH * DH))
for r in src_gate:
    dm = spr_d[r[0]].astype(np.int64)
    spr_d.append(np.where(dm > 0, dm + dgz, 0).astype('<u4'))
objlzp = lzp2.pack(lzp2.join(spr_c, spr_d))

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
objm, OX, OY, Oh, _, _ = wall3d.obj3d(V)
ocx, ocy = OX / 50 - 64, OY / 50 - 64
rc = '../export/v6/ray_h0.npy'
if os.path.exists(rc): ray = np.load(rc)
else: ray = mkxy.raycast(H0); np.save(rc, ray)
RX, RY = ray[..., 0] / 50 - 64, ray[..., 1] / 50 - 64
rng = np.random.default_rng(6)
def smooth_noise(cellpx, blur):
    a = np.kron(rng.random((1344 // cellpx + 1, 1536 // cellpx + 1)), np.ones((cellpx, cellpx)))[:1344, :1536]
    return np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur)), float) / 255
noise = smooth_noise(16, 9); noise2 = smooth_noise(6, 3)
# (a) 나무 걷기: 성벽 자리 ~ 앞쪽 한계까지의 물체 화소
edge = (noise - 0.5) * 1.6
rm = objm & (ocx > WX0 - 1) & (ocx < 47.2) & (ocy > WY - 0.5) & (ocy < front(ocx) + edge) & (Oh < 520)
rm &= ~((ocx > 44.5) & (Oh > 322))                     # 고지 가장자리 울타리는 남김
fence = objm & (ocx > 45.5) & (ocx < 51.5) & (ocy > WY - 1.2) & (ocy < WY + 3.2) & (Oh > 322)   # 성벽과 만나는 자리의 울타리는 걷는다
rm |= fence
r_, c_ = np.nonzero(rm)
trees = dict(r=r_, c=c_, rgb=np.stack([cv.col[2 * r_ + i, 2 * c_ + j] for i in (0, 1) for j in (0, 1)], 1),
             zl=(cv.z[r_, c_] & 0xFFFFFF).astype(np.int64), X=OX[r_, c_], Y=OY[r_, c_], h=Oh[r_, c_])
print('걷어 낸 나무 화소', len(r_))
# 바닥 채우기: 고지 풀밭 조각을 거울 타일로 깔고 어둡게
src = np.asarray(cv.col[1212:1288, 724:944], float)
ph, pw = src.shape[:2]
rr, cc = np.mgrid[0:2688, 0:3072]
tr = rr % (2 * ph); tr = np.where(tr >= ph, 2 * ph - 1 - tr, tr); tc = cc % (2 * pw); tc = np.where(tc >= pw, 2 * pw - 1 - tc, tc)
shade = np.kron(0.62 + 0.22 * noise + 0.10 * noise2, np.ones((2, 2)))[..., None]
fill = np.clip(src[tr, tc] * shade * np.array([0.92, 0.97, 0.9]), 0, 255).astype(np.uint8)
gh = bil(H0, np.clip(RX + 64, 0, 255), np.clip(RY + 64, 0, 255))
inzone = (RX > WX0 - 1) & (RX < 47.2) & (RY > WY - 0.6) & (RY < front(RX) + edge) & (gh < 212)
onhill = gh > 300
gz = ~objm & inzone                                    # 나무 사이로 보이던 숲 바닥(지형 화소)도 같이 칠한다
dark = np.kron(np.where(onhill, 1.45, np.where(RY < WY - 0.6, 0.55, 1.0)), np.ones((2, 2)))[..., None]
fill = (fill * dark).astype(np.uint8)
rm2 = np.kron(rm | gz, np.ones((2, 2), bool)).astype(bool)
cv.col[rm2] = fill[rm2]
cv.z[rm] = np.round(ZD * (ray[..., 0] - ray[..., 1]) - ZH * gh + Z0).astype(np.uint32)[rm]
cv.xy[rm] = ray[rm]
# (b) 걷은 나무를 성벽 뒤에 다시 심는다(가려져 있던 자리 메우기)
back = wp.sub(trees, (trees['Y'] / 50 - 64 < WY + 2.6))
wp.place(cv, back, 0, -3.3, 0)
back2 = wp.sub(trees, (trees['Y'] / 50 - 64 >= WY + 2.6) & (trees['Y'] / 50 - 64 < WY + 5.2))
wp.place(cv, back2, 1, -8.2, 0)
X_, Y_ = cv.xy[..., 0] / 50 - 64, cv.xy[..., 1] / 50 - 64
terr = (cv.z >> 24) == 0
def tint(alpha, ratio):
    a = np.kron(alpha * terr, np.ones((2, 2)))[..., None]
    cv.col = np.clip(cv.col * (1 - a) + cv.col * ratio * a, 0, 255).astype(np.uint8)
def blend(alpha, color):
    a = np.kron(alpha * terr, np.ones((2, 2)))[..., None]
    cv.col = np.clip(cv.col * (1 - a) + (cv.col.mean(2, keepdims=True) / 110.0 * color) * a, 0, 255).astype(np.uint8)
# (c) 성문 앞뒤 흙길
dirt = np.array([150.0, 128.0, 92.0])
dx_ = np.abs(X_ - (GX + 1.0)) / 1.25
al = np.clip(1.3 - dx_ + (noise - 0.5) * 0.9, 0, 1) * (Y_ > WY - 3.5) * np.clip((front(X_) + 0.5 - Y_) / 1.5, 0, 1) * np.clip((Y_ - (WY - 3.5)) / 1.5, 0, 1)
al = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.0)), float) / 255
blend(al * 0.9, dirt)
# (d) 바깥 발치 접지 그림자
band = np.clip(1 - (Y_ - (WY + 2.1)) / 0.9, 0, 1) * ((Y_ > WY + 1.9) & (X_ > WX0) & (X_ < WX1 + 1))
tint(band * 0.4, np.zeros(3))
# (e) 성벽·성문 부품
plain = {x: wp.extract(V, x, x + 1, 74.95, 78.6, 560) for x in (111, 112, 113, 114)}
gate = wp.extract(V, 102, 110, 73.4, 78.6)
gate = wp.sub(gate, ~((gate['Y'] / 50 - 64 > 77.3) & (gate['h'] > 470) & (gate['h'] < 520) & False))
dy = WY - SY
before = cv.col.copy()
def flat(sp): return wp.sub(sp, sp['h'] < 524 + 2.5)          # 성가퀴·난간을 뗀 것(고지와 한 평면이 되는 구간)
for x in range(WX1, WX0 - 1, -1):
    if GX - 3 <= x <= GX + 4: continue
    sx = 111 + x % 4; sp = plain[sx]; up = toph(x + 0.5) - TOP; b_ = 60
    if up > 0:
        wp.place(cv, sp, x - sx, dy, DH, bias=60)              # 밑동(원래 높이)을 먼저 깔고 그 위에 올린 것을 덮는다
    if x >= 46: sp = flat(sp); b_ = int(os.environ.get('HB', 500))
    wp.place(cv, sp, x - sx, dy, DH + up, bias=b_)
# 고지 위 구간: 포장 끝을 원래 지형색과 섞어 풀어 준다
Xc, Yc = cv.xy[..., 0] / 50 - 64, cv.xy[..., 1] / 50 - 64
fade = np.clip((WX1 + 1.4 - Xc) / 1.8, 0, 1)
fade = np.clip(fade + (noise - 0.5) * 0.5 * (fade < 1), 0, 1)
fade[~(cv.changed & (Xc > 46.5))] = 1
fa = np.kron(fade, np.ones((2, 2)))[..., None]
cv.col = (cv.col * fa + before * (1 - fa)).astype(np.uint8)
wp.place(cv, gate, (GX - 3) - 102, dy, DH, bias=60)
# (f) 내리막 비탈: 바뀐 높이로 지형 화소를 다시 그린다
if RAMP_ON:
    import hashlib
    rc2 = '../export/v6/ray_%s.npy' % hashlib.md5(H.tobytes()).hexdigest()[:10]
    if os.path.exists(rc2): ray2 = np.load(rc2)
    else: ray2 = mkxy.raycast(H); np.save(rc2, ray2)
    NX, NY = ray2[..., 0] / 50 - 64, ray2[..., 1] / 50 - 64
    chg = np.zeros((128, 128), bool)
    dv = np.abs(H - H0)[64:193, 64:193] > 1
    chg |= dv[:-1, :-1] | dv[1:, :-1] | dv[:-1, 1:] | dv[1:, 1:]
    chg[:, :38] = False; chg[:RPX0 - 2] = False          # 성벽 쪽 변경은 제외(이미 부품으로 그렸다)
    def incell(Xc_, Yc_):
        xi = np.clip(np.floor(Xc_).astype(int), 0, 127); yi = np.clip(np.floor(Yc_).astype(int), 0, 127)
        return chg[xi, yi]
    box = lambda Xc_, Yc_: (Xc_ > RPX0 - 1.7) & (Xc_ < RPX1 + 2.7) & (Yc_ > 38.5) & (Yc_ < RPY + 8.5)
    # 그 자리의 물체(울타리·나무)는 걷는다
    orm = objm & box(ocx, ocy) & ((cv.z >> 24) != 0) & ~cv.changed
    cv.z[orm] = 0
    terr2 = (cv.z >> 24) == 0
    m = terr2 & (incell(NX, NY) | incell(RX, RY) | orm) & (box(NX, NY) | box(RX, RY))
    hn = bil(H, np.clip(NX + 64, 0, 255), np.clip(NY + 64, 0, 255))
    h0n = bil(H0, np.clip(NX + 64, 0, 255), np.clip(NY + 64, 0, 255))
    # 원래 지형색: 새로 보이는 지점이 원화에서 그려져 있던 화소
    pr, pc = mkxy.project((NX + 64) * 50, (NY + 64) * 50, h0n)
    pr = np.clip(np.round(pr).astype(int), 0, 1343); pc = np.clip(np.round(pc).astype(int), 0, 1535)
    col0 = np.asarray(Image.open('../export/v6/v06_color.png').convert('RGB'))
    samp = col0[::2, ::2][pr, pc].astype(float)
    okold = (np.abs(hn - h0n) < 3) & ~objm[pr, pc] & (np.hypot(RX[pr, pc] - NX, RY[pr, pc] - NY) < 0.4)
    grass = np.asarray(fill[::2, ::2], float) / np.maximum(dark[::2, ::2], 1e-3)
    gx_, gy_ = np.gradient(H[64:193, 64:193])
    slope = np.hypot(gx_, gy_)
    sl = bil(np.pad(slope, ((64, 64), (64, 64)), 'edge'), np.clip(NX + 64, 0, 255), np.clip(NY + 64, 0, 255))
    n3 = (0.8 + 0.4 * noise2)[..., None]
    a2_ = mkxy.project((RPX0 + 2 + 64) * 50.0, (RPY + 1 + 64) * 50.0, 260.0)   # 왼쪽 옆의 원래 절벽면을 거울 타일로
    rr0, rc0 = int(a2_[0]) - 165 + 133, int(a2_[1]) - 210 + 93
    rsrc = np.asarray(Image.fromarray(np.ascontiguousarray(col0[::2, ::2][rr0:rr0 + 42, rc0:rc0 + 56])).filter(ImageFilter.GaussianBlur(1.2)), float)
    rr_, rcc_ = np.mgrid[0:1344, 0:1536]
    t1 = (rr_ + rcc_ // 3) % 84; t1 = np.where(t1 >= 42, 83 - t1, t1); t2 = (rcc_ + rr_ // 2) % 112; t2 = np.where(t2 >= 56, 111 - t2, t2)
    rock = rsrc[t1, t2] * (0.7 + 0.45 * noise)[..., None] * (0.85 + 0.3 * noise2)[..., None]
    dirt2 = np.array([158.0, 136.0, 98.0]) * (0.8 + 0.3 * noise)[..., None] * n3
    onramp = (NX >= RPX0) & (NX < RPX1 + 1) & (NY >= RPY - 0.3) & (NY < RPY + 2.3)
    # 비탈 폭의 가운데가 진하고 가장자리는 풀
    wgt = np.clip(1.6 - np.abs(NX - (RPX0 + RPX1 + 1) / 2) / 1.3, 0, 1)[..., None]
    newc = np.where((hn > 300)[..., None], grass * 1.45, grass * 0.85)
    newc = np.where((sl > 55)[..., None] & ~onramp[..., None], rock, newc)
    newc = np.where(onramp[..., None], dirt2 * wgt + newc * 0.8 * (1 - wgt), newc)
    # 고지 위·평지의 비탈 들머리에도 흙길을 조금
    near = np.clip(1.2 - np.abs(NY - (RPY + 1)) / 3.0, 0, 1)[..., None] * wgt * 0.55
    newc = np.where(onramp[..., None] | (sl > 55)[..., None], newc, newc * (1 - near) + dirt2 * near)
    newc = np.where((okold & ~incell(NX, NY))[..., None], samp, newc)
    up2 = np.kron(m, np.ones((2, 2), bool)).astype(bool)
    big = np.kron(np.clip(newc, 0, 255).astype(np.uint8), np.ones((2, 2, 1), np.uint8))
    cv.col[up2] = big[up2]
    cv.z[m] = np.round(ZD * (ray2[..., 0] - ray2[..., 1]) - ZH * hn + Z0).astype(np.uint32)[m]
    cv.xy[m] = ray2[m]
    print('비탈 다시 그린 화소', int(m.sum()), ' 걷은 물체 화소', int(orm.sum()))
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
a = P(WX0, WY, 200); b = P(WX1 + 2, WY + 2, 300)
box = (max(0, int(a[0]) - 200), int(b[1]) - 330, int(b[0]) + 260, int(a[1]) + 240)
out.crop(box).save(os.path.join(OUT, 'preview.png')); print('견본 상자', box)
if RAMP_ON:
    a2 = P(RPX0 + 2, RPY + 1, 260)
    out.crop((int(a2[0]) - 420, int(a2[1]) - 330, int(a2[0]) + 420, int(a2[1]) + 330)).save(os.path.join(OUT, 'ramp_preview.png'))
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
orig = np.asarray(Image.open('../export/v6/v06_color.png').convert('RGB')).astype(int)
changed = np.abs(np.asarray(out).astype(int) - orig).sum(2) > 12
def patch_g1t(fid, name):
    b = bytearray(g.read(fid)); side = int(round(((len(b) - 44) // 4) ** .5))
    old = np.frombuffer(bytes(b[44:44 + side * side * 4]), np.uint8).reshape(side, side, 4).copy()
    ox, oy = 312, 546
    scx, scy = (0.205, 0.205) if side == 512 else (0.205 * 192 / 512, 0.205 * 192 / 354)
    w, h = int(round(3072 * scx)), int(round(2688 * scy))
    small = np.asarray(out.resize((w, h), Image.LANCZOS))
    chg = np.asarray(Image.fromarray((changed * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)) > 40
    X0, Y0 = int(round(ox * scx)), int(round(oy * scy))
    hh = min(side, h - Y0); ww = min(side, w - X0)
    reg = small[Y0:Y0 + hh, X0:X0 + ww]; cm = chg[Y0:Y0 + hh, X0:X0 + ww] & (old[:hh, :ww, 3] > 0)
    old[:hh, :ww][cm] = np.dstack([reg[..., 2], reg[..., 1], reg[..., 0], np.full(reg.shape[:2], 255, np.uint8)])[cm]
    b[44:44 + side * side * 4] = old.tobytes()
    Image.fromarray(old[:, :, [2, 1, 0, 3]]).save(os.path.join(OUT, name + '.png'))
    return bytes(b)
gr0 = mkxy.grids(H0)
files = {'Stage': stage, 'XY': np.clip(np.round(cv.xy), 0, 65535).astype('<u2').tobytes(), 'Z': cv.z.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': genmap.make_mapinfo(D, E, ty),
         'MiniMap': patch_g1t(g.tbl['MiniMap'][V], 'minimap'), 'MidMap': patch_g1t(g.tbl['MidMap'][V], 'midmap'),
         'Grids': mkxy.grids(H), 'GFlat': gr0, 'GStairs': gr0, 'ObjS12': objnew, 'ObjLZP': objlzp}
for fn in os.listdir(OUT):
    if fn.endswith('.bin'): os.remove(os.path.join(OUT, fn))
cfg = {'clone': V, 'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, bb in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(bb); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
np.save(os.path.join(OUT, 'D.npy'), D); np.save(os.path.join(OUT, 'E.npy'), E)
print('파일 생성 완료')
