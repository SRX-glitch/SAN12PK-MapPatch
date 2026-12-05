"""성벽 관련 칸을 원화 위에 표시: python wallmap.py <변형> [x0 y0 x1 y1 (128격자)] [--scale s]
하늘=9, 파랑=31, 노랑/주황/빨강=13/15/14, 분홍=11, 회색=12, 연두/초록/청록=28/29/30. 출력 ../export/wallmap/vNN[_...].png"""
import sys, os
import numpy as np, mkxy
from PIL import Image, ImageDraw
from proj import g, load
import s12map
COL = {9: (90, 210, 255), 31: (40, 90, 255), 13: (255, 235, 0), 15: (255, 150, 0), 14: (255, 50, 50), 11: (255, 0, 255),
       12: (170, 170, 170), 28: (190, 255, 60), 29: (40, 200, 40), 30: (0, 200, 170)}
def run(v, box=None, scale=1.0, out=None):
    xy, z, H, st = load(v)
    o = 16 + 257 * 257 * 4 + 8
    ty = np.frombuffer(st[o:], np.uint8).reshape(256, 256, 4)[64:192, 64:192, 2]
    p = '../export/v%d/v%02d_color.png' % (v, v)
    if not os.path.exists(p): s12map.cmd_export(g, v, '../export/v%d' % v)
    im = Image.open(p).convert('RGB'); dr = ImageDraw.Draw(im)
    def P(x, y):
        r, c = mkxy.project((x + 64) * 50.0, (y + 64) * 50.0, float(H[64 + x, 64 + y])); return (2 * c, 2 * r)
    cells = np.argwhere(np.isin(ty, list(COL)))
    if box is None:
        box = (cells[:, 0].min() - 4, cells[:, 1].min() - 4, cells[:, 0].max() + 5, cells[:, 1].max() + 5)
    x0, y0, x1, y1 = box
    for x, y in cells:
        if x0 <= x < x1 and y0 <= y < y1:
            pts = [P(x, y), P(x + 1, y), P(x + 1, y + 1), P(x, y + 1)]; dr.line(pts + [pts[0]], fill=COL[int(ty[x, y])], width=2)
    pts = [P(min(max(x, 0), 127), min(max(y, 0), 127)) for x in (x0, x1) for y in (y0, y1)]
    cb = (int(min(p[0] for p in pts)) - 60, int(min(p[1] for p in pts)) - 160, int(max(p[0] for p in pts)) + 60, int(max(p[1] for p in pts)) + 60)
    im = im.crop(cb)
    if scale != 1: im = im.resize((int(im.size[0] * scale), int(im.size[1] * scale)), Image.LANCZOS)
    os.makedirs('../export/wallmap', exist_ok=True)
    out = out or '../export/wallmap/v%02d.png' % v
    im.save(out); print(out, im.size, 'box', box)
if __name__ == '__main__':
    a = sys.argv[1:]; sc = 1.0
    if '--scale' in a: i = a.index('--scale'); sc = float(a[i + 1]); del a[i:i + 2]
    run(int(a[0]), tuple(int(t) for t in a[1:5]) if len(a) >= 5 else None, sc, a[5] if len(a) > 5 else None)
