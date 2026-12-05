"""서량(변형 17) 편집: 성 앞 통로(북쪽 능선과 가운데 바위산 사이)에 X축 성벽(칸 y=45,46) + 관문 + 안쪽(−y) 계단.
 - 성벽 x=68..86 (통로는 x=72..82, 양 끝은 산에 묻힘), 성문 (79..80, 45..46), 계단 x=71..75 y=43,44 (성 쪽).
 - 부품 = 이 맵의 성벽(y=24,25, 성문 (63..64), 계단은 성문 왼쪽 x=55..59). 바닥 높이가 같다(200) → 높이 이동 없음.
 - 성문 번호: 0 = 성의 성문, 1 = 새 관문.
출력: ../export/new17/   (--fast: 그림 견본만)"""
import os, json, struct, sys
import numpy as np
from collections import deque
from PIL import Image
from proj import g, load
import mkxy, genmap, lzp2
import wallparts as wp
from mkxy import KC, KR, ZD

V = 17; OUT = '../export/new17'; os.makedirs(OUT, exist_ok=True)
SY, SGX = 24, 63                      # 원본 성벽 줄(y=24,25)과 성문 x
WY, GX = 45, 79                       # 새 성벽 줄과 성문 x
X0, X1 = 68, 86
SA, SB = 70, 76                       # 계단 블록과 그 둘레(대상 x)
GNO = 1; FLOOR = 200.0
dx, dy = GX - SGX, WY - SY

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
# E 를 성문 1개(조합 2)에서 2개(조합 4)로 넓힌다: 새 성문은 기존 구역의 출입에 영향이 없다(북쪽으로 도는 길이 있다).
D = D0.copy()
E = np.zeros_like(E0)
for k in range(4):
    E |= ((E0 >> (k & 1)) & 1).astype(E.dtype) << k
OUTD = 1
land = lambda x, y: D0[x, y] != 127
gate_cells = []; stair_cells = []; top_cells = []
for x in range(X0, X1 + 1):
    sx = x - dx
    for y in range(WY - 3, WY + 4):
        sy = y - dy
        wallrow = y in (WY, WY + 1)
        near_gate = GX - 4 <= x <= GX + 5
        back = y < WY and SA <= x <= SB
        front = y > WY + 1
        if not (wallrow or near_gate or back or front): continue
        t = int(ty0[sx, sy])
        if wallrow:
            if not land(x, y) and t in (9, 31):
                D[x, y] = 127; E[x, y] = 0; continue
            ty[x, y] = t; fl[x, y] = fl0[sx, sy]
            if t == 11:
                D[x, y] = OUTD | (1 << GNO); E[x, y] = sum(1 << k for k in range(4) if k >> GNO & 1); gate_cells.append((x, y))
            elif t == 12: D[x, y] = 127; E[x, y] = 0
            else:
                assert t in (9, 31), (x, y, t)
                D[x, y] = OUTD; E[x, y] = 0xF; top_cells.append((x, y))
        else:
            if not land(x, y): continue
            if t == 12: ty[x, y] = 12; D[x, y] = 127; E[x, y] = 0; fl[x, y] = 0
            elif t in (13, 14, 15) and back:
                ty[x, y] = t; fl[x, y] = fl0[sx, sy]; stair_cells.append((x, y))
            elif t == 10: ty[x, y] = 10
for vx in range(X0, X1 + 2):
    for vy in range(WY - 3, WY + 4):
        hs = H0[64 + vx - dx, 64 + vy - dy]
        if hs < FLOOR + 5: continue
        if vy <= WY - 1 and not (SA <= vx <= SB + 1): continue
        H[64 + vx, 64 + vy] = max(H0[64 + vx, 64 + vy], hs)
assert len(gate_cells) == 4, gate_cells
print('성문 칸', gate_cells, '\n계단 칸', sorted(stair_cells), '\n윗면 칸', sorted(top_cells))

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
band = np.zeros((128, 128), bool); band[64:90, 36:56] = True
s = flood((78, 50), ground & band)
print('성문 닫고 (78,50) -> (78,42) 근처 통과:', bool(s[78, 42])); assert not s[78, 42], '성벽에 틈'
print('맵 전체로 보면 성벽 뒤 도달(돌아가는 길):', bool(flood((78, 50), ground)[78, 42]))
walk = D != 127
for x, y in gate_cells: walk[x, y] = False
print('윗면 칸이 성 쪽 통행 칸과 이어짐:', all(flood((78, 42), walk & band)[x, y] for x, y in top_cells))
stage = st[:16] + H.astype('<f4').tobytes() + st[16 + 257 * 257 * 4:o] + cell.tobytes(); assert len(stage) == len(st)

# ---- 물체(성문) ------------------------------------------------------------
fb = g.fbase[V]
obj = g.read(0x6b2 + fb); n = struct.unpack_from('<I', obj, 8)[0]
recs = [list(struct.unpack_from('<16i', obj, 12 + i * 64)) for i in range(n)]
spr_c, spr_d = lzp2.split(lzp2.unpack(g.read(0x697 + fb)), n)
spr_d = list(spr_d)
srcg = [r for r in recs if (r[2] - 64, r[3] - 64) == (SGX, SY)]; assert len(srcg) == 3 and [r[1] for r in srcg] == [25, 26, 27]
dc = int(round(KC * (dx + dy) * 50)); dr = int(round(KR * (dy - dx) * 50)); dz = int(round(ZD * (dx - dy) * 50))
for r in srcg:
    q = list(r); q[0] = len(recs); q[2], q[3] = GX + 64, WY + 64
    q[4] = r[4] + 2 * dc; q[5] = r[5] + 2 * dr; recs.append(q)
    dm = spr_d[r[0]].astype(np.int64)
    spr_d.append(np.where(dm > 0, dm + dz, 0).astype('<u4'))
gates = [(r[2] - 64, r[3] - 64) for r in recs if 22 <= r[1] <= 33][::3]
print('성문 순서(번호 0~):', gates); assert gates == [(SGX, SY), (GX, WY)]
objnew = obj[:8] + struct.pack('<I', len(recs)) + b''.join(struct.pack('<16i', *r) for r in recs)
objlzp = lzp2.pack(lzp2.join(spr_c, spr_d))

# ---- 2. 그림 -------------------------------------------------------------
cv = wp.Canvas(V)
sx0, sx1 = X0 - dx, X1 + 1 - dx
body = wp.extract(V, sx0, sx1, SY - 0.45, SY + 3.6)                              # 성벽 몸통 + 앞쪽 버팀벽
gback = wp.extract(V, SGX - 3.4, SGX + 5.4, SY - 1.7, SY - 0.45)                 # 성문 뒤쪽 버팀벽·문루
stairs = wp.extract(V, SA - dx - 0.6, SGX - 3.4, SY - 2.6, SY - 0.45, hmax=FLOOR + 135)
for nm, sp in (('계단', stairs), ('문루 뒤', gback), ('몸통', body)):               # 먼 쪽(−y)부터
    print(nm, '부품 화소', len(sp['r']), '->', wp.place(cv, sp, dx, dy, 0.0, bias=40))
out = cv.image(); out.save(os.path.join(OUT, 'color.png'))
def P(cx, cy, h):
    r, c = mkxy.project((cx + 64) * 50.0, (cy + 64) * 50.0, h); return np.array([2 * c, 2 * r])
a = P(X1, WY, 200); b = P(X0, WY, 200)
out.crop((int(b[0]) - 420, int(a[1]) - 330, int(a[0]) + 420, int(b[1]) + 330)).save(os.path.join(OUT, 'preview.png'))
if '--fast' in sys.argv: sys.exit()

# ---- 3. 미니맵·중간맵, 구조 파일 -----------------------------------------
orig = np.asarray(Image.open('../export/v17/v17_color.png').convert('RGB')).astype(int)
changed = np.abs(np.asarray(out).astype(int) - orig).sum(2) > 12
def patch_g1t(fid, name):
    b = bytearray(g.read(fid)); side_ = int(round(((len(b) - 44) // 4) ** .5))
    old = np.frombuffer(bytes(b[44:44 + side_ * side_ * 4]), np.uint8).reshape(side_, side_, 4).copy()
    ox, oy = 312, 546
    scx, scy = (0.205, 0.205) if side_ == 512 else (0.205 * 192 / 512, 0.205 * 192 / 354)
    w, h = int(round(3072 * scx)), int(round(2688 * scy))
    small = np.asarray(out.resize((w, h), Image.LANCZOS))
    chg = np.asarray(Image.fromarray((changed * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)) > 40
    X0_, Y0_ = int(round(ox * scx)), int(round(oy * scy))
    hh = min(side_, h - Y0_); ww = min(side_, w - X0_)
    reg = small[Y0_:Y0_ + hh, X0_:X0_ + ww]; cm = chg[Y0_:Y0_ + hh, X0_:X0_ + ww] & (old[:hh, :ww, 3] > 0)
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
    return a[:8] + (np.frombuffer(a[8:], '<i4') + (new - base)).astype('<i4').tobytes()
files = {'Stage': stage, 'XY': np.clip(np.round(cv.xy), 0, 65535).astype('<u2').tobytes(), 'Z': cv.z.astype('<u4').tobytes(),
         'Bmp2World': genmap.make_b2w(H, g.read(genmap.b2w_id(V))[:16]),
         'CellDepth': genmap.make_celldepth(H), 'MapInfo': genmap.make_mapinfo(D, E, ty),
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
