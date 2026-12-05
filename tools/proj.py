"""투영식 탐색 공용: 변형의 XY/Z/Stage 높이 로드, 쌍선형 보간."""
import sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
_a=sys.argv; sys.argv=['x']; import s12map; sys.argv=_a
s12map.EXE=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','backup','orig','San12PK CostModZ.exe')
g=s12map.Game()
def load(v):
    xy=np.frombuffer(g.read(g.tbl['XY'][v]),'<u2').reshape(1344,1536,2).astype(float)
    z=np.frombuffer(g.read(g.tbl['Z'][v]),'<u4').reshape(1344,1536)
    b=g.fbase[v]; sid=0x212 if v==14 else 0x45c+b
    st=g.read(sid); H=np.frombuffer(st[16:16+257*257*4],'<f4').reshape(257,257).astype(float)
    return xy,z,H,st
def bil(H,i,j):
    i=np.clip(i,0,255.999); j=np.clip(j,0,255.999)
    i0=i.astype(int); j0=j.astype(int); fi=i-i0; fj=j-j0
    return H[i0,j0]*(1-fi)*(1-fj)+H[i0+1,j0]*fi*(1-fj)+H[i0,j0+1]*(1-fi)*fj+H[i0+1,j0+1]*fi*fj
