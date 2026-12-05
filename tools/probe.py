import numpy as np,sys
a=np.fromfile(sys.argv[1],np.uint8).astype(float)
for stride in range(256,8193,4):
    if a.size%stride: continue
    m=a[: (a.size//stride-1)*stride]
    d=np.abs(m-a[stride:stride+m.size]).mean()
    print(stride,round(d,2))
