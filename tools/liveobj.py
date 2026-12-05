"""실행 중인 삼국지12 PK 의 전투 물체(본진·진) 상태를 읽기만 한다. python liveobj.py"""
import ctypes, struct, subprocess, sys
from ctypes import wintypes as W

k = ctypes.WinDLL('kernel32', use_last_error=True)
k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def find():
    out = subprocess.run(['tasklist', '/fo', 'csv', '/nh'], capture_output=True).stdout.decode('cp949', 'replace')
    for l in out.splitlines():
        f = l.strip('"').split('","')
        if len(f) > 1 and f[0].lower().startswith('san12pk') and 'launcher' not in f[0].lower():
            return f[0], int(f[1])
    return None, None


name, pid = find()
if not pid:
    sys.exit('게임이 실행 중이 아닙니다')
h = k.OpenProcess(0x0410, False, pid)
if not h:
    sys.exit('프로세스를 열 수 없습니다 (%d)' % ctypes.get_last_error())


def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)):
        return b'\0' * n
    return b.raw


def u(a): return struct.unpack('<I', rd(a, 4))[0]
def i(a): return struct.unpack('<i', rd(a, 4))[0]


print(name, pid)
B = u(0x32db0cc)
G = u(0x33d9100)
print('battle obj %08x  global %08x' % (B, G))
if not B:
    sys.exit('전투 중이 아닙니다')
n = i(B + 0x77890)
print('변형', i(B + 0x7788c), '레코드', n, '성문', i(B + 0x77894), '변형(G+0x3c)', i(G + 0x3c))
print('진영 색 [G+0x2ac+side*8]:', [i(G + 0x2ac + s * 8) for s in range(2)], ' 주변:', rd(G + 0x2a0, 0x30).hex())
for r in range(min(n, 64)):
    rec = struct.unpack('<16i', rd(B + 0x778b0 + r * 0x40, 0x40))
    img = B + 0x66a88 + r * 0x90
    raw = rd(img, 0x90)
    obj = u(B + 0x7f830 + r * 4)
    print('rec%2d 종류%3d 칸(%3d,%3d) 화면(%5d,%5d) 그림플래그[+0x18]=%08x obj=%08x  img: %s' % (
        r, rec[1], rec[2], rec[3], rec[4], rec[5], struct.unpack_from('<I', raw, 0x18)[0], obj, raw[:0x40].hex()))
for nm, off in (('본진0', 0x7ffb0), ('본진1', 0x7ffb4), ('높은쪽', 0x7ffe0), ('낮은쪽', 0x7ffe4)):
    o = u(B + off)
    if o:
        print(nm, '%08x' % o, 'side[+4]=%d idx[+0x14]=%d img=%08x,%08x cur[+0x10c]=%08x' % (
            i(o + 4), i(o + 0x14), u(o + 0x104), u(o + 0x108), u(o + 0x10c)))
        print('   ', rd(o, 0x120).hex())
for g in range(6):
    o = u(B + 0x7ffb8 + g * 4)
    if o:
        print('거점%d %08x 종류[+0xec]=%d 생존[+0xf0]=%d img=%08x,%08x,%08x' % (
            g, o, i(o + 0xec), i(o + 0xf0), u(o + 0x14), u(o + 0x18), u(o + 0x1c)))
        print('   ', rd(o, 0x100).hex())
