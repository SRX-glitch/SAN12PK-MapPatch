"""대전맵(cfN)에 «관문 달린 성벽»을 놓는다 — 장안②(변형 41) 바깥 성벽(칸 x=83,84, y=49..82, 성문 (83..84, 63..64) 서향,
안쪽(+x) 계단 x=85,86 y=68..72, 바닥 156·윗면 255)을 성문·계단째 떼어 옮긴다(edit_cfwall.py 의 문 없는 성벽을 대신한다).
 - 평원 (cf4): 칸 x=92,93, y=28..61, 성문 (92..93, 42..43), 계단 x=94,95 y=47..51
 - 소패·강릉 (cf5): 칸 x=88,89, y=54..78, 성문 (88..89, 66..67), 계단 x=90,91 y=71..75
 대전맵 바닥은 199 라 부품을 +43 올려 놓는다. 성문 물체(종류 22~24) 3개와 그 그림 3장을 대전맵 물체 파일에 덧붙인다(성문 번호 0).
 성벽 윗면은 통행 칸(계단으로 오른다), 성문 칸은 구역값 1 · 조합 0xAAAA(성문 0 이 부서진 조합에서만 통과).
   python edit_cfgate.py 4|5 [--fast]        출력: ../export/newcf4/ , ../export/newcf5/"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
import proj
from proj import g
import mkxy, genmap, newmap, s12map, lzp2
from mkxy import KC, KR, KH, ZD, ZH

B = int(sys.argv[1]); V = 44 + B
SV = 41; SX = 83; SGY = 63; SFLOOR = 156.0          # 부품 원본: 장안② 바깥 성벽
#        대상 x, 성문 y, y0, y1
CONF = {4: (92, 42, 28, 61), 5: (88, 66, 54, 78)}
WX, GY, Y0, Y1 = CONF[B]
dx, dy = WX - SX, GY - SGY
SA, SB = 67 + dy, 73 + dy                            # 계단 블록(대상 y)
GNO = 0; OUTD = 0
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
p = '../export/v%d/v%02d_color.png' % (V, V)
if not os.path.exists(p):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    s12map.rgb565_to_img(g.read(newmap.source_ids(g, 'cf%d' % B)['Color'])).save(p)

ids, xy, z0, H, st = cfload(B)
_, _, Hs, sts = _orig_load(SV)
H0 = H.copy(); H = H.copy()
o = 16 + 257 * 257 * 4 + 8
cell = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4).copy()
cells = np.frombuffer(sts[o:], np.uint8).reshape(256, 256, 4)
ty = cell[64:192, 64:192, 2]; fl = cell[64:192, 64:192, 3]
tys = cells[64:192, 64:192, 2]; fls = cells[64:192, 64:192, 3]
info = g.read(ids['MapInfo'])
D = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128).copy()
E = np.frombuffer(info[0x10c800:0x10c800 + 128 * 128 * 2], '<u2').reshape(128, 128).copy()
D0 = D.copy()
E[(D != 127) & (E == 1)] = 3          # 성문이 0개 → 1개: 조합이 1가지에서 2가지로(성벽을 돌아가는 길이 있어 양쪽이 같은 구역)
FLOOR = float(H0[64 + WX, 64 + GY]); DH = FLOOR - SFLOOR
print('바닥', FLOOR, '올림', DH, ' 통행 칸의 D', sorted(set(D0[D0 != 127].tolist())), 'E', sorted(set(E[D0 != 127].tolist()))[:6])

# ---- 1. 논리 ------------------------------------------------------------
gate_cells = []; stair_cells = []; top_cells = []; nblock = 0
land = lambda x, y: D0[x, y] != 127
for y in range(Y0, Y1 + 1):
    sy = y - dy
    for x in range(WX - 1, WX + 5):
        sx = x - dx
        wallrow = x in (WX, WX + 1)
        near_gate = GY - 4 <= y <= GY + 5
        back = x >= WX + 2 and SA <= y <= SB
        if not (wallrow or near_gate or back or x == WX - 1): continue
        t = int(tys[sx, sy])
        if wallrow:
            assert t in (9, 31, 11, 12), (x, y, t)
            if not land(x, y):                                  # 절벽·언덕 속에 묻히는 구간: 통행 불가 그대로
                assert t in (9, 31), (x, y, t); continue
            ty[x, y] = t; fl[x, y] = fls[sx, sy]
            if t == 11:
                D[x, y] = OUTD | (1 << GNO); E[x, y] = sum(1 << k for k in range(16) if k >> GNO & 1); gate_cells.append((x, y))
            elif t == 12: D[x, y] = 127; E[x, y] = 0; nblock += 1
            else: D[x, y] = OUTD; E[x, y] = 0xFFFF; top_cells.append((x, y))
        else:
            if not land(x, y): continue
            if t == 12: ty[x, y] = 12; D[x, y] = 127; E[x, y] = 0; fl[x, y] = 0; nblock += 1
            elif t in (13, 14, 15) and back:
                ty[x, y] = t; fl[x, y] = fls[sx, sy]; stair_cells.append((x, y))
for vy in range(Y0, Y1 + 2):
    for vx in range(WX - 1, WX + 6):
        hs = Hs[64 + vx - dx, 64 + vy - dy]
        if hs < SFLOOR + 5: continue
        if vx >= WX + 3 and not (SA <= vy <= SB + 1): continue
        H[64 + vx, 64 + vy] = max(H0[64 + vx, 64 + vy], hs + DH)
assert len(gate_cells) == 4, gate_cells
print('성문 칸', gate_cells, ' 계단 칸', len(stair_cells), ' 윗면 칸', len(top_cells), ' 막힌 칸', nblock)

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
ground = (D != 127)
for x, y in top_cells + stair_cells + gate_cells: ground[x, y] = False
band = np.zeros((128, 128), bool); band[WX - 6:WX + 9, Y0:Y1 + 1] = True
a, b = (WX - 2, GY), (WX + 3, GY)
s = flood(a, ground & band); assert not s[b], '성벽에 틈'
print('성문을 닫으면 성벽 앞뒤 직통 막힘 / 맵 전체로 돌아가는 길:', bool(flood(a, ground)[b]))
walk = D != 127
for x, y in gate_cells: walk[x, y] = False
print('윗면 칸이 성벽 안쪽(수비 쪽) 통행 칸과 이어짐:', all(flood(b, walk & band)[x, y] for x, y in top_cells if y > GY + 3))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

# ---- 물체(성문) ------------------------------------------------------------
sid = newmap.source_ids(g, SV)
sobj = g.read(sid['ObjS12']); sn = struct.unpack_from('<I', sobj, 8)[0]
srecs = [list(struct.unpack_from('<16i', sobj, 12 + i * 64)) for i in range(sn)]
s_c, s_d = lzp2.split(lzp2.unpack(g.read(sid['ObjLZP'])), sn)
obj = g.read(ids['ObjS12']); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
spr_c, spr_d = lzp2.split(lzp2.unpack(g.read(ids['ObjLZP'])), n)
spr_c, spr_d = list(spr_c), list(spr_d)
assert not any(22 <= r[1] <= 33 for r in recs)
srcg = [r for r in srecs if (r[2] - 64, r[3] - 64) == (SX, SGY)]; assert [r[1] for r in srcg] == [22, 23, 24]
dc = int(round(KC * (dx + dy) * 50)); dr = int(round(KR * (dy - dx) * 50 - KH * DH)); dz = int(round(ZD * (dx - dy) * 50 - ZH * DH))
for r in srcg:
    q = list(r); q[0] = len(recs); q[2], q[3] = WX + 64, GY + 64
    q[4] = r[4] + 2 * dc; q[5] = r[5] + 2 * dr; q[12] = len(spr_c)
    spr_c.append(s_c[r[12]]); recs.append(q)
    dm = s_d[r[0]].astype(np.int64)
    spr_d.append(np.where(dm > 0, dm + dz, 0).astype('<u4'))
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
objlzp = lzp2.pack(lzp2.join(spr_c, spr_d))
print('물체', n, '->', len(recs), ' 그림', len(spr_c), ' 성문 레코드', recs[-3:])

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
body = wp.extract(SV, SX - 1.6, SX + 2.45, Y0 - dy, Y1 + 1 - dy)
back = wp.extract(SV, SX + 2.45, SX + 4.6, SA - dy - 0.6, SB - dy + 1.6, hmax=SFLOOR + 135)
n1 = wp.place(cv, body, dx, dy, DH, bias=40)
n2 = wp.place(cv, back, dx, dy, DH, bias=40)
print('부품 화소: 몸통', len(body['r']), '->', n1, ' 계단', len(back['r']), '->', n2)
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
pa = P(WX, Y0, FLOOR); pb = P(WX, Y1, FLOOR)
pv = out.crop((max(0, int(pa[0]) - 420), max(0, int(pa[1]) - 420), int(pb[0]) + 420, int(pb[1]) + 300)).copy()
# 견본에는 성문 물체(멀쩡한 상태)도 얹어 본다
q = recs[-3]; im = Image.fromarray(np.ascontiguousarray(spr_c[q[12]][:, :, [2, 1, 0, 3]]))
ox, oy = max(0, int(pa[0]) - 420), max(0, int(pa[1]) - 420)
pv.paste(im, (q[4] - ox, q[5] - oy), im); pv.save(os.path.join(OUT, 'preview.png'))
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
    X0, Y0_ = int(round(ox * scx)), int(round(oy * scy))
    hh = min(side_, h - Y0_); ww = min(side_, w - X0)
    reg = small[Y0_:Y0_ + hh, X0:X0 + ww]; cm = chg[Y0_:Y0_ + hh, X0:X0 + ww] & (old[:hh, :ww, 3] > 0)
    old[:hh, :ww][cm] = np.dstack([reg[..., 2], reg[..., 1], reg[..., 0], np.full(reg.shape[:2], 255, np.uint8)])[cm]
    b[44:44 + side_ * side_ * 4] = old.tobytes()
    Image.fromarray(old[:, :, [2, 1, 0, 3]]).save(os.path.join(OUT, name + '.png'))
    return bytes(b)
HS = H0.copy()
for x, y in stair_cells:
    HS[64 + x:66 + x, 64 + y:66 + y] = H[64 + x:66 + x, 64 + y:66 + y]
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
         'Grids': gshift(ids['Grids'], H), 'GStairs': gshift(ids['GStairs'], HS),
         'ObjS12': objnew, 'ObjLZP': objlzp}
for fn in os.listdir(OUT):
    if fn.endswith('.bin'): os.remove(os.path.join(OUT, fn))
cfg = {'Color': os.path.abspath(os.path.join(OUT, 'color.png')).replace(os.sep, '/')}
for k, bb in files.items():
    p = os.path.join(OUT, k + '.bin'); open(p, 'wb').write(bb); cfg[k] = os.path.abspath(p).replace(os.sep, '/')
json.dump(cfg, open(os.path.join(OUT, 'files.json'), 'w'), indent=1)
print('파일 생성 완료', {k: len(v) for k, v in files.items()}, '원본 MapInfo', len(info))
