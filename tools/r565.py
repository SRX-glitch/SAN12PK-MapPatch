import numpy as np,sys
from PIL import Image
p,w,out,mode=sys.argv[1],int(sys.argv[2]),sys.argv[3],sys.argv[4]
a=np.fromfile(p,'<u2'); h=a.size//w; a=a[:w*h].reshape(h,w)
if mode=='565': r=(a>>11)&31;g=(a>>5)&63;b=a&31; rgb=np.dstack([r*255//31,g*255//63,b*255//31])
elif mode=='1555': r=(a>>10)&31;g=(a>>5)&31;b=a&31; rgb=np.dstack([r*255//31,g*255//31,b*255//31])
else: r=(a>>8)&15;g=(a>>4)&15;b=a&15; rgb=np.dstack([r*17,g*17,b*17])
Image.fromarray(rgb.astype(np.uint8)).resize((w//4,h//4)).save(out)
