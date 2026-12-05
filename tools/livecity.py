"""실행 중인 삼국지12 PK 에서 도시별 전투맵 변형·②변형·«②맵을 쓰는 출발 도시»를 읽기만 한다.  python livecity.py"""
import ctypes, struct, subprocess, sys
from ctypes import wintypes as W
import s12map
sys.stdout.reconfigure(encoding='utf-8')
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
out = subprocess.run(['tasklist', '/fo', 'csv', '/nh'], capture_output=True).stdout.decode('cp949', 'replace')
pid = None
for l in out.splitlines():
    f = l.strip('"').split('","')
    if len(f) > 1 and f[0].lower().startswith('san12pk') and 'launcher' not in f[0].lower(): pid = int(f[1])
if not pid: sys.exit('게임이 실행 중이 아닙니다')
h = k.OpenProcess(0x0410, False, pid)
def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    return b.raw if k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else b'\0' * n
u = lambda a: struct.unpack('<I', rd(a, 4))[0]
N = s12map.NAMES
sb = lambda x: x - 256 if x > 127 else x
for i in range(40):                       # 도시 객체 = 0x3743708 + 4 + i*0x52d0 (0x58a260), [객체+4] = 고정 자료
    rec = u(0x3743708 + 4 + i * 0x52d0 + 4)
    if not rec: print(i, '자료 없음(시나리오를 불러온 뒤 실행)'); continue
    w = u(rec + 0x34); A, B = sb((w >> 9) & 0xff), sb((w >> 17) & 0xff)
    r = struct.unpack('<3i', rd(rec + 0x6c, 12))
    if B != -1 or '-a' in sys.argv:
        print(i, N[i], '맵', A, N[A] if 0 <= A < 50 else '', '/ ②', B, N[B] if 0 <= B < 50 else '', '/ ②를 쓰는 출발 도시', [N[x] if 0 <= x < 40 else x for x in r])
