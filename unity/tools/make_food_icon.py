# 汚染（バイオハザード）と空腹（フォークとナイフ）のドット絵アイコン。24x24で作って4倍に
import numpy as np
from PIL import Image, ImageDraw
OUT=(20,16,24,255)
def outline(mask):
    m=mask.astype(bool); o=np.zeros_like(m)
    for dy,dx in [(-1,0),(1,0),(0,-1),(0,1),(-1,-1),(1,1),(-1,1),(1,-1)]:
        o|=np.roll(np.roll(m,dy,0),dx,1)
    return o&~m
def finish(mask,shade,base,light,dark,name):
    n=mask.shape[0]; img=np.zeros((n,n,4),np.uint8)
    img[mask]=base; img[mask&shade==1]=light; img[mask&(shade==2)]=dark
    img[outline(mask)]=OUT
    Image.fromarray(img,'RGBA').resize((n*4,n*4),Image.NEAREST).save(f'/home/claude/ui/icons/{name}.png')

# ---- バイオハザード：大きく描いて24マスに縮める ----
S=480; im=Image.new('L',(S,S),0); d=ImageDraw.Draw(im); c=S/2
import math
for k in range(3):
    a=math.radians(-90+120*k)
    # 三日月：大きい円 − 外寄りの小さい円
    R=105; off=95
    x,y=c+off*math.cos(a),c+off*math.sin(a)
    d.ellipse([x-R,y-R,x+R,y+R],fill=255)
for k in range(3):
    a=math.radians(-90+120*k)
    r2=78; off2=125
    x,y=c+off2*math.cos(a),c+off2*math.sin(a)
    d.ellipse([x-r2,y-r2,x+r2,y+r2],fill=0)
# 真ん中の輪と穴
d.ellipse([c-70,c-70,c+70,c+70],outline=255,width=26)
d.ellipse([c-30,c-30,c+30,c+30],fill=0)
for k in range(3):  # 輪を切るすき間
    a=math.radians(-90+120*k)
    d.line([c+20*math.cos(a),c+20*math.sin(a),c+90*math.cos(a),c+90*math.sin(a)],fill=0,width=18)
N=24
small=np.array(im.resize((N-2,N-2),Image.BOX))>110
mask=np.zeros((N,N),bool); mask[1:-1,1:-1]=small
yy,xx=np.mgrid[0:N,0:N]
shade=np.where(yy+xx<N-3,1,np.where(yy+xx>N+5,2,0))
finish(mask,shade,(74,222,128,255),(187,247,208,255),(22,128,61,255),'icon_bio')

# ---- フォークとナイフ（手で1マスずつ） ----
G=[
"........................",
"..X.X.X..........XX.....",
"..X.X.X.........XXX.....",
"..X.X.X........XXXX.....",
"..X.X.X........XXXX.....",
"..X.X.X........XXXX.....",
"..XXXXX........XXXX.....",
"..XXXXX........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"....X..........XXX......",
"....X...........XX......",
"....X...........XX......",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"...XXX.........XXXX.....",
"....X...........XX......",
"........................",
]
mask=np.array([[ch=='X' for ch in row] for row in G])
mask=np.roll(mask,2,1)   # 真ん中寄せ
shade=np.zeros(mask.shape,int)
for y in range(24):
    xs=np.where(mask[y])[0]
    if len(xs): shade[y,xs[0]]=1   # 左のふちを明るく
shade[13:,:]=np.where(mask[13:],np.where(shade[13:]==1,1,2),0)  # 柄は少し暗い茶系に
img=np.zeros((24,24,4),np.uint8)
img[mask]=(250,204,21,255); img[mask&(shade==1)]=(254,240,138,255)
handle=mask.copy(); handle[:13,:]=False
img[handle]=(180,110,40,255); img[handle&(shade==1)]=(214,150,70,255)
img[outline(mask)]=OUT
Image.fromarray(img,'RGBA').resize((96,96),Image.NEAREST).save('/home/claude/ui/icons/icon_food.png')

# 確認用
prev=Image.new('RGBA',(260,120),(10,10,14,255))
prev.alpha_composite(Image.open('/home/claude/ui/icons/icon_bio.png'),(10,12)); prev.alpha_composite(Image.open('/home/claude/ui/icons/icon_food.png'),(140,12))
prev.convert('RGB').resize((520,240),Image.NEAREST).save('/home/claude/ui/icons/prev.png')
