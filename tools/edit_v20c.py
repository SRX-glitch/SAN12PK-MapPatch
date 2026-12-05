"""건업(변형 20) 편집 6판: 부품 배치 방식으로 성벽을 다시 그림(ANALYSIS 15절 규칙).
 - 성벽 y=44,45, 윗면 300(원본과 같은 +100), 서쪽 끝은 산에 묻고 동쪽 끝은 언덕 위 초소로 마감
 - 성문 (GX..GX+1), 계단은 성벽 안쪽(-y, 언덕 위)에 원본 계단 부품
 - 그림·Z·XY 는 wallparts 로 깊이 판정하며 배치
출력: ../export/new20/   (--fast: 그림 견본만)"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
from proj import g, s12map, load
import mkxy, genmap
import wallparts as wp

V = 20; OUT = '../export/new20'; os.makedirs(OUT, exist_ok=True)
WY = 44; SY = 80                 # 새 성벽 칸 y, 부품 원본(건업 성문1 성벽) 칸 y
WX0, WX1 = 16, 70                # 성벽 칸 x 범위
TX = WX1 + 1                     # 초소 칸 x = TX, TX+1
GX = 27                          # 성문 칸 x = GX, GX+1 (바닥 200)
SX = 66                          # 계단(안쪽 y=WY-2,WY-1): 단 SX,SX+1 / 15: SX+2,SX+3 / 14: SX+4
TOP, HILL = 300.0, 256.0
WALK0, WALK1 = GX + 5, WX1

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
for x in range(WX0, TX + 3):
    for y in (WY, WY + 1):
        D[x, y] = 127; ty[x, y] = 12; fl[x, y] = 0
for x in list(range(GX - 3, GX)) + list(range(GX + 2, GX + 5)):      # 성문 옆 버팀벽(두께 4칸)
    for y in (WY - 1, WY + 2):
        D[x, y] = 127; ty[x, y] = 12
gate_cells = [(GX, WY), (GX, WY + 1), (GX + 1, WY), (GX + 1, WY + 1)]
for vx in range(WX0, TX + 4):
    if GX <= vx <= GX + 2: continue
    for vy in (WY, WY + 1, WY + 2):
        H[64 + vx, 64 + vy] = TOP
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
south = flood((8, 60), D == 7)
north = (D == 7) & ~south
assert north[61, 8] and not south[61, 8] and south[30, 60], '성벽이 계곡을 막지 못함'
hill = flood((60, 50), D == 4)
assert hill[70, 42], '언덕 북쪽이 남쪽과 끊김'
print('바깥(남) 칸', south.sum(), '성벽 뒤(북) 칸', north.sum())
def emask(f): return sum(1 << k for k in range(16) if f(k & 1, k >> 1 & 1, k >> 2 & 1, k >> 3 & 1))
E_N = emask(lambda g0, g1, g2, g3: g3 or (g1 and g0))
E_B = emask(lambda g0, g1, g2, g3: g1 or (g3 and g0))
E_I = emask(lambda g0, g1, g2, g3: g2 and (g1 or (g3 and g0)))
E[:] = 0
D[south] = 15; E[south] = 0xFFFF
E[north] = E_N
for x, y in walk_cells:
    D[x, y] = 4; ty[x, y] = 31 if y == WY else 9; fl[x, y] = 0       # 안쪽(계단 쪽) 줄 31, 바깥줄 9
    for yy in (WY - 1, WY + 2):
        if D[x, yy] != 127 and D_org[x, yy] != 127: ty[x, yy] = 10
ty[SX, WY] = 9                                                       # 단과 맞닿은 개구부
stair_cells = []
for k, t in enumerate((13, 13, 15, 15, 14)):
    for y in (WY - 2, WY - 1):
        assert D_org[SX + k, y] == 4, (SX + k, y)
        ty[SX + k, y] = t; D[SX + k, y] = 4; fl[SX + k, y] = 0; stair_cells.append((SX + k, y))
for x in range(SX - 1, SX + 6):
    for y in (WY - 3, WY - 2, WY - 1):
        if (x, y) not in stair_cells and D[x, y] == 4: ty[x, y] = 10
for k, hv in enumerate((TOP, TOP, TOP, TOP - (TOP - HILL) / 3, TOP - 2 * (TOP - HILL) / 3, HILL)):
    for vy in (WY - 2, WY - 1):
        H[64 + SX + k, 64 + vy] = hv
for zv in (4, 5, 6): E[D == zv] = E_B
E[D == 0] = E_I
for x, y in gate_cells:
    D[x, y] = 7 | 8; E[x, y] = E_N; ty[x, y] = 11; fl[x, y] = 0
E[D == 127] = 0
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

obj = g.read(0x6b2 + g.fbase[V]); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
SGX = 96
dg = P(GX, WY, 200.0) - P(SGX, SY, 200.0)
dg = np.array([2 * round(dg[0] / 2), 2 * round(dg[1] / 2)])
src_gate = [r for r in recs if (r[2] - 64, r[3] - 64) == (SGX, SY)]; assert len(src_gate) == 3
for r in src_gate:
    q = list(r); q[0] = len(recs); q[2], q[3] = GX + 64, WY + 64
    q[4] = int(r[4] + dg[0]); q[5] = int(r[5] + dg[1]); recs.append(q)
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)

# ---- 2. 그림: 부품 배치 ---------------------------------------------------
cv = wp.Canvas(V)
# 바깥 발치의 접지 그림자(지형에 칠함)
X_, Y_ = cv.xy[..., 0] / 50 - 64, cv.xy[..., 1] / 50 - 64
from proj import bil
ground = bil(H0, np.clip(X_ + 64, 0, 255), np.clip(Y_ + 64, 0, 255))
band = np.clip(1 - (Y_ - (WY + 2.15)) / 0.9, 0, 1) * ((Y_ > WY + 2.0) & (X_ > WX0) & (X_ < 60) & (ground < 206) & ((cv.z >> 24) == 0))
f = 1 - 0.38 * np.kron(band, np.ones((2, 2)))
cv.col = np.clip(cv.col * f[..., None], 0, 255).astype(np.uint8)
plain = {x: wp.extract(V, x, x + 1, 79.4, 82.8, 330) for x in (84, 85, 86, 87)}
gate = wp.extract(V, 93, 101, 78.4, 83.6, 420)
stairs = wp.extract(V, 88.6, 94.05, 77.6, 80.02, 330)
tower = wp.extract(V, 80.4, 83.3, 55.45, 58.45, 440)       # y축 성벽 끝의 독립 초소(건업 (81,56))
dy = WY - SY
wp.place(cv, tower, TX - 80.5, (WY + 2) - 58, 0, bias=40)
WT = float(os.environ.get('WT', 18.5))                         # 서쪽 끝 초소(산에 반쯤 묻힘)
wp.place(cv, tower, WT - 80.5, (WY + 2) - 58, 0, bias=40)
wp.place(cv, stairs, SX - 89, dy, 0, bias=40)
for x in range(WX1, int(WT + 2.5) - 1, -1):
    if GX - 3 <= x <= GX + 4: continue
    s = plain[84 + x % 4]
    wp.place(cv, s, x - (84 + x % 4), dy, -19.0, bias=40)       # 늪(181) 구간의 발치를 채우는 아래 겹
    wp.place(cv, s, x - (84 + x % 4), dy, 0, bias=40)
wp.place(cv, gate, (GX - 3) - 93, dy, 0, bias=40)
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
a = P(WX0, WY, 200); b = P(TX + 2, WY + 2, 300)
box = (int(a[0]) - 160, int(b[1]) - 330, int(b[0]) + 260, int(a[1]) + 220)
out.crop(box).save(os.path.join(OUT, 'preview_v6.png')); print('견본 상자', box)
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
changed = np.kron(cv.changed, np.ones((2, 2), bool)) | (f < 0.98)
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
HS_ = H0.copy()
for x, y in stair_cells:
    HS_[64 + x:64 + x + 2, 64 + y:64 + y + 2] = H[64 + x:64 + x + 2, 64 + y:64 + y + 2]
files = {'Stage': stage, 'XY': np.clip(np.round(cv.xy), 0, 65535).astype('<u2').tobytes(), 'Z': cv.z.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': genmap.make_mapinfo(D, E, ty),
         'MiniMap': patch_g1t(g.tbl['MiniMap'][V], 'minimap'), 'MidMap': patch_g1t(g.tbl['MidMap'][V], 'midmap'),
         'Grids': mkxy.grids(H), 'GFlat': mkxy.grids(H0), 'GStairs': mkxy.grids(HS_), 'ObjS12': objnew}
for fn in os.listdir(OUT):
    if fn.endswith('.bin'): os.remove(os.path.join(OUT, fn))
cfg = {'clone': V, 'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, bb in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(bb); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
np.save(os.path.join(OUT, 'D.npy'), D); np.save(os.path.join(OUT, 'E.npy'), E)
print('파일 생성 완료')
