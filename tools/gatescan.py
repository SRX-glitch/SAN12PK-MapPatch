"""전투 중 성문 객체 4개를 통째로 읽어 적는다(읽기 전용) — 성문 최대 내구가 어디에 있는지 찾기 위한 자료.
  python gatescan.py [출력 파일]     게임·전투를 기다렸다가 5초마다 20번 기록하고 끝난다.
전투 전역 [B] 는 0x428d00 의 «mov eax,[B]; mov eax,[eax+0x3c]; lea ecx,[eax-0x2d]» 로 찾는다. 성문 포인터 = [B+0x7ffd0+번호*4], 현재 내구 = [성문+0x5c]."""
import ctypes, re, struct, subprocess, sys, time, os
from ctypes import wintypes as W
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
out = sys.argv[1] if len(sys.argv) > 1 else '../export/gatescan_%s.txt' % time.strftime('%m%d_%H%M%S')
f = open(out, 'w', encoding='utf-8')
def P(*a):
    f.write(' '.join(str(x) for x in a) + '\n'); f.flush()
def find():
    ps = subprocess.run(['powershell', '-NoProfile', '-Command',
                         "Get-Process | ? { $_.ProcessName -like 'San12PK*' } | % { \"$($_.Id)|$($_.Path)\" }"],
                        capture_output=True).stdout.decode('cp949', 'replace').strip().splitlines()
    return ps[0].split('|', 1) if ps else None
while True:
    r = find()
    if r: break
    time.sleep(3)
pid, path = int(r[0]), r[1]
d = open(path, 'rb').read()
m = re.search(rb'\xa1(....)\x8b\x40\x3c(?:\x8d\x48\xd3\x83\xf9\x04|\xe9)', d, re.S)        # 패치된 판은 뒤가 훅 점프(e9)
if not m: P('전역 주소를 못 찾았습니다'); sys.exit(1)
B = struct.unpack('<I', m.group(1))[0]
h = k.OpenProcess(0x0410, False, pid)
def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    return b.raw if k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None
def u(a):
    r = rd(a, 4); return struct.unpack('<I', r)[0] if r else 0
P('실행 파일', os.path.basename(path), 'B=%08x' % B)
n = 0; prev = {}
while n < 20:
    if not rd(B, 4): P('게임 종료'); break
    b = u(B); gs = [u(b + 0x7ffd0 + i * 4) for i in range(4)] if b else []
    if not any(gs): time.sleep(3); continue
    n += 1; P('== 기록 %d %s 변형=%d' % (n, time.strftime('%H:%M:%S'), u(b + 0x3c)))
    for i, gp in enumerate(gs):
        if not gp: continue
        raw = rd(gp, 0x140) or bytes(0x140)
        if prev.get(i) == raw: P('  성문 %d 그대로' % i); continue
        prev[i] = raw; w = struct.unpack('<80i', raw)
        P('  성문 %d @%08x 내구[+0x5c]=%d 주성문[+0x68]=%d' % (i, gp, w[0x5c // 4], w[0x68 // 4]))
        for o in range(0, 0x140, 0x20):
            P('    +%03x ' % o + ' '.join('%08x' % (x & 0xffffffff) for x in w[o // 4:o // 4 + 8]))
    time.sleep(5)
P('끝')
