import numpy as np
from PIL import Image
rng=np.random.default_rng(11)
W,H=480,270
yy,xx=np.mgrid[0:H,0:W]
A=np.zeros((H,W)); C=np.zeros((H,W))   # 濃さ・色の段階
def splat(cx,cy,r,col):
    # でこぼこした輪郭のかたまり＋まわりの飛び散り
    ang=np.arctan2(yy-cy,xx-cx); d=np.hypot(xx-cx,yy-cy)
    k=rng.integers(5,11); ph=rng.random(4)*6.28
    rr=r*(1+0.28*np.sin(k*ang+ph[0])+0.15*np.sin((k+3)*ang+ph[1])+0.1*np.sin(2*ang+ph[2]))
    m=d<rr
    A[m]=1; C[m]=np.maximum(C[m],col)
    for _ in range(int(r*1.5)):
        a=rng.uniform(0,6.28); dist=r*rng.uniform(1.1,2.6); s=rng.uniform(0.6,max(1,r*0.18))
        x,y=cx+np.cos(a)*dist,cy+np.sin(a)*dist
        m2=np.hypot(xx-x,yy-y)<s; A[m2]=1; C[m2]=np.maximum(C[m2],col*0.8)
def drip(x,y0,L,w,col):
    x=int(x); A[y0:y0+L,max(0,x-w):x+w]=1; C[y0:y0+L,max(0,x-w):x+w]=col
    m=np.hypot(xx-x,yy-(y0+L))<w+1.2; A[m]=1; C[m]=col
def edgepoint():
    s=rng.integers(4); t=rng.random()
    if s==0: return t*W,rng.random()**1.5*28
    if s==1: return t*W,H-rng.random()**1.5*22
    if s==2: return rng.random()**1.5*40,t*H
    return W-rng.random()**1.5*40,t*H
for _ in range(70):
    x,y=edgepoint()
    if 0.3*W<x<0.7*W and 0.2*H<y<0.8*H: continue
    splat(x,y,rng.uniform(3,11),rng.uniform(0.3,1))
for cx,cy in [(0,0),(W,0),(0,H),(W,H)]:
    for _ in range(7): splat(cx+rng.normal(0,30),cy+rng.normal(0,20),rng.uniform(10,26),rng.uniform(0.5,1))
for _ in range(22):
    x=rng.uniform(0,W)
    if 0.3*W<x<0.7*W and rng.random()<0.75: continue
    y0=int(rng.uniform(0,10)); drip(x,y0,int(rng.uniform(10,55)),int(rng.integers(1,3)),rng.uniform(0.4,1))
# 色3段階（暗い赤・赤・明るい赤のつや）
lv=np.select([C<0.45,C<0.8],[0,1],2)
pal=np.array([[92,6,10],[140,12,16],[176,24,26]],dtype=np.uint8)
rgb=pal[lv]
# 内側のふちに暗い線（ドット絵の輪郭っぽく）
inner=(A>0)&((np.roll(A,1,0)==0)|(np.roll(A,-1,0)==0)|(np.roll(A,1,1)==0)|(np.roll(A,-1,1)==0))
rgb[inner]=[60,4,8]
a=np.where(A>0,225,0).astype(np.uint8)
img=Image.fromarray(np.dstack([rgb,a]),'RGBA').resize((1920,1080),Image.NEAREST)
img.save('/home/claude/ui/blood_frame.png')
bg=Image.open('/mnt/user-data/uploads/5dc6bb69-image.png').convert('RGBA').resize((1920,1280)).crop((0,100,1920,1180))
bg.alpha_composite(img); bg.convert('RGB').resize((960,540)).save('/home/claude/ui/blood_prev.jpg')
