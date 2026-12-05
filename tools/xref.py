import sys,struct;sys.path.insert(0,'.')
from pe import PE
import numpy as np
EXE='D:/SteamLibrary/steamapps/common/San12WPK/San12PK CostModZ.exe'
p=PE(EXE); d=p.d
n,va,vs,ra,rs=p.sec('.text')
t=np.frombuffer(d,np.uint8,rs,ra)
W=[np.frombuffer(t[sh:sh+(rs-sh)//4*4].tobytes(),'<u4') for sh in range(4)]
def refs(lo,hi):
    out=[]
    for sh in range(4):
        idx=np.nonzero((W[sh]>=lo)&(W[sh]<hi))[0]
        out+=[(int(W[sh][i]),p.base+va+sh+4*int(i)) for i in idx]
    return sorted(out)
if __name__=='__main__':
    lo,hi=int(sys.argv[1],16),int(sys.argv[2],16)
    for tgt,at in refs(lo,hi): print(hex(tgt),'<-',hex(at))
