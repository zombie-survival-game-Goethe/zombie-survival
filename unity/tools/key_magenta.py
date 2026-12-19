# マゼンタ(#FF00FF)の背景を透明にして、1536x1024に揃える
import sys
from PIL import Image
import numpy as np
src,dst=sys.argv[1],sys.argv[2]
im=Image.open(src).convert('RGBA').resize((1536,1024),Image.NEAREST)
a=np.array(im).astype(np.int16)
r,g,b=a[...,0],a[...,1],a[...,2]
mag=(r>150)&(b>150)&(g<110)&(abs(r-b)<90)               # ほぼマゼンタ
edge=(r>110)&(b>110)&(g<r-50)&(g<b-50)                    # ふちの紫っぽいにじみ
a[...,3]=np.where(mag,0,a[...,3])
fix=edge&~mag                                             # にじみは紫を抜いて暗く
a[...,0]=np.where(fix,(g+20).clip(0,255),a[...,0]); a[...,2]=np.where(fix,(g+20).clip(0,255),a[...,2])
Image.fromarray(a.astype(np.uint8)).save(dst)
print(dst, 'transparent share', round(float((a[...,3]==0).mean()),2))
