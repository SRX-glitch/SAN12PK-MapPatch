"""관문을 맡은 부대의 길 자료를 읽는다(읽기 전용, 1회)."""
import ctypes, re, struct, subprocess, sys
from ctypes import wintypes as W
k = ctypes.WinDLL('kernel32', use_last_error=True); k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
ps = subprocess.run(['powershell', '-NoProfile', '-Command', "Get-Process | ? { $_.ProcessName -like 'San12PK*' } | % { \"$($_.Id)|$($_.Path)\" }"], capture_output=True).stdout.decode('cp949', 'replace').strip().splitlines()
pid, path = ps[0].split('|', 1); d = open(path, 'rb').read()
G = struct.unpack('<I', re.search(rb'\x8b\x0d(....)\x8b\x49\x60\x8b\x94\x81\xfc\x18\x00\x00', d, re.S).group(1))[0]
h = k.OpenProcess(0x0410, False, int(pid))
def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    return b.raw if k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None
def u(a):
    r = rd(a, 4); return struct.unpack('<I', r)[0] if r else 0
def cell(v): return (v >> 10) // 50 - 64
def dec(b):
    ws = struct.unpack('<%di' % (len(b) // 4), b)
    return ' '.join('(%d)' % cell(w) if 0x10000 < w < 0x1a00000 else '%x' % (w & 0xffffffff) for w in ws)
mg = u(G); seen = set()
for off in range(0x2c, 0x60, 4):
    o = u(mg + off)
    if not o: continue
    lst = u(o + 0x10); node = u(lst + 8) if lst else 0
    while node:
        un = u(node + 4); node = u(node + 8)
        if un in seen: continue
        seen.add(un); b = rd(un, 0x4a0)
        g = lambda q: struct.unpack_from('<i', b, q)[0]
        if g(0x14) >= 12: continue
        print('#%d 병과%d 지점%d/%d 칸(%d,%d) 목적(%d,%d) 목표%08x' % (g(0x14), g(0x1c), g(0x2c8) & 255, g(0x2cc) & 255, cell(g(0x40)), cell(g(0x44)), cell(g(0x64)), cell(g(0x68)), g(0x3cc) & 0xffffffff))
        print('   +3e0:', dec(b[0x3e0:0x4a0]))
        for q in (0x410, 0x434, 0x344, 0x348):
            p = g(q) & 0xffffffff
            if p > 0x10000:
                r = rd(p, 0x60)
                if r: print('   [+%x]=%08x:' % (q, p), dec(r))
        st, en, cnt = g(0x40c) & 0xffffffff, g(0x410) & 0xffffffff, g(0x414)
        if st > 0x10000 and en >= st and cnt > 0:
            r = rd(st, en - st + 28) or b''
            pts = []
            for i in range(0, len(r) - 27, 28):
                cp = struct.unpack_from('<I', r, i + 16)[0]
                c = rd(cp, 0x30) if cp > 0x10000 else None
                if c: pts.append('(%d,%d)' % struct.unpack_from('<2i', c, 0))
            print('   길(%d): ' % cnt + ' '.join(pts))
