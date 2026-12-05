import sys;sys.path.insert(0,'.')
from pe import PE
from capstone import *
EXE='D:/SteamLibrary/steamapps/common/San12WPK/San12PK CostModZ.exe'
p=PE(EXE); md=Cs(CS_ARCH_X86,CS_MODE_32)
def dis(va,n=40):
    o=p.va2off(va)
    for i,ins in enumerate(md.disasm(p.d[o:o+n*8],va)):
        if i>=n: break
        print('%08x  %-8s %s'%(ins.address,ins.mnemonic,ins.op_str))
def func_start(va):
    o=p.va2off(va)
    for k in range(o,o-0x2000,-1):
        if p.d[k-1] in (0xcc,0xc3) and p.d[k] in (0x55,0x83,0x81,0x6a,0x53,0x56,0x51,0x8b,0x64) and (p.d[k-2]==0xcc or p.d[k-1]==0xcc): return p.off2va(k)
if __name__=='__main__':
    va=int(sys.argv[1],16); n=int(sys.argv[2]) if len(sys.argv)>2 else 40
    dis(va,n)
