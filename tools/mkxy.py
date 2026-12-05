"""높이맵(257x257 float, 격자 50단위)에서 BmpMapXY / BmpMapZ / Bmp2WorldTbl 을 만든다.
투영(반해상도 1536x1344 기준, 모든 맵 공통):
  col = KC*(X+Y) + C0
  row = KR*(Y-X) - KH*h + R0
  Z   = ZD*(X-Y) - ZH*h + Z0   (지형 화소; 물체 화소는 상위 바이트 0x30)
"""
import numpy as np
KC,C0=0.1933385,-1705.2076
KR,KH,R0=0.119805,0.214639,769.615
ZD,ZH,Z0=46.602,52.036,429260.0
W2,H2=1536,1344
def bil(H,i,j):
    i=np.clip(i,0,255.999); j=np.clip(j,0,255.999)
    i0=i.astype(int); j0=j.astype(int); fi=i-i0; fj=j-j0
    return H[i0,j0]*(1-fi)*(1-fj)+H[i0+1,j0]*fi*(1-fj)+H[i0,j0+1]*(1-fi)*fj+H[i0+1,j0+1]*fi*fj
def project(X,Y,h):
    return KR*(Y-X)-KH*h+R0, KC*(X+Y)+C0
def raycast(H,step=4,rows=H2,cols=W2,scale=1):
    """화면 화소 -> 월드 (X,Y). scale=4 면 1/4 해상도(Bmp2World)."""
    D=np.arange(-12800,12800,0.5)            # 먼 곳 -> 가까운 곳
    out=np.zeros((rows,cols,2))
    rr=np.arange(rows)*scale
    for c in range(cols):
        S=(c*scale-C0)/KC
        X=(S-D)/2; Y=(S+D)/2
        ok=(X>=0)&(X<=12800)&(Y>=0)&(Y<=12800)
        d=D[ok]; h=bil(H,X[ok]/50,Y[ok]/50)
        r=KR*d-KH*h+R0
        # 가까운 쪽에서 본 가시 윤곽: 뒤에서부터의 누적 최소
        vis=np.minimum.accumulate(r[::-1])[::-1]
        dd=np.interp(rr,vis,d)               # vis 는 d 에 대해 단조 증가
        out[:,c,0]=(S-dd)/2; out[:,c,1]=(S+dd)/2
    return out
def grids(H):
    """BtlGridsRenderd: 257x257 꼭짓점의 원화(3072x2688) 화면 좌표 (x,y) i32. 8B 헤더(257,257)."""
    import struct
    x,y=np.mgrid[0:257,0:257]*50.0
    r,c=project(x,y,H)
    return struct.pack('<2I',257,257)+np.dstack([np.round(2*c),np.round(2*r)]).astype('<i4').tobytes()
