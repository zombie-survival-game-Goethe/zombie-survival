# Gemini で作った演出の絵を、ゲームで使える形にする
#  python3 split_fx.py sheet.png trap.png 出力フォルダ
#  sheet.png：2×2 に並んだ絵（左上 爆発／右上 黒煙／左下 緑のガス／右下 刃）
#  trap.png ：トラバサミの歯
# マゼンタ(#FF00FF)の背景を透明にし、それぞれ絵のある所だけを切り抜いて保存する
import sys, os
from PIL import Image
import numpy as np

def key(im):
    a = np.array(im.convert('RGBA')).astype(np.int16)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mag = (r > 150) & (b > 150) & (g < 110) & (abs(r - b) < 90)     # ほぼマゼンタ
    edge = (r > 110) & (b > 110) & (g < r - 50) & (g < b - 50)       # ふちの紫っぽいにじみ
    a[..., 3] = np.where(mag, 0, a[..., 3])
    fix = edge & ~mag
    a[..., 3] = np.where(fix, (a[..., 3] * 0.5).astype(np.int16), a[..., 3])   # にじみは半透明に
    a[..., 0] = np.where(fix, (g + 20).clip(0, 255), a[..., 0]); a[..., 2] = np.where(fix, (g + 20).clip(0, 255), a[..., 2])
    return Image.fromarray(a.astype(np.uint8))

def crop(im, pad=8):
    al = np.array(im)[..., 3]
    ys, xs = np.where(al > 20)
    if len(xs) == 0: return im
    x0, x1, y0, y1 = max(0, xs.min() - pad), min(im.width, xs.max() + pad), max(0, ys.min() - pad), min(im.height, ys.max() + pad)
    return im.crop((x0, y0, x1, y1))

def square(im):
    # 回転・拡大しても形がゆがまないよう、正方形の透明な台の真ん中に置く
    n = max(im.width, im.height)
    out = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    out.paste(im, ((n - im.width) // 2, (n - im.height) // 2))
    return out

sheet, trap, outdir = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(outdir, exist_ok=True)
s = key(Image.open(sheet))
w, h = s.size
names = {(0, 0): 'fx_explosion', (1, 0): 'fx_smoke', (0, 1): 'fx_gas', (1, 1): 'fx_slash'}
for (cx, cy), name in names.items():
    q = crop(s.crop((cx * w // 2, cy * h // 2, (cx + 1) * w // 2, (cy + 1) * h // 2)))
    q = square(q)
    q.save(os.path.join(outdir, name + '.png'))
    print(name, q.size)
t = crop(key(Image.open(trap)), pad=2)
t.save(os.path.join(outdir, 'fx_trap.png'))
print('fx_trap', t.size)
