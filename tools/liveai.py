"""실행 중인 전투에서 AI 작전 지점 표(16칸)와 진영별 지휘 객체의 지점별 배정 현황을 읽기만 한다.  python liveai.py
전역 [G] = 전투 AI 관리 객체, [G+0x60] = AI 객체([+0xc] 지점 표), [G+0x2c~0x5c] = 지휘 객체들([+0x20 + 지점*80] 기록).
G 의 주소는 판마다 달라 실행 파일에서 명령 모양으로 찾는다(mov ecx,[G]; mov ecx,[ecx+0x60]; mov edx,[ecx+eax*4+0x18fc])."""
import ctypes, re, struct, subprocess, sys
from ctypes import wintypes as W
sys.stdout.reconfigure(encoding='utf-8')
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
ps = subprocess.run(['powershell', '-NoProfile', '-Command',
                     "Get-Process | ? { $_.ProcessName -like 'San12PK*' } | % { \"$($_.Id)|$($_.Path)\" }"],
                    capture_output=True).stdout.decode('cp949', 'replace').strip().splitlines()
if not ps: sys.exit('게임이 실행 중이 아닙니다')
pid, path = ps[0].split('|', 1); pid = int(pid)
d = open(path, 'rb').read()
m = re.search(rb'\x8b\x0d(....)\x8b\x49\x60\x8b\x94\x81\xfc\x18\x00\x00', d, re.S)
if not m: sys.exit('전역 주소를 못 찾았습니다')
G = struct.unpack('<I', m.group(1))[0]
h = k.OpenProcess(0x0410, False, pid)
def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    return b.raw if k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None
def u(a):
    r = rd(a, 4); return struct.unpack('<I', r)[0] if r else 0
mg = u(G)
print('실행 파일:', path.replace(chr(92), '/').split('/')[-1], ' G=%08x  관리 객체=%08x' % (G, mg))
if not mg: sys.exit('전투 중이 아닙니다')
ai = u(mg + 0x60); tbl = u(ai + 0xc)
print('AI 객체=%08x  지점 표=%08x' % (ai, tbl))
t = rd(tbl, 960) or bytes(960)
for s in range(16):
    r = t[s * 60:s * 60 + 60]; x, y = struct.unpack_from('<2i', r)
    if not any(r[:8]): print('  %2d (빈 칸)' % s); continue
    fl, p2c, p30, p34, obj = struct.unpack_from('<5I', r, 0x28)
    print('  %2d (%3d,%3d) L=%s atk=%s nx=%s 표시=%08x 2c=%d 30=%d 물체=%08x' % (
        s, x, y, r[8:16].hex(), r[24:32].hex(), r[32:40].hex(), fl, p2c & 0xff, p30 & 0xff, obj))
for off in range(0x2c, 0x60, 4):
    o = u(mg + off)
    if not o: continue
    vt = u(o); rec = rd(o + 0x20, 16 * 80) or bytes(1280)
    rows = []
    for s in range(16):
        a, b, c, w = struct.unpack_from('<4i', rec, s * 80)
        if a or b or c or w: rows.append('%d:배정%d/후보%d/가중%d(+4=%d)' % (s, a, c, w, b))
    print('지휘 객체 [+%02x] %08x vtbl=%08x  %s' % (off, o, vt, '  '.join(rows) or '(기록 없음)'))
# 지휘 객체가 거느린 부대와 각 부대의 배정 지점([부대+0x2cc], 255 = 없음)
for off in range(0x2c, 0x60, 4):
    o = u(mg + off)
    if not o: continue
    lst = u(o + 0x10)
    if not lst: continue
    node, n, us = u(lst + 8), u(lst + 0xc), []
    while node and len(us) < 40:
        un = u(node + 4)
        us.append('#%d→%d(%x)' % (u(un + 0x14), u(un + 0x2cc), u(un + 0x3c0)))
        node = u(node + 8)
    if us: print('부대 [+%02x] %d개: %s' % (off, n, ' '.join(us)))
