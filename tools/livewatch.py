"""실행 중인 게임에 디버거로 붙어, 물체 그림의 «보임» 플래그를 누가 고치는지 기록한다.
python livewatch.py <초> <레코드번호>... (최대 4개)  → 표준출력에 기록. 끝나면 떨어진다(게임은 계속 실행)."""
import ctypes, struct, sys, time
from ctypes import wintypes as W
import liveobj as L

k = L.k
secs = int(sys.argv[1]); recs = [int(x) for x in sys.argv[2:6]]
addrs = [L.B + 0x66a88 + r * 0x90 + 0x18 for r in recs]


class FSA(ctypes.Structure):
    _fields_ = [('a', W.DWORD * 7), ('reg', ctypes.c_ubyte * 80), ('cr0', W.DWORD)]


class CTX(ctypes.Structure):          # WOW64_CONTEXT
    _fields_ = [('ContextFlags', W.DWORD), ('Dr0', W.DWORD), ('Dr1', W.DWORD), ('Dr2', W.DWORD), ('Dr3', W.DWORD),
                ('Dr6', W.DWORD), ('Dr7', W.DWORD), ('Float', FSA),
                ('SegGs', W.DWORD), ('SegFs', W.DWORD), ('SegEs', W.DWORD), ('SegDs', W.DWORD),
                ('Edi', W.DWORD), ('Esi', W.DWORD), ('Ebx', W.DWORD), ('Edx', W.DWORD), ('Ecx', W.DWORD), ('Eax', W.DWORD),
                ('Ebp', W.DWORD), ('Eip', W.DWORD), ('SegCs', W.DWORD), ('EFlags', W.DWORD), ('Esp', W.DWORD), ('SegSs', W.DWORD),
                ('Ext', ctypes.c_ubyte * 512)]


class DEV(ctypes.Structure):
    _fields_ = [('code', W.DWORD), ('pid', W.DWORD), ('tid', W.DWORD), ('pad', W.DWORD), ('u', ctypes.c_ubyte * 160)]


k.OpenThread.restype = W.HANDLE
k.Wow64GetThreadContext.argtypes = [W.HANDLE, ctypes.POINTER(CTX)]
k.Wow64SetThreadContext.argtypes = [W.HANDLE, ctypes.POINTER(CTX)]
CTX_DBG, CTX_CTL_INT = 0x10010, 0x10003
threads = {}


def arm(tid, on=True):
    h = threads.get(tid) or k.OpenThread(0x1FFFFF, False, tid)
    if not h: return
    threads[tid] = h
    c = CTX(); c.ContextFlags = CTX_DBG
    if not k.Wow64GetThreadContext(h, ctypes.byref(c)): return
    d7 = 0
    for n, a in enumerate(addrs):
        setattr(c, 'Dr%d' % n, a if on else 0)
        if on: d7 |= (1 << (n * 2)) | (0b1101 << (16 + n * 4))      # 쓰기, 4바이트
    c.Dr7 = d7; c.Dr6 = 0; c.ContextFlags = CTX_DBG
    k.Wow64SetThreadContext(h, ctypes.byref(c))


def tids(pid):
    class TE(ctypes.Structure):
        _fields_ = [('sz', W.DWORD), ('u', W.DWORD), ('tid', W.DWORD), ('pid', W.DWORD), ('pri', W.LONG), ('d', W.LONG), ('f', W.DWORD)]
    k.CreateToolhelp32Snapshot.restype = W.HANDLE
    s = k.CreateToolhelp32Snapshot(4, 0); e = TE(); e.sz = ctypes.sizeof(TE); out = []
    ok = k.Thread32First(s, ctypes.byref(e))
    while ok:
        if e.pid == pid: out.append(e.tid)
        ok = k.Thread32Next(s, ctypes.byref(e))
    k.CloseHandle(s); return out


if not k.DebugActiveProcess(L.pid):
    sys.exit('붙지 못했습니다 %d' % ctypes.get_last_error())
k.DebugSetProcessKillOnExit(False)
print('붙음. 감시:', [(r, hex(a)) for r, a in zip(recs, addrs)], flush=True)
for t in tids(L.pid): arm(t)
end = time.time() + secs; ev = DEV(); hits = 0
try:
    while time.time() < end and hits < 60:
        if not k.WaitForDebugEvent(ctypes.byref(ev), 200): continue
        cont = 0x00010002
        if ev.code == 1:
            exc = struct.unpack_from('<I', bytes(ev.u), 0)[0]
            if exc in (0x80000004, 0x4000001E):
                h = threads.get(ev.tid); c = CTX(); c.ContextFlags = CTX_DBG | CTX_CTL_INT
                k.Wow64GetThreadContext(h, ctypes.byref(c))
                st = struct.unpack('<48I', L.rd(c.Esp, 192))
                rets = [x for x in st if 0x401000 <= x < 0x1e05000][:10]
                vals = [L.u(a) for a in addrs]
                print('HIT dr6=%x eip=%08x ebp=%08x 값=%s 스택=%s' % (c.Dr6, c.Eip, c.Ebp, vals, ' '.join('%x' % x for x in rets)), flush=True)
                hits += 1
                c.Dr6 = 0; c.ContextFlags = CTX_DBG; k.Wow64SetThreadContext(h, ctypes.byref(c))
            elif exc in (0x80000003, 0x4000001F):
                cont = 0x00010002
            else:
                print('예외 %08x (게임에 넘김)' % exc, flush=True)
                cont = 0x80010001
        elif ev.code == 2:
            arm(ev.tid)
        elif ev.code == 4:
            threads.pop(ev.tid, None)
        elif ev.code == 5:
            print('게임 종료', flush=True); break
        k.ContinueDebugEvent(ev.pid, ev.tid, cont)
finally:
    for t in list(threads): arm(t, False)
    k.DebugActiveProcessStop(L.pid)
    print('떨어짐', flush=True)
