"""대전맵(cfN)에 «문 없는 성벽»을 놓는다 — 대전 장성(cf4)의 Y축 성벽(칸 x=63,64, y=73..108, 바닥 190·윗면 290)을 떼어 옮긴다.
 - 평원 (cf4): 칸 x=92,93, y=28..61 — 북쪽 석불 절벽 ~ 숲 언덕. 수비 본진으로 가는 큰길을 막는다(남쪽 늪 길은 그대로).
 - 소패·강릉 (cf5): 칸 x=88,89, y=54..78 — 북쪽 능선 ~ 숲 속 작은 언덕. 그 남쪽 길(y=84~)은 그대로.
 성벽 칸은 원본 장성과 같은 지형 0(통행 불가). 성문·계단 없음. 바닥 높이가 같아 높이 이동 없이 옮긴다.
   python edit_cfwall.py 4|5 [--fast]        출력: ../export/newcf4/ , ../export/newcf5/"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
import proj
from proj import g
import mkxy, genmap, newmap, s12map

B = int(sys.argv[1]); V = 44 + B
SRC = 4; SX = 63                                   # 부품 원본: cf4 의 장성
#        대상 x, 대상 y0, y1, 원본 y0
CONF = {4: (92, 28, 61, 74), 5: (88, 54, 78, 78)}
TX, T0, T1, S0 = CONF[B]
DX, DY = TX - SX, T0 - S0
FLOOR = 190.0
OUT = '../export/newcf%d' % B; os.makedirs(OUT, exist_ok=True)

def cfload(b):
    ids = newmap.source_ids(g, 'cf%d' % b)
    xy = np.frombuffer(g.read(ids['XY']), '<u2').reshape(1344, 1536, 2).astype(float)
    z = np.frombuffer(g.read(ids['Z']), '<u4').reshape(1344, 1536)
    st = g.read(ids['Stage']); H = np.frombuffer(st[16:16 + 257 * 257 * 4], '<f4').reshape(257, 257).astype(float)
    return ids, xy, z, H, st
_orig_load = proj.load
def load(v):
    if v >= 45: return cfload(v - 44)[1:]
    return _orig_load(v)
proj.load = load
import wall3d; wall3d.load = load
import wallparts as wp; wp.load = load
for b in {B, SRC}:
    p = '../export/v%d/v%02d_color.png' % (44 + b, 44 + b)
    if not os.path.exists(p):
        os.makedirs(os.path.dirname(p), exist_ok=True)
        s12map.rgb565_to_img(g.read(newmap.source_ids(g, 'cf%d' % b)['Color'])).save(p)

ids, xy, z0, H, st = cfload(B)
_, _, _, Hs, sts = cfload(SRC)
H0 = H.copy(); H = H.copy()
o = 16 + 257 * 257 * 4 + 8
cell = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4).copy()
cells = np.frombuffer(sts[o:], np.uint8).reshape(256, 256, 4)
ty = cell[64:192, 64:192, 2]; fl = cell[64:192, 64:192, 3]
info = g.read(ids['MapInfo'])
D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128).copy()
E = np.frombuffer(info[0x10c800:0x10c800 + 128 * 128 * 2], '<u2').reshape(128, 128).copy()
D0 = D.copy()

# ---- 1. 논리 ------------------------------------------------------------
n = 0
for y in range(T0, T1 + 1):
    for x in (TX, TX + 1):
        sx, sy = x - DX, y - DY
        assert cells[64 + sx, 64 + sy, 2] == 0, (sx, sy)
        if D[x, y] != 127: n += 1
        ty[x, y] = 0; fl[x, y] = cells[64 + sx, 64 + sy, 3]; D[x, y] = 127; E[x, y] = 0
for vy in range(T0, T1 + 2):
    for vx in range(TX, TX + 3):
        hs = Hs[64 + vx - DX, 64 + vy - DY]
        if hs > FLOOR + 5: H[64 + vx, 64 + vy] = max(H0[64 + vx, 64 + vy], hs)
print('막힌 통행 칸', n)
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
ym = (T0 + T1) // 2
ym = next(y for y in range(ym, T1) if D0[TX - 2, y] != 127 and D0[TX + 3, y] != 127)
band = np.zeros((128, 128), bool); band[TX - 6:TX + 8, T0:T1 + 1] = True
s = flood((TX - 2, ym), (D != 127) & band); assert not s[TX + 3, ym], '성벽에 틈'
s = flood((TX - 2, ym), D != 127)
print('성벽 바로 앞뒤 직통: 막힘 / 맵 전체로 돌아가는 길:', bool(s[TX + 3, ym]))
before = flood((TX - 2, ym), D0 != 127); after = s
print('전에는 닿았는데 이제 못 닿는 칸:', int((before & ~after & (D != 127)).sum()))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
body = wp.extract(44 + SRC, SX - 1.6, SX + 2.6, S0, S0 + (T1 - T0 + 1))
npx = wp.place(cv, body, DX, DY, 0.0, bias=40)
print('부품 화소', len(body['r']), '->', npx)
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
a = P(TX, T0, 190); b = P(TX, T1, 190)
out.crop((max(0, int(a[0]) - 420), max(0, int(a[1]) - 420), int(b[0]) + 420, int(b[1]) + 300)).save(os.path.join(OUT, 'preview.png'))
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
orig = np.asarray(Image.open('../export/v%d/v%02d_color.png' % (V, V)).convert('RGB')).astype(int)
changed = np.abs(np.asarray(out).astype(int) - orig).sum(2) > 12
def patch_g1t(b, name):
    b = bytearray(b); side_ = int(round(((len(b) - 44) // 4) ** .5))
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
def gshift(fid, Hn):
    a = g.read(fid)
    base = np.frombuffer(mkxy.grids(H0)[8:], '<i4'); new = np.frombuffer(mkxy.grids(Hn)[8:], '<i4')
    arr = np.frombuffer(a[8:], '<i4') + (new - base)
    return a[:8] + arr.astype('<i4').tobytes()
mid0 = open('../export/cfcity/cf%d/MidMap.bin' % B, 'rb').read()
files = {'Stage': stage, 'XY': np.clip(np.round(cv.xy), 0, 65535).astype('<u2').tobytes(), 'Z': cv.z.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(ids['Bmp2World'])[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': genmap.make_mapinfo(D, E, ty),
         'MiniMap': patch_g1t(g.read(ids['MiniMap']), 'minimap'), 'MidMap': patch_g1t(mid0, 'midmap'),
         'Grids': gshift(ids['Grids'], H)}
for fn in os.listdir(OUT):
    if fn.endswith('.bin'): os.remove(os.path.join(OUT, fn))
cfg = {'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, bb in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(bb); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
print('파일 생성 완료', {k: len(v) for k, v in files.items()}, '원본 MapInfo', len(info))
