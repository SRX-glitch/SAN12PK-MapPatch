"""건업(변형 20) 편집 7판: 낙양식 — 언덕에서 성벽 윗면으로 그대로 이어진다(ANALYSIS 15-8 A).
 - 성벽 y=44,45, 윗면 = 언덕 높이 256. 동쪽 끝은 언덕 절벽에 박히고 끝을 경사로 지형 28·29·30 이 감싼다.
 - 성문 (GX..GX+1): 성문 부품만 발치를 땅 아래까지 드러내 원래 높이로 보이게 한다.
 - 계단·초소 없음. 서쪽 끝은 산에 묻힘.
출력: ../export/new20/   (--fast: 그림 견본만)"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
from proj import g, s12map, load, bil
import mkxy, genmap
import wallparts as wp

V = 20; OUT = '../export/new20'; os.makedirs(OUT, exist_ok=True)
WY = 44; SY = 80
WX0, WX1 = int(os.environ.get('WX0', 17)), 62
GX = int(os.environ.get('GX', 27))
TOP = 256.0; DH = TOP - 300.0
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
for x in range(WX0, WX1 + 1):
    for y in (WY, WY + 1):
        D[x, y] = 127; ty[x, y] = 12; fl[x, y] = 0
for x in list(range(GX - 3, GX)) + list(range(GX + 2, GX + 5)):
    for y in (WY - 1, WY + 2):
        D[x, y] = 127; ty[x, y] = 12
gate_cells = [(GX, WY), (GX, WY + 1), (GX + 1, WY), (GX + 1, WY + 1)]
for vx in range(WX0, WX1 + 2):
    if GX <= vx <= GX + 2: continue
    for vy in (WY, WY + 1, WY + 2):
        H[64 + vx, 64 + vy] = max(TOP, H0[64 + vx, 64 + vy]) if vx < GX else TOP
# 성문 자리를 논리상으로도 44 낮춘다(그림은 성문 발치를 그만큼 내려 그렸다) — 문짝 스프라이트·부대의 깊이가 성벽과 맞게 된다
HG = H0.copy()
for vy, d in ((WY - 3, 14), (WY - 2, 29), (WY - 1, 44), (WY, 44), (WY + 1, 44), (WY + 2, 44), (WY + 3, 44), (WY + 4, 29), (WY + 5, 14)):
    for vx in (GX, GX + 1, GX + 2): HG[64 + vx, 64 + vy] = H0[64 + vx, 64 + vy] - d
    if vy <= WY - 2 or vy >= WY + 3:
        for vx in (GX - 1, GX + 3): HG[64 + vx, 64 + vy] = H0[64 + vx, 64 + vy] - d / 2
pit = HG != H0
H[pit] = HG[pit]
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
print('바깥(남) 칸', south.sum(), '성벽 뒤(북) 칸', north.sum())
def emask(f): return sum(1 << k for k in range(16) if f(k & 1, k >> 1 & 1, k >> 2 & 1, k >> 3 & 1))
E_N = emask(lambda g0, g1, g2, g3: g3 or (g1 and g0))
E_B = emask(lambda g0, g1, g2, g3: g1 or (g3 and g0))
E_I = emask(lambda g0, g1, g2, g3: g2 and (g1 or (g3 and g0)))
E[:] = 0
D[south] = 15; E[south] = 0xFFFF
E[north] = E_N
wall = np.zeros((128, 128), bool)
for x, y in walk_cells:
    D[x, y] = 4; ty[x, y] = 31 if y == WY else 9; fl[x, y] = 0; wall[x, y] = True
    for yy in (WY - 1, WY + 2):
        if D[x, yy] != 127 and D_org[x, yy] != 127 and D_org[x, yy] != 4: ty[x, yy] = 10
# 낙양식 경사로: 성벽 윗면에 맞닿은 언덕 칸 = 28, 그 바깥 29, 그 바깥 30 (언덕 칸에만)
hillc = (D_org == 4) & ~wall
def grow(m):
    o_ = m.copy()
    o_[1:] |= m[:-1]; o_[:-1] |= m[1:]; o_[:, 1:] |= m[:, :-1]; o_[:, :-1] |= m[:, 1:]
    o_[1:, 1:] |= m[:-1, :-1]; o_[:-1, :-1] |= m[1:, 1:]; o_[1:, :-1] |= m[:-1, 1:]; o_[:-1, 1:] |= m[1:, :-1]
    return o_
r28 = grow(wall) & hillc; r29 = grow(r28) & hillc & ~r28; r30 = grow(r29) & hillc & ~r28 & ~r29
ty[r28] = 28; ty[r29] = 29; ty[r30] = 30
print('경사로 칸 28/29/30:', r28.sum(), r29.sum(), r30.sum(), ' 28 예:', np.argwhere(r28)[:6].tolist())
assert r28.sum() >= 4
for zv in (4, 5, 6): E[D == zv] = E_B
E[D == 0] = E_I
for x, y in gate_cells:
    D[x, y] = 7 | 8; E[x, y] = E_N; ty[x, y] = 11; fl[x, y] = 0
E[D == 127] = 0
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

from mkxy import KC, KR, KH
SGX = 96
dgr = int(round(KR * ((WY - SY) - (GX - SGX)) * 50 - KH * DH)); dgc = int(round(KC * ((GX - SGX) + (WY - SY)) * 50))
obj = g.read(0x6b2 + g.fbase[V]); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
src_gate = [r for r in recs if (r[2] - 64, r[3] - 64) == (SGX, SY)]; assert len(src_gate) == 3
for r in src_gate:
    q = list(r); q[0] = len(recs); q[2], q[3] = GX + 64, WY + 64
    q[4] = r[4] + 2 * dgc; q[5] = r[5] + 2 * dgr; recs.append(q)
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
# 스프라이트 파일 뒤쪽에는 «레코드마다 하나씩» 깊이 그림이 있다(ANALYSIS 16-2). 레코드를 늘리면 같이 늘려야 한다.
import lzp2
from mkxy import ZD, ZH
spr_c, spr_d = lzp2.split(lzp2.unpack(g.read(0x697 + g.fbase[V])), n)
dgz = int(round(ZD * ((GX - SGX) - (WY - SY)) * 50 - ZH * DH))
for r in src_gate:
    dm = spr_d[r[0]].astype(np.int64)
    spr_d.append(np.where(dm > 0, dm + dgz, 0).astype('<u4'))
objlzp = lzp2.pack(lzp2.join(spr_c, spr_d))

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
X_, Y_ = cv.xy[..., 0] / 50 - 64, cv.xy[..., 1] / 50 - 64
ground = bil(H0, np.clip(X_ + 64, 0, 255), np.clip(Y_ + 64, 0, 255))
terr = (cv.z >> 24) == 0
def tint(alpha, ratio):                       # 지형 화소만 색 비율로 물들임(half-res alpha)
    a = np.kron(alpha * terr, np.ones((2, 2)))[..., None]
    cv.col = np.clip(cv.col * (1 - a) + cv.col * ratio * a, 0, 255).astype(np.uint8)
def mean_col(m):
    return np.asarray(cv.col[::2, ::2][m & terr], float).mean(0)
# (a) 언덕 위 흙길: 성벽 끝에서 언덕으로 번지는 흙바닥
dirt = mean_col((X_ > 25) & (X_ < 30) & (Y_ > 48) & (Y_ < 54))
grass = mean_col((X_ > 60) & (X_ < 68) & (Y_ > 44) & (Y_ < 50) & (ground > 250))
ex, ey = WX1 + 1.0, WY + 1.2
d1 = np.sqrt(((X_ - ex) / 4.2) ** 2 + ((Y_ - ey) / 3.0) ** 2)                 # 성벽 끝 둘레
d2 = np.abs(Y_ - (WY + 2.6)) / 1.3 + np.clip(57 - X_, 0, 9) + np.clip(X_ - ex, 0, 9) / 3   # 남쪽 옆을 따라
rng = np.random.default_rng(3)
noise = np.kron(rng.random((1344 // 16 + 1, 1536 // 16 + 1)), np.ones((16, 16)))[:1344, :1536]
from PIL import ImageFilter
noise = np.asarray(Image.fromarray((noise * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), float) / 255
al = np.clip(1.25 - np.minimum(d1, d2) + (noise - 0.5) * 0.9, 0, 1) * (ground > 248)
al = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5)), float) / 255
pave = np.array([168.0, 142.0, 98.0])                    # 성벽 윗면 포장의 평균색에 가까운 흙색
print('색 dirt', dirt.round(), 'grass', grass.round())
tint(al * 0.7, (0.5 * dirt + 0.5 * pave) / grass)
# (b) 바깥 발치 접지 그림자
band = np.clip(1 - (Y_ - (WY + 2.15)) / 0.9, 0, 1) * ((Y_ > WY + 2.0) & (X_ > WX0) & (X_ < 58) & (ground < 206))
tint(band * 0.38, np.array([0.0, 0.0, 0.0]) + 0.0)
before = cv.col.copy()
plain = {x: wp.extract(V, x, x + 1, 79.4, 82.8, 330) for x in (84, 85, 86, 87)}
gate = wp.extract(V, 93, 101, 78.4, 83.6, 420)
dy = WY - SY
# 언덕과 맞닿는 구간은 성가퀴·난간(윗면보다 높은 화소)을 떼어 언덕과 한 평면이 되게 한다
def flat(s): return wp.sub(s, s['h'] < 300 + 2.5)
for x in range(WX1, WX0 - 1, -1):
    if GX - 3 <= x <= GX + 4: continue
    s = plain[84 + x % 4]
    b_ = 60
    if x >= 56: s = flat(s); b_ = int(os.environ.get('HB', 500))
    wp.place(cv, s, x - (84 + x % 4), dy, DH, bias=b_)
# 언덕 위 구간: 포장 끝과 남쪽 가장자리를 흙바닥으로 풀어 준다
Xc, Yc = cv.xy[..., 0] / 50 - 64, cv.xy[..., 1] / 50 - 64
fade = np.minimum(np.clip((WX1 + 1.6 - Xc) / 2.0, 0, 1), np.where(Xc > 57.5, np.clip((WY + 2.1 - Yc) / 0.35, 0, 1), 1))
fade = np.clip(fade + (noise - 0.5) * 0.5 * (fade < 1), 0, 1)
fade[~(cv.changed & (Xc > 56.5))] = 1
fa = np.kron(fade, np.ones((2, 2)))[..., None]
cv.col = (cv.col * fa + before * (1 - fa)).astype(np.uint8)
# 성문: 앞쪽 땅(성벽 남쪽, 낮은 땅)에서는 깊이 판정 없이 그려 원래 높이로 보이게
force = (Y_ > WY + 1.9) & (ground < 206) & (X_ > GX - 4.5) & (X_ < GX + 6.5)
wp.place(cv, gate, (GX - 3) - 93, dy, DH, bias=60, force=force)
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
a = P(WX0, WY, 200); b = P(WX1 + 6, WY + 2, 300)
box = (int(a[0]) - 160, int(b[1]) - 330, int(b[0]) + 260, int(a[1]) + 220)
out.crop(box).save(os.path.join(OUT, 'preview_v7.png')); print('견본 상자', box)
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
orig = np.asarray(Image.open('../export/v20/v20_color.png').convert('RGB')).astype(int)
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
gr0 = mkxy.grids(HG)
# 새 성문 문짝이 «앞쪽 땅»(그림만 44 낮춰 그린 자리의 원래 지형 깊이)에 가려지지 않게, 문짝 화소 밑의 지형 깊이를 문짝 뒤로 민다
for q, dm in zip(recs[-3:], spr_d[-3:]):
    x_, y_ = q[4] // 2, q[5] // 2
    d2 = (dm[::2, ::2] & 0xFFFFFF).astype(np.int64); zz = cv.z[y_:y_ + d2.shape[0], x_:x_ + d2.shape[1]]
    d2 = d2[:zz.shape[0], :zz.shape[1]]
    m_ = (d2 > 0) & ((zz >> 24) == 0) & (zz.astype(np.int64) <= d2)
    zz[m_] = (d2[m_] + 64).astype(np.uint32)
    print('성문 레코드', q[0], '지형 깊이 보정 화소', int(m_.sum()))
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
