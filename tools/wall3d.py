"""물체 화소(Z 상위 바이트 0x30)의 3차원 위치 복원.
  obj3d(v) -> obj[1344,1536] bool, X, Y, h  (물체 화소가 아닌 곳은 nan)
row = -KR*d - KH*h + R0,  Z = ZD*d - ZH*h + Z0  (d = X-Y),  col = KC*(X+Y) + C0"""
import numpy as np
from proj import g, load
from mkxy import KC, C0, KR, KH, R0, ZD, ZH, Z0

def solve(rows, cols, zl):
    det = (-KR) * (-ZH) - (-KH) * ZD
    a = rows - R0; b = zl - Z0
    d = (a * (-ZH) - (-KH) * b) / det
    h = ((-KR) * b - ZD * a) / det
    s = (cols - C0) / KC
    return (s + d) / 2, (s - d) / 2, h

def obj3d(v):
    xy, z, H, st = load(v)
    obj = (z >> 24) == 0x30
    rr, cc = np.mgrid[0:1344, 0:1536]
    X, Y, h = solve(rr.astype(float), cc.astype(float), (z & 0xFFFFFF).astype(float))
    for a in (X, Y, h): a[~obj] = np.nan
    return obj, X, Y, h, H, st

if __name__ == '__main__':
    import sys
    from PIL import Image
    v = int(sys.argv[1]); box = [int(t) for t in sys.argv[2:6]]      # 반해상도 상자
    obj, X, Y, h, H, st = obj3d(v)
    lo, hi = float(sys.argv[6]), float(sys.argv[7])
    t = np.clip((h - lo) / (hi - lo), 0, 1)
    rgb = np.dstack([255 * t, 255 * (1 - abs(2 * t - 1)), 255 * (1 - t)])
    rgb[~obj] = 30; rgb[obj & (h > hi + 30)] = (90, 90, 90)
    x0, y0, x1, y1 = box
    Image.fromarray(rgb.astype(np.uint8)[y0:y1, x0:x1]).resize(((x1 - x0) * 2, (y1 - y0) * 2), Image.NEAREST).save(sys.argv[8])
