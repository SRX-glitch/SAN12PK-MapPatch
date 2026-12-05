"""건업(변형 20) 편집 2판: 낙양식 «성문 달린 성벽».
서쪽 산 ~ 언덕 서쪽 끝을 X축 성벽(y=44,45)으로 막고 가운데에 4번째 성문을 단다.
그림은 건업 동쪽 성문(성문1, 칸 (96,80)) 주변 성벽을 평행이동 복사.
출력: ../export/new20/"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image, ImageDraw, ImageFilter
from proj import g, s12map, load
import mkxy, genmap
from mkxy import ZD, ZH, Z0

V = 20; OUT = '../export/new20'; os.makedirs(OUT, exist_ok=True)
WY = 44                       # 성벽 칸 y = 44, 45
WX0, WX1 = 20, int(os.environ.get('WX1', 62))             # 성벽 칸 x 범위(양 끝은 산·언덕 속)
GX = int(os.environ.get('GX', 27))   # 성문 칸 x = GX, GX+1
SRC_GX, SRC_Y = 96, 80        # 원본 성문1 칸
PLAIN = [int(t) for t in os.environ.get('PLAIN', '88,89,90,91').split(',')]   # 복사해 쓸 민성벽 구간(원본 x)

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
def src_row(x):               # 새 성벽의 칸 x -> 그림을 가져올 원본 칸 x
    if GX - 3 <= x <= GX + 4: return SRC_GX + (x - GX)
    k = x - WX0 if x < GX else x - (GX + 5)
    return PLAIN[k % len(PLAIN)]
for x in range(WX0, WX1 + 1):
    for y in (WY, WY + 1):
        if D[x, y] != 127: D[x, y] = 127; ty[x, y] = 12; fl[x, y] = 0
for x in list(range(GX - 2, GX)) + list(range(GX + 2, GX + 4)):      # 성문 옆 두꺼운 부분
    for y in (WY - 1, WY + 2):
        D[x, y] = 127; ty[x, y] = 12
gate_cells = [(GX, WY), (GX, WY + 1), (GX + 1, WY), (GX + 1, WY + 1)]
TOP = 281.0; WALK0, WALK1 = GX + 5, WX1       # 성벽 윗면 높이, 걸어 다닐 수 있는 구간(성문 동쪽 ~ 언덕)
def top_h(vx): return TOP
SX = 57                       # 계단 블록(언덕 쪽 y=WY+2,WY+3): 단 x=SX,SX+1 / 계단 SX+2,SX+3(종류 15) / SX+4(종류 14)
HILL = 256.0
for vx in range(WX0, WX1 + 2):
    if GX <= vx <= GX + 2: continue          # 성문 통로는 바닥 높이 그대로
    for vy in (WY, WY + 1, WY + 2):
        H[64 + vx, 64 + vy] = top_h(vx)
walk_cells = [(x, y) for x in range(WALK0, WALK1 + 1) for y in (WY, WY + 1)]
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
south = flood((8, 60), D == 7)            # 공격측 본진 쪽
north = (D == 7) & ~south
assert north[61, 8] and not south[61, 8] and south[30, 60], '성벽이 계곡을 막지 못함'
print('바깥(남) 칸', south.sum(), '성벽 뒤(북) 칸', north.sum())
def emask(f):                 # f(부서진 성문 집합 k) -> u16
    return sum(1 << k for k in range(16) if f(k & 1, k >> 1 & 1, k >> 2 & 1, k >> 3 & 1))
E_N = emask(lambda g0, g1, g2, g3: g3 or (g1 and g0))
E_B = emask(lambda g0, g1, g2, g3: g1 or (g3 and g0))
E_I = emask(lambda g0, g1, g2, g3: g2 and (g1 or (g3 and g0)))
E[:] = 0
D[south] = 15; E[south] = 0xFFFF
E[north] = E_N                              # D 는 7 그대로(새 성문 안쪽, 나머지 성문 바깥)
for x, y in walk_cells:
    D[x, y] = 4; ty[x, y] = 9 if y == WY else 31; fl[x, y] = 0     # 바깥줄 9, 언덕 쪽 줄 31(난간)
    for yy in (WY - 1, WY + 2):              # 성벽 옆 비탈 칸
        if D[x, yy] != 127 and D_org[x, yy] != 127: ty[x, yy] = 10
# 계단(원본 구조: 단 13·13, 계단 15·15, 14 / 단과 맞닿은 성벽 칸은 난간 없는 9)
ty[SX, WY + 1] = 9
stair_cells = []
for k, t in enumerate((13, 13, 15, 15, 14)):
    for y in (WY + 2, WY + 3):
        assert D_org[SX + k, y] == 4, (SX + k, y)
        ty[SX + k, y] = t; D[SX + k, y] = 4; fl[SX + k, y] = 0; stair_cells.append((SX + k, y))
for x in range(SX - 1, SX + 6):              # 계단 둘레는 가장자리 칸
    for y in (WY + 2, WY + 3, WY + 4):
        if (x, y) not in stair_cells and D[x, y] == 4: ty[x, y] = 10
for k, hv in enumerate((TOP, TOP, TOP, TOP - (TOP - HILL) / 3, TOP - 2 * (TOP - HILL) / 3, HILL)):
    for vy in (WY + 3, WY + 4):
        H[64 + SX + k, 64 + vy] = hv
for zv in (4, 5, 6): E[D == zv] = E_B
E[D == 0] = E_I
for x, y in gate_cells:
    D[x, y] = 7 | 8; E[x, y] = E_N; ty[x, y] = 11; fl[x, y] = 0
E[D == 127] = 0
print('E: 북 %04x 외성 %04x 내성 %04x' % (E_N, E_B, E_I))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

# 물체: 성문1 의 레코드 3개를 복사해 끝에 붙인다 = 4번째 성문
obj = g.read(0x6b2 + g.fbase[V]); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
def P(cx, cy, h):             # 128격자 좌표 -> 원화 화소 (x, y)
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
HS = float(H0[64 + SRC_GX, 64 + SRC_Y + 3]); HD = 181.0
def shift(xd, xs):            # 원본 칸 xs 의 성벽 그림을 새 칸 xd 로 옮기는 화면 이동량
    return P(xd, WY, HD) - P(xs, SRC_Y, HS)
dg = shift(GX, SRC_GX)
src_gate = [r for r in recs if (r[2] - 64, r[3] - 64) == (SRC_GX, SRC_Y)]; assert len(src_gate) == 3
for r in src_gate:
    q = list(r); q[0] = len(recs); q[2], q[3] = GX + 64, WY + 64
    q[4] = int(round(r[4] + dg[0])); q[5] = int(round(r[5] + dg[1])); recs.append(q)
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
print('물체 레코드', n, '->', len(recs), ' 성문 그림 위치', recs[-3][4:6], '이동량', np.round(dg))

# ---- 2. 원화 ------------------------------------------------------------
src = np.asarray(Image.open('../export/v20/v20_color.png').convert('RGB')).astype(np.float32)
img = src.copy(); changed = np.zeros(img.shape[:2], bool)
xyf = mkxy.raycast(H) if '--fast' not in sys.argv else xy
zarr = np.frombuffer(genmap.make_z(H, xyf, z0), '<u4').reshape(1344, 1536).copy()
YA, YB, HTOP = -0.12, 2.18, 122.0
order = list(range(WX1, WX0 - 1, -1))        # 먼 쪽(x 큰 쪽 = 화면 위)부터
for x in order:
    xs = src_row(x); d = shift(x, xs)
    # 앞을 가리는 지형(언덕)이 있으면 그 높이 아래는 그리지 않는다
    front = max(float(H0[64 + x:64 + x + 2, 64 + WY + 2:64 + WY + 4].max()), HD)
    base = HD if front < HD + 20 else front
    pts = [P(x + i, WY + j, h) for i in (0, 1) for j in (YA, YB) for h in (base, HD + HTOP)]
    m = Image.new('L', (3072, 2688), 0)
    hull = sorted(map(tuple, pts))
    def cross(o_, a, b): return (a[0] - o_[0]) * (b[1] - o_[1]) - (a[1] - o_[1]) * (b[0] - o_[0])
    lo, up = [], []
    for p in hull:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(hull):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    poly = lo[:-1] + up[:-1]
    bx0 = int(min(p[0] for p in poly)) - 2; bx1 = int(max(p[0] for p in poly)) + 3
    by0 = int(min(p[1] for p in poly)) - 2; by1 = int(max(p[1] for p in poly)) + 3
    mm = Image.new('L', (bx1 - bx0, by1 - by0), 0)
    ImageDraw.Draw(mm).polygon([(p[0] - bx0, p[1] - by0) for p in poly], fill=255)
    al = np.asarray(mm.filter(ImageFilter.GaussianBlur(0.7))).astype(np.float32)[..., None] / 255
    sx, sy = int(round(bx0 - d[0])), int(round(by0 - d[1]))
    patch = src[sy:sy + (by1 - by0), sx:sx + (bx1 - bx0)]
    img[by0:by1, bx0:bx1] = img[by0:by1, bx0:bx1] * (1 - al) + patch * al
    solid = al[..., 0] > 0.5
    changed[by0:by1, bx0:bx1] |= solid
    # Z: 이 조각의 성벽 중심선 깊이 + 물체 표시
    ys, xs_ = np.nonzero(solid)
    zarr[(ys + by0) // 2, (xs_ + bx0) // 2] |= 0x30000000
out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
out.save(os.path.join(OUT, 'color.png'))
c0 = P(WX0, WY, HD); c1 = P(WX1, WY, HD)
out.crop((int(c0[0]) - 150, int(c1[1]) - 250, int(c1[0]) + 200, int(c0[1]) + 150)).save(os.path.join(OUT, 'preview_site.png'))
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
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
xyb = np.clip(np.round(xyf), 0, 65535).astype('<u2').tobytes()
gr = mkxy.grids(H)
HS_ = H0.copy()                              # GStairs = 성벽 없이 계단만 올린 높이, GFlat = 평지
for x, y in stair_cells:
    HS_[64 + x:64 + x + 2, 64 + y:64 + y + 2] = H[64 + x:64 + x + 2, 64 + y:64 + y + 2]
files = {'Stage': stage, 'XY': xyb, 'Z': zarr.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': genmap.make_mapinfo(D, E, ty),
         'MiniMap': patch_g1t(g.tbl['MiniMap'][V], 'minimap'), 'MidMap': patch_g1t(g.tbl['MidMap'][V], 'midmap'),
         'Grids': gr, 'GFlat': mkxy.grids(H0), 'GStairs': mkxy.grids(HS_), 'ObjS12': objnew}
for f in os.listdir(OUT):
    if f.endswith('.bin'): os.remove(os.path.join(OUT, f))
cfg = {'clone': V, 'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, b in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(b); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
np.save(os.path.join(OUT, 'D.npy'), D); np.save(os.path.join(OUT, 'E.npy'), E)
