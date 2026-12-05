"""성벽 부품(3차원 스프라이트) 추출·배치.
원화는 3D 모델을 직교 투영해 그린 것이고 Z 파일에 물체 화소의 실제 깊이가 있으므로,
물체 화소마다 (X, Y, h) 를 복원해 «부품»으로 떼어 내고 다른 칸에 깊이 판정을 하며 다시 그릴 수 있다.

  spr = extract(v, x0, x1, y0, y1, hmax)        128격자 칸 범위(실수) 안의 물체 화소
  place(cv, spr, dx, dy, dh)                    칸 (dx, dy), 높이 dh 만큼 옮겨 그리기(지형·기존 물체와 깊이 비교)
  cv = Canvas(v)                                원본 원화·Z·XY 를 담은 작업판
"""
import numpy as np
from PIL import Image
from proj import g, load
from mkxy import KC, KR, KH, ZD, ZH
import wall3d

_cache = {}
def _src(v):
    if v not in _cache:
        obj, X, Y, h, H, st = wall3d.obj3d(v)
        col = np.asarray(Image.open('../export/v%d/v%02d_color.png' % (v, v)).convert('RGB'))
        xy, z, _, _ = load(v)
        _cache[v] = (obj, X, Y, h, col, z, xy)
    return _cache[v]

def extract(v, x0, x1, y0, y1, hmax=1e9, hmin=-1e9):
    obj, X, Y, h, col, z, xy = _src(v)
    cx = X / 50 - 64; cy = Y / 50 - 64
    m = obj & (cx >= x0) & (cx < x1) & (cy >= y0) & (cy < y1) & (h < hmax) & (h >= hmin)
    r, c = np.nonzero(m)
    rgb = np.stack([col[2 * r + i, 2 * c + j] for i in (0, 1) for j in (0, 1)], 1)      # (n, 4, 3)
    return dict(r=r, c=c, rgb=rgb, zl=(z[r, c] & 0xFFFFFF).astype(np.int64), X=X[r, c], Y=Y[r, c], h=h[r, c])

class Canvas:
    def __init__(s, v):
        obj, X, Y, h, col, z, xy = _src(v)
        s.col = col.copy(); s.z = z.copy(); s.xy = xy.copy()
        s.changed = np.zeros(z.shape, bool)
    def image(s): return Image.fromarray(s.col)

def sub(spr, m):
    return {k: v[m] for k, v in spr.items()}

def place(cv, spr, dx, dy, dh=0.0, bias=0, force=None):
    """force: [1344,1536] bool — 이 화소에서는 깊이 판정 없이 그린다(성벽 발치를 땅 아래까지 드러낼 때)."""
    dr = int(round(KR * (dy - dx) * 50 - KH * dh)); dc = int(round(KC * (dx + dy) * 50))
    dz = int(round(ZD * (dx - dy) * 50 - ZH * dh))
    r = spr['r'] + dr; c = spr['c'] + dc; zl = spr['zl'] + dz
    ok = (r >= 0) & (r < 1344) & (c >= 0) & (c < 1536)
    r, c, zl = r[ok], c[ok], zl[ok]
    vis = zl < (cv.z[r, c] & 0xFFFFFF).astype(np.int64) + bias          # 작은 값이 카메라에 가깝다
    if force is not None: vis |= force[r, c] & ((cv.z[r, c] >> 24) == 0)
    r, c, zl = r[vis], c[vis], zl[vis]; rgb = spr['rgb'][ok][vis]
    k = 0
    for i in (0, 1):
        for j in (0, 1):
            cv.col[2 * r + i, 2 * c + j] = rgb[:, k]; k += 1
    cv.z[r, c] = (zl | 0x30000000).astype(np.uint32)
    cv.xy[r, c, 0] = spr['X'][ok][vis] + dx * 50; cv.xy[r, c, 1] = spr['Y'][ok][vis] + dy * 50
    cv.changed[r, c] = True
    return len(r)

def preview(spr, path, scale=1):
    r, c = spr['r'], spr['c']
    r0, c0 = r.min(), c.min()
    a = np.zeros((2 * (r.max() - r0 + 1), 2 * (c.max() - c0 + 1), 4), np.uint8)
    k = 0
    for i in (0, 1):
        for j in (0, 1):
            a[2 * (r - r0) + i, 2 * (c - c0) + j, :3] = spr['rgb'][:, k]; a[2 * (r - r0) + i, 2 * (c - c0) + j, 3] = 255; k += 1
    Image.fromarray(a).save(path)
