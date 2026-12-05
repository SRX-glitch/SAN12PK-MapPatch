"""삼국지12 PK 전투맵 도구.

  python s12map.py list                      변형(0~49) 표 출력
  python s12map.py export <변형> <폴더>       원화·미니맵·중간맵·통행도 PNG로 추출
  python s12map.py import <변형> <원화.png>   원화(3072x2688)를 아카이브에 제자리 덮어쓰기(백업 생성)
  python s12map.py restore <백업파일>         백업 되돌리기

게임 폴더는 환경변수 SAN12_DIR (기본 D:/SteamLibrary/steamapps/common/San12WPK).
"""
import os, struct, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pe import PE

sys.stdout.reconfigure(encoding='utf-8')
ROOT = os.environ.get('SAN12_DIR', 'D:/SteamLibrary/steamapps/common/San12WPK')
EXE = os.path.join(ROOT, os.environ.get('SAN12_EXE', 'San12PK CostModZ.exe'))   # 일본판은 San12PK.exe
W, H = 3072, 2688          # 전투맵 원화 크기 (RGB565)
NFIELD, NCF = 45, 5
NAMES = ('양평 북평 계 남피 평원 업 진양 북해 하비 소패 복양 진류 허창 여남 낙양 장안 천수 서량 수춘 여강 건업 오 회계 시상 완 '
         '상용 강하 신야 양양 강릉 장사 무릉 계양 영릉 영안 한중 자동 강주 성도 운남 낙양② 장안② 한중② 성도② 자동② '
         '대전평지 대전도하 대전산악 대전장성 대전팔진').split()


class Game:
    def __init__(s):
        s.pe = PE(EXE)
        d = s.pe.d
        # 아카이브 목록과 전역 ID 시작 번호
        v0 = s.pe.off2va(d.find(b'resfiles_00.bin\0'))
        t = d.find(struct.pack('<I', v0))
        s.arch = []
        for i in range(32):
            o = s.pe.va2off(struct.unpack_from('<I', d, t + 4 * i)[0])
            if o is None or not d[o:o + 9] == b'resfiles_':
                break
            s.arch.append(d[o:d.index(b'\0', o)].decode())
        n = len(s.arch)
        s.base = list(struct.unpack_from('<%dI' % (n + 1), d, t + 4 * n + 4))
        # 변형별 표: [cf 5개][야전 45개] 묶음이 Color, XY, Z, MiniMap 순으로 이어진다
        c = d.find(struct.pack('<5I', 0x36, 0x37, 0x38, 0x25c, 0x25d))
        s.tbl = {}
        for k, name in enumerate(['Color', 'XY', 'Z', 'MiniMap']):
            a = struct.unpack_from('<50I', d, c + 200 * k)
            s.tbl[name] = list(a[5:]) + list(a[:5])
        s.fbase = list(struct.unpack_from('<45I', d, c - 180)) + [1, 2, 3, 4, 5]
        mid = c + 800 + 4
        s.off_names, s.off_tbl = t, c          # 아카이브 이름 포인터 표 / 변형별 표의 파일 오프셋
        s.tbl['MidMap'] = list(struct.unpack_from('<45I', d, mid)) + [None] * 5
        m = d.find(struct.pack('<4I', 0x373, 0x374, 0x375, 0x376))
        info = struct.unpack_from('<32I', d, m)
        s.off_info = m
        s.tbl['MapInfo'] = [info[s.fbase[v] - 1] if v < 45 else info[27 + v - 45] for v in range(50)]

    def locate(s, fid):
        """전역 ID -> (아카이브 경로, 오프셋, 크기)"""
        for i in range(len(s.arch) - 1, -1, -1):
            if fid >= s.base[i]:
                path = os.path.join(ROOT, s.arch[i])
                with open(path, 'rb') as f:
                    f.seek(16 + 8 * (fid - s.base[i]))
                    off, size = struct.unpack('<II', f.read(8))
                return path, off, size

    def read(s, fid):
        path, off, size = s.locate(fid)
        with open(path, 'rb') as f:
            f.seek(off)
            return f.read(size)


def rgb565_to_img(b):
    a = np.frombuffer(b, '<u2').reshape(H, W)
    rgb = np.dstack([((a >> 11) & 31) * 255 // 31, ((a >> 5) & 63) * 255 // 63, (a & 31) * 255 // 31])
    return Image.fromarray(rgb.astype(np.uint8))


def img_to_rgb565(im):
    a = np.asarray(im.convert('RGB')).astype(np.uint16)
    v = ((a[:, :, 0] >> 3) << 11) | ((a[:, :, 1] >> 2) << 5) | (a[:, :, 2] >> 3)
    return v.astype('<u2').tobytes()


def g1t_to_img(b):
    n = (len(b) - 44) // 4
    side = int(round(n ** 0.5))
    a = np.frombuffer(b[44:44 + side * side * 4], np.uint8).reshape(side, side, 4)
    return Image.fromarray(a[:, :, [2, 1, 0, 3]])


def cmd_list(g):
    print('변형\t종류\t기본맵\tColor\tXY\tZ\tMini\tMid\tMapInfo')
    for v in range(50):
        kind = NAMES[v]
        row = [g.tbl[k][v] for k in ('Color', 'XY', 'Z', 'MiniMap', 'MidMap', 'MapInfo')]
        print(v, kind, ('bf%02d' if v < 45 else 'cf%02d') % g.fbase[v],
              *['-' if x is None else '%x' % x for x in row], sep='\t')


def cmd_export(g, v, out):
    os.makedirs(out, exist_ok=True)
    rgb565_to_img(g.read(g.tbl['Color'][v])).save(os.path.join(out, 'v%02d_color.png' % v))
    g1t_to_img(g.read(g.tbl['MiniMap'][v])).save(os.path.join(out, 'v%02d_minimap.png' % v))
    if g.tbl['MidMap'][v] is not None:
        g1t_to_img(g.read(g.tbl['MidMap'][v])).save(os.path.join(out, 'v%02d_midmap.png' % v))
    info = g.read(g.tbl['MapInfo'][v])
    d = np.frombuffer(info[0x108800:0x10c800], np.uint8).reshape(128, 128)
    pal = np.zeros((256, 3), np.uint8)
    pal[127] = (255, 255, 255); pal[1] = (110, 110, 110); pal[0] = (200, 40, 40)
    Image.fromarray(pal[d]).resize((512, 512), Image.NEAREST).save(os.path.join(out, 'v%02d_passable.png' % v))
    print('추출 완료:', out)


def cmd_import(g, v, png):
    im = Image.open(png)
    if im.size != (W, H):
        sys.exit('원화 크기는 %dx%d 이어야 합니다 (받은 것: %dx%d)' % (W, H, *im.size))
    data = img_to_rgb565(im)
    path, off, size = g.locate(g.tbl['Color'][v])
    assert size == len(data) == W * H * 2
    bak = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'backup')
    os.makedirs(bak, exist_ok=True)
    bakf = os.path.join(bak, 'color_v%02d_%s_%x.bak' % (v, os.path.basename(path), off))
    with open(path, 'r+b') as f:
        f.seek(off)
        old = f.read(size)
        if not os.path.exists(bakf):
            with open(bakf, 'wb') as b:
                b.write(struct.pack('<I', off) + os.path.basename(path).encode().ljust(60, b'\0') + old)
        f.seek(off)
        f.write(data)
    print('덮어씀:', path, hex(off), '백업:', os.path.normpath(bakf))


def cmd_restore(bakf):
    b = open(bakf, 'rb').read()
    off = struct.unpack_from('<I', b)[0]
    name = b[4:64].rstrip(b'\0').decode()
    with open(os.path.join(ROOT, name), 'r+b') as f:
        f.seek(off)
        f.write(b[64:])
    print('되돌림:', name, hex(off))


if __name__ == '__main__':
    a = sys.argv[1:]
    if not a:
        sys.exit(__doc__)
    if a[0] == 'restore':
        cmd_restore(a[1])
    else:
        g = Game()
        if a[0] == 'list':
            cmd_list(g)
        elif a[0] == 'export':
            cmd_export(g, int(a[1]), a[2])
        elif a[0] == 'import':
            cmd_import(g, int(a[1]), a[2])
