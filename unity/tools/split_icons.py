# Geminiのアイコン表（マゼンタ背景・横一列7個）を切り分けて、1個ずつ透明PNGにする
import sys, numpy as np
from PIL import Image
names=['icon_bio','icon_food','icon_coin','icon_handgun','icon_shotgun','icon_rocket','icon_fist']
im=np.array(Image.open(sys.argv[1]).convert('RGBA')).astype(np.int16)
r,g,b=im[...,0],im[...,1],im[...,2]
mag=(r>150)&(b>150)&(g<110)&(abs(r-b)<90)
im[...,3]=np.where(mag,0,255)
col=(im[...,3]>0).sum(0)
segs=[];s=None
for x,c in enumerate(col):
    if c>2 and s is None: s=x
    if c<=2 and s is not None:
        if x-s>15: segs.append((s,x))
        s=None
assert len(segs)==7, segs
for n,(x0,x1) in zip(names,segs):
    part=im[:,x0:x1]; ys=np.where((part[...,3]>0).any(1))[0]
    part=part[ys[0]:ys[-1]+1]
    h,w=part.shape[:2]; k=96/max(h,w)
    Image.fromarray(part.astype(np.uint8)).resize((max(1,round(w*k)),max(1,round(h*k))),Image.NEAREST).save(f'{sys.argv[2]}/{n}.png')
    print(n,w,h)
