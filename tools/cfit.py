import numpy as np,heapq,sys
from proj import *
def loadv(v):
    i0=g.read(g.tbl['MapInfo'][v])
    D=np.frombuffer(i0[0x108800:0x10c800],np.uint8).reshape(128,128)
    A0=np.frombuffer(i0[:0x800],np.uint8).reshape(1024,2).astype(int)
    C0=np.frombuffer(i0[0x8800:0x108800],np.uint8).reshape(1024,1024).astype(int)
    st=g.read(0x212 if v==14 else 0x45c+g.fbase[v]); cell=np.frombuffer(st[16+257*257*4+8:],np.uint8).reshape(256,256,4)[64:192,64:192]
    H=np.frombuffer(st[16:16+257*257*4],'<f4').reshape(257,257)
    return D,A0,C0,cell,H
NB=[(dr,dc) for dr in (-1,0,1) for dc in (-1,0,1) if dr or dc]
def dij(pas,cost,src,diagmul=1.0):
    dist=np.full((128,128),1e9); prev={}; dist[src]=0; pq=[(0,src)]
    while pq:
        d,(r,c)=heapq.heappop(pq)
        if d>dist[r,c]: continue
        for dr,dc in NB:
            rr,cc=r+dr,c+dc
            if 0<=rr<128 and 0<=cc<128 and pas[rr,cc]:
                nd=d+cost[rr,cc]*(diagmul if dr and dc else 1)
                if nd<dist[rr,cc]-1e-9: dist[rr,cc]=nd; prev[rr,cc]=(r,c); heapq.heappush(pq,(nd,(rr,cc)))
    return dist,prev
if __name__=='__main__':
    v=int(sys.argv[1]); D,A0,C0,cell,H=loadv(v); pas=D!=127
    ids=np.nonzero(A0[:,0]!=0x80)[0]; P=A0[ids]
    ty=cell[...,2].astype(int)+32*(cell[...,3]>0)   # 종류 + 플래그
    kinds=sorted(set(ty[pas].tolist())); kidx={k:i for i,k in enumerate(kinds)}
    w=np.ones(len(kinds))
    srcs=list(range(0,len(ids),max(1,len(ids)//24)))
    for it in range(6):
        cost=np.ones((128,128)); 
        for k,i in kidx.items(): cost[ty==k]=max(w[i],0.05)
        rows=[];rhs=[];err=[]
        for s in srcs:
            dist,prev=dij(pas,cost,tuple(P[s]))
            for j in range(0,len(ids),3):
                t=tuple(P[j]); 
                if dist[t]>1e8 or j==s: continue
                cnt=np.zeros(len(kinds)); q=t
                while q!=tuple(P[s]): cnt[kidx[ty[q]]]+=1; q=prev[q]
                rows.append(cnt); rhs.append(C0[ids[s],ids[j]]-1); err.append(dist[t]-rhs[-1])
        err=np.array(err); print('it',it,'rms %.2f exact(round) %.3f'%(err.std(),(np.round(err)==0).mean()), dict(zip(kinds,np.round(w,2))))
        w=np.linalg.lstsq(np.array(rows),np.array(rhs),rcond=None)[0]
