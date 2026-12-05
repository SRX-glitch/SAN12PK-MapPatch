"""건업(변형 20) 편집: 계곡을 가로지르는 성벽 + 언덕 오르막 2곳.
출력: ../export/new20/ (구조 파일, 원화 PNG, 미니맵·중간맵, files.json)"""
import os, json, struct, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from proj import g, s12map, load
import mkxy, genmap
from mkxy import KC, C0, KR, KH, R0, ZD, ZH, Z0

V = 20; OUT = '../export/new20'; os.makedirs(OUT, exist_ok=True)
xy, z0, H, st = load(V)
H = H.copy()
o = 16 + 257 * 257 * 4 + 8
cell = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4).copy()
info = g.read(g.tbl['MapInfo'][V])
D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128).copy()
E = np.frombuffer(info[0x10c800:], '<u2').reshape(128, 128).copy()

# ---- 1. 논리 편집 -------------------------------------------------------
# 언덕+외성(구역 4)을 바깥(7)과 같은 구역으로: 늪에서 걸어 올라갈 수 있게 되므로
D[D == 4] = 7; E[D == 7] = 255
E[D == 0] = 0b11110000                      # 내성: 안쪽 성문(비트2)만 부서지면 진입
# 오르막 (128격자 칸): 남쪽 x47~49,y59~61 / 북쪽 x55~57,y43~46
RAMPS = [dict(name='S', cells=[(x, y) for x in (47, 48, 49) for y in (59, 60, 61)],
              axis='x', v0=47, v1=50, lo=59, hi=62, shift=(5.0, 0.5)),
         dict(name='N', cells=[(x, y) for x in (55, 56, 57) for y in (43, 44, 45, 46)],
              axis='y', v0=43, v1=46, lo=55, hi=58, shift=(0.5, 5.0))]
for r in RAMPS:
    for k in range(r['v0'], r['v1'] + 1):
        h = 181 + (256 - 181) * (k - r['v0']) / (r['v1'] - r['v0'])
        for m in range(r['lo'], r['hi'] + 1):
            if r['axis'] == 'x': H[64 + k, 64 + m] = h
            else:                H[64 + m, 64 + k] = h
    if r['axis'] == 'y':                    # 오르막 꼭대기 뒤쪽 칸(y=46)은 언덕 높이로
        H[64 + r['lo']:64 + r['hi'] + 1, 64 + 47] = 256
    for x, y in r['cells']:
        D[x, y] = 7; E[x, y] = 255; cell[64 + x, 64 + y, 2] = 4; cell[64 + x, 64 + y, 3] = 0
# 성벽: 칸 좌표 (22,42) -> (50,57)
S = np.array([22.0, 42.0]); T = np.array([50.0, 57.0])
a = (T - S) / np.linalg.norm(T - S); L = np.linalg.norm(T - S)
n = np.array([-a[1], a[0]]);
if n[1] - n[0] < 0: n = -n                  # n = 남쪽(화면 아래) 방향
ramp_cells = {c for r in RAMPS for c in r['cells']}
wall_cells = []
for x in range(128):
    for y in range(128):
        p = np.array([x + .5, y + .5]) - S
        s, w = p @ a, p @ n
        if -0.5 <= s <= L + 0.5 and abs(w) <= 1.0 and D[x, y] != 127 and (x, y) not in ramp_cells:
            wall_cells.append((x, y))
for x, y in wall_cells:
    D[x, y] = 127; E[x, y] = 0; cell[64 + x, 64 + y, 2] = 12; cell[64 + x, 64 + y, 3] = 0
print('성벽 칸', len(wall_cells), '오르막 칸', len(ramp_cells))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes()
assert len(stage) == len(st)

# ---- 2. 구조 파일 -------------------------------------------------------
xyf, xyb = genmap.make_xy(H)
zarr = np.frombuffer(genmap.make_z(H, xyf, z0), '<u4').reshape(1344, 1536).copy()

# ---- 3. 원화 -------------------------------------------------------------
src = np.asarray(Image.open('../export/v20/v20_color.png').convert('RGB')).astype(np.float32)
img = src.copy()
def P(cx, cy, h):                           # 128격자 좌표 -> 원화 화소 (x, y)
    X, Y = (cx + 64) * 50.0, (cy + 64) * 50.0
    r, c = mkxy.project(X, Y, h)
    return 2 * c, 2 * r
changed = np.zeros(img.shape[:2], bool)
# 3a. 오르막: 언덕 안쪽 풀밭을 끌어다 덮고 가장자리를 흐리게
for r in RAMPS:
    m = Image.new('L', (3072, 2688), 0); dr = ImageDraw.Draw(m)
    for x, y in r['cells']:
        q = [P(x + i, y + j, H[64 + x + i, 64 + y + j]) for i, j in ((0, 0), (1, 0), (1, 1), (0, 1))]
        dr.polygon(q, fill=255)
    m = m.filter(ImageFilter.MaxFilter(13)).filter(ImageFilter.GaussianBlur(5))
    al = np.asarray(m).astype(np.float32) / 255
    ys, xs = np.nonzero(al > 0.01)
    sx, sy = r['shift']                     # 끌어올 방향(칸)
    dx = 2 * KC * 50 * (sx + sy); dy = 2 * KR * 50 * (sy - sx)
    yy0, yy1, xx0, xx1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    patch = src[int(yy0 + dy):int(yy0 + dy) + (yy1 - yy0), int(xx0 + dx):int(xx0 + dx) + (xx1 - xx0)]
    aa = al[yy0:yy1, xx0:xx1, None]
    grad = np.linspace(0.80, 1.0, yy1 - yy0)[::-1][:, None, None] if True else 1   # 아래쪽을 조금 어둡게
    img[yy0:yy1, xx0:xx1] = img[yy0:yy1, xx0:xx1] * (1 - aa) + patch * grad * aa
    changed[yy0:yy1, xx0:xx1] |= al[yy0:yy1, xx0:xx1] > 0.01
# 3b. 성벽: 기존 성벽 그림을 편 질감(rect.npy)으로 윗면·앞면을 그린다
R = np.load('../export/v20/rect.npy').astype(np.float32)
h0, hw, tk = 181.0, 112.0, 40.0             # 바닥 높이, 벽 높이, 반두께(월드 단위)
S_w, a_w, n_w, L_w = (S + 64) * 50, a, n, L * 50
cs = [P(*(S + a * t + n * k), hh) for t in (0, L) for k in (-1, 1) for hh in (h0, h0 + hw + 20)]
x0 = int(min(c[0] for c in cs)) - 30; x1 = int(max(c[0] for c in cs)) + 30
y0 = int(min(c[1] for c in cs)) - 30; y1 = int(max(c[1] for c in cs)) + 30
px, py = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
sumXY = (px / 2 - C0) / KC
def world_at(h):
    dif = (py / 2 + KH * h - R0) / KR       # Y - X
    return (sumXY - dif) / 2, (sumXY + dif) / 2
def sw(X, Y):
    return (X - S_w[0]) * a_w[0] + (Y - S_w[1]) * a_w[1], (X - S_w[0]) * n_w[0] + (Y - S_w[1]) * n_w[1]
Xt, Yt = world_at(h0 + hw); s_t, w_t = sw(Xt, Yt)
top = (s_t >= 0) & (s_t <= L_w) & (np.abs(w_t) <= tk)
# 앞면: w(h) = tk 가 되는 높이
Xa, Ya = world_at(0.0); sA, wA = sw(Xa, Ya)
Xb, Yb = world_at(100.0); sB, wB = sw(Xb, Yb)
hf = (tk - wA) / (wB - wA) * 100.0
sf = sA + (sB - sA) * hf / 100.0
MER = 18.0
face = (sf >= 0) & (sf <= L_w) & (hf >= h0) & (hf <= h0 + hw + MER)
Xg, Yg = world_at(h0); s_g, w_g = sw(Xg, Yg)
shadow = (s_g >= 0) & (s_g <= L_w) & (w_g > tk) & (w_g < tk + 45) & ~face & ~top
sub = img[y0:y1, x0:x1]
sub[shadow] *= (0.62 + 0.38 * ((w_g[shadow] - tk) / 45))[:, None]
ut = (90 + (s_t * 0.3867) % 180).astype(int); vt = np.clip(30 + (w_t + tk) / (2 * tk) * 27, 30, 57).astype(int)
sub[top] = R[vt[top], ut[top]]
uf = (32 + (sf * 0.3867) % 256).astype(int); vf = np.clip(60 + (h0 + hw + MER - hf) * 0.4293, 60, 116).astype(int)
tex = R[vf, uf]
mer = hf > h0 + hw                           # 성가퀴 줄: 어두운(돌) 화소만, 틈은 뒤 그림 유지
dark = tex.sum(2) < 330
fm = face & (~mer | dark)
sub[fm] = tex[fm]
wallpix = top | fm
changed[y0:y1, x0:x1] |= wallpix | shadow
# Z: 성벽 화소 = 벽 중심선 바닥의 깊이 + 물체 표시 0x30
s_all = np.where(top, s_t, sf)
Xc = S_w[0] + a_w[0] * s_all; Yc = S_w[1] + a_w[1] * s_all
zw = np.round(ZD * (Xc - Yc) - ZH * h0 + Z0).astype(np.uint32) | 0x30000000
zfull = np.repeat(np.repeat(zarr, 2, 0), 2, 1)[y0:y1, x0:x1]   # 반해상도 -> 대응 화소
zsub = zarr[y0 // 2:(y1 + 1) // 2, x0 // 2:(x1 + 1) // 2]
wp_half = wallpix[(y0 % 2)::2, (x0 % 2)::2]; zw_half = zw[(y0 % 2)::2, (x0 % 2)::2]
ys0 = (y0 + y0 % 2) // 2; xs0 = (x0 + x0 % 2) // 2
tgt = zarr[ys0:ys0 + wp_half.shape[0], xs0:xs0 + wp_half.shape[1]]
tgt[wp_half] = zw_half[wp_half]
out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
out.save(os.path.join(OUT, 'color.png'))
out.crop((200, 1250, 1500, 1950)).save(os.path.join(OUT, 'preview_site.png'))

# ---- 4. 미니맵·중간맵 (바뀐 부분만 원화를 줄여 덮기) ----------------------
def patch_g1t(fid, name):
    b = bytearray(g.read(fid)); side = int(round(((len(b) - 44) // 4) ** .5))
    old = np.frombuffer(bytes(b[44:44 + side * side * 4]), np.uint8).reshape(side, side, 4).copy()
    ox, oy = 312, 546
    scx, scy = (0.205, 0.205) if side == 512 else (0.205 * 192 / 512, 0.205 * 192 / 354)   # 미니맵은 192x192 로 눌러 담김
    w, h = int(round(3072 * scx)), int(round(2688 * scy))
    small = np.asarray(out.resize((w, h), Image.LANCZOS))
    chg = np.asarray(Image.fromarray((changed * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)) > 40
    X0, Y0 = int(round(ox * scx)), int(round(oy * scy))
    hh = min(side, h - Y0); ww = min(side, w - X0)
    reg = small[Y0:Y0 + hh, X0:X0 + ww]; cm = chg[Y0:Y0 + hh, X0:X0 + ww] & (old[:hh, :ww, 3] > 0)
    # 정합 확인용 상관
    gold = old[:hh, :ww, [2, 1, 0]].astype(float).mean(2); gnew = np.asarray(Image.open('../export/v20/v20_color.png').resize((w, h), Image.LANCZOS))[Y0:Y0 + hh, X0:X0 + ww].astype(float).mean(2)
    vm = old[:hh, :ww, 3] > 0
    print(name, 'side', side, '정합 상관 %.3f' % np.corrcoef(gold[vm], gnew[vm])[0, 1], '바뀐 화소', cm.sum())
    old[:hh, :ww][cm] = np.dstack([reg[..., 2], reg[..., 1], reg[..., 0], np.full(reg.shape[:2], 255, np.uint8)])[cm]
    b[44:44 + side * side * 4] = old.tobytes()
    Image.fromarray(old[:, :, [2, 1, 0, 3]]).save(os.path.join(OUT, name + '.png'))
    return bytes(b)
files = {'Stage': stage, 'XY': xyb, 'Z': zarr.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H),
         'MapInfo': genmap.make_mapinfo(D, E, cell[64:192, 64:192, 2]),
         'MiniMap': patch_g1t(g.tbl['MiniMap'][V], 'minimap'), 'MidMap': patch_g1t(g.tbl['MidMap'][V], 'midmap')}
gr = mkxy.grids(H); files.update(Grids=gr, GFlat=gr, GStairs=gr)
cfg = {'clone': V, 'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, b in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(b); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
np.save(os.path.join(OUT, 'D.npy'), D)
