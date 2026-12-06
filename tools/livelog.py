"""전투 내내 AI 작전 번호·전선·지점 표시·부대별 배정 지점과 위치를 2초마다 기록한다(읽기 전용).
  python livelog.py [출력 파일]      게임·전투가 시작되기를 기다렸다가 전투가 끝나면 멈춘다.
[G+진영*4] = 작전 번호(47절), [AI+0x18fc+진영*4] = 전선 층, [AI+0x1900] = 공격 측 전선, 부대 [+0x2cc] = 배정 지점."""
import ctypes, re, struct, subprocess, sys, time, os
from ctypes import wintypes as W
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.OpenProcess.restype = W.HANDLE
k.ReadProcessMemory.argtypes = [W.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
out = sys.argv[1] if len(sys.argv) > 1 else '../export/livelog_%s.txt' % time.strftime('%m%d_%H%M%S')
f = open(out, 'w', encoding='utf-8')
def P(*a):
    f.write(' '.join(str(x) for x in a) + '\n'); f.flush()
def find():
    ps = subprocess.run(['powershell', '-NoProfile', '-Command',
                         "Get-Process | ? { $_.ProcessName -like 'San12PK*' } | % { \"$($_.Id)|$($_.Path)\" }"],
                        capture_output=True).stdout.decode('cp949', 'replace').strip().splitlines()
    return ps[0].split('|', 1) if ps else None
P('기다리는 중', time.strftime('%H:%M:%S'))
while True:
    r = find()
    if r: break
    time.sleep(3)
pid, path = int(r[0]), r[1]
d = open(path, 'rb').read()
m = re.search(rb'\x8b\x0d(....)\x8b\x49\x60\x8b\x94\x81\xfc\x18\x00\x00', d, re.S)
if not m: P('전역 주소를 못 찾았습니다'); sys.exit(1)
G = struct.unpack('<I', m.group(1))[0]
h = k.OpenProcess(0x0410, False, pid)
def rd(a, n):
    b = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    return b.raw if k.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None
def u(a):
    r = rd(a, 4); return struct.unpack('<I', r)[0] if r else 0
def s(a):
    r = rd(a, 4); return struct.unpack('<i', r)[0] if r else 0
def cell(v): return (v >> 10) // 50 - 64 if v else -1
P('실행 파일', os.path.basename(path), 'G=%08x' % G)
t0 = None; last_pts = None; idle = 0
while True:
    if not rd(G, 4): P('게임 종료'); break
    mg = u(G)
    if not mg:
        if t0 is not None:
            idle += 1
            if idle > 5: P('전투 끝'); break
        time.sleep(2); continue
    idle = 0
    if t0 is None: t0 = time.time(); P('전투 시작', time.strftime('%H:%M:%S'))
    ai = u(mg + 0x60); tbl = u(ai + 0xc)
    t = rd(tbl, 960) or bytes(960)
    pts = []
    for i in range(16):
        r = t[i * 60:i * 60 + 60]
        if not any(r[:8]): continue
        x, y = struct.unpack_from('<2i', r); fl = struct.unpack_from('<I', r, 0x28)[0]
        pts.append('%d(%d,%d)L=%s atk=%s fl=%x obj=%08x' % (i, x - 64, y - 64, r[8:16].hex(), r[24:32].hex(), fl, struct.unpack_from('<I', r, 0x38)[0]))
    P('== t=%d 작전[진영0]=%d 작전[진영1]=%d G18=%d 전선=%d,%d 공격전선1900=%d 층수=%d 성문층=%d f8=%d 자리=%d' % (
        time.time() - t0, s(mg), s(mg + 4), s(mg + 0x18), s(ai + 0x18fc), s(ai + 0x1900), s(ai + 0x1900),
        s(ai + 0x18f0), s(ai + 0x18f4), s(ai + 0x18f8), s(ai + 0x18ec)))
    if pts != last_pts: P('  지점 ' + ' | '.join(pts)); last_pts = pts
    for off in range(0x2c, 0x60, 4):
        o = u(mg + off)
        if not o: continue
        rec = rd(o + 0x20, 16 * 80) or bytes(1280); rows = []
        for i in range(16):
            a, b, c, w = struct.unpack_from('<4i', rec, i * 80)
            if a or b or c or w: rows.append('%d:할당%d/근처적%d/가중%d(+4=%d)' % (i, a, c, w, b))
        lst = u(o + 0x10); us = []
        if lst:
            node = u(lst + 8)
            while node and len(us) < 40:
                un = u(node + 4); b = rd(un, 0x3e0) or bytes(0x3e0)
                g = lambda q: struct.unpack_from('<i', b, q)[0]
                us.append('#%d 병과%d 지점%d/%d 칸(%d,%d) 목적(%d,%d) 표지%x 목표%08x/%08x f24=%x' % (
                    g(0x14), g(0x1c), g(0x2c8) & 0xff, g(0x2cc) & 0xff, cell(g(0x40)), cell(g(0x44)), cell(g(0x64)), cell(g(0x68)),
                    g(0x3c0) & 0xffffffff, g(0x3cc) & 0xffffffff, g(0x3d4) & 0xffffffff, g(0x24) & 0xffffffff))
                if g(0x14) < 12 and (g(0x2c8) & 0xff) in (3, 9):          # 관문을 맡은 부대: 길 자료(+0x3f4~)를 날것으로
                    rw = rd(un + 0x3e0, 0x140) or bytes(0x140)
                    ws = struct.unpack('<80i', rw)
                    us.append('        길 ' + ' '.join(('%x:(%d)' % (0x3e0 + 4 * i, cell(w))) if 0 < w < 0x1a00000 and w > 0x10000 else '%x:%x' % (0x3e0 + 4 * i, w & 0xffffffff) for i, w in enumerate(ws) if w))
                node = u(node + 8)
        if rows or us:
            P('  작전객체 %d: %s' % ((off - 0x2c) // 4, '  '.join(rows)))
            def lst_(L, n=24):                      # 목록 구조체: [+8] 첫 마디, 마디 = 값, 물체, 다음
                r = []; nd = u(L + 8) if L else 0
                while nd and len(r) < n:
                    r.append('%08x:%08x' % (u(nd), u(nd + 4))); nd = u(nd + 8)
                return r
            ns = s(o + 0xf48); arr = u(o + 0x14)
            P('     후보[+18] ' + ' '.join(lst_(u(o + 0x18))) + ' | 지점목록[+1c] ' + ' '.join(lst_(u(o + 0x1c))))
            P('     칸수[f48]=%d f4c=%d f50=%d ' % (ns, s(o + 0xf4c), s(o + 0xf50)) +
              ' '.join('칸%d(%d):%s' % (i, s(arr + i * 16 + 0xc), ','.join(lst_(arr + i * 16, 12))) for i in range(max(0, min(ns, 12))) if arr))
            for x in us: P('     ' + x)
    time.sleep(2)
