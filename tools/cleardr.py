import ctypes, sys
from ctypes import wintypes as W
sys.argv=[sys.argv[0],'0']
import io, contextlib
with contextlib.redirect_stdout(io.StringIO()):
    import liveobj as L
k=L.k
class CTX(ctypes.Structure):
    _fields_=[('ContextFlags',W.DWORD),('Dr0',W.DWORD),('Dr1',W.DWORD),('Dr2',W.DWORD),('Dr3',W.DWORD),('Dr6',W.DWORD),('Dr7',W.DWORD),('rest',ctypes.c_ubyte*700)]
class TE(ctypes.Structure):
    _fields_=[('sz',W.DWORD),('u',W.DWORD),('tid',W.DWORD),('pid',W.DWORD),('pri',W.LONG),('d',W.LONG),('f',W.DWORD)]
k.CreateToolhelp32Snapshot.restype=W.HANDLE; k.OpenThread.restype=W.HANDLE
k.Wow64GetThreadContext.argtypes=[W.HANDLE,ctypes.POINTER(CTX)]; k.Wow64SetThreadContext.argtypes=[W.HANDLE,ctypes.POINTER(CTX)]
s=k.CreateToolhelp32Snapshot(4,0); e=TE(); e.sz=ctypes.sizeof(TE); n=0
ok=k.Thread32First(s,ctypes.byref(e))
while ok:
    if e.pid==L.pid:
        h=k.OpenThread(0x1FFFFF,False,e.tid)
        if h:
            k.Wow64SuspendThread(h); c=CTX(); c.ContextFlags=0x10010
            if k.Wow64GetThreadContext(h,ctypes.byref(c)):
                if c.Dr7: n+=1
                c.Dr0=c.Dr1=c.Dr2=c.Dr3=c.Dr7=0; c.ContextFlags=0x10010; k.Wow64SetThreadContext(h,ctypes.byref(c))
            k.ResumeThread(h); k.CloseHandle(h)
    ok=k.Thread32Next(s,ctypes.byref(e))
print('cleared',n)
