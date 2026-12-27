# セーフルームの物（自販機・扉・地図・箱…）の形を背景の絵から切り抜いて、光る輪郭と塗りの絵を作る
# 使い方: python3 make_outlines.py 背景.png 出力フォルダ プレビュー.jpg name=x0,y0,x1,y1 ...
import sys, cv2, numpy as np
src, outdir, prev_path = sys.argv[1], sys.argv[2], sys.argv[3]
spots = {}
for a in sys.argv[4:]:
    n, v = a.split('='); spots[n] = tuple(float(t) for t in v.split(','))
img = cv2.imread(src); H, W = img.shape[:2]
OW, OH = 768, 512
prev = cv2.resize(img, (OW, OH))
for name, (x0, y0, x1, y1) in spots.items():
    pad = 0.015
    r = (int((x0 - pad) * W), int((y0 - pad) * H), int((x1 - x0 + 2 * pad) * W), int((y1 - y0 + 2 * pad) * H))
    mask = np.zeros((H, W), np.uint8); bgm = np.zeros((1, 65), np.float64); fgm = np.zeros((1, 65), np.float64)
    cv2.grabCut(img, mask, r, bgm, fgm, 6, cv2.GC_INIT_WITH_RECT)
    m = np.where((mask == 1) | (mask == 3), 255, 0).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(m)
    if n > 1: k = 1 + np.argmax(st[1:, 4]); m = np.where(lab == k, 255, 0).astype(np.uint8)
    cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    c = cv2.convexHull(max(cs, key=cv2.contourArea))          # へこみ（取りこぼし）をなくす
    c = (c.astype(np.float32) * OW / W).astype(np.int32)
    line = np.zeros((OH, OW), np.uint8); cv2.polylines(line, [c], True, 255, 3, cv2.LINE_AA)
    glow = cv2.GaussianBlur(cv2.dilate(line, np.ones((5, 5), np.uint8)), (0, 0), 5)
    a = np.maximum(line, (glow.astype(np.float32) * 0.85).astype(np.uint8))
    white = np.full((OH, OW), 255, np.uint8)
    cv2.imwrite(f'{outdir}/shelter_ol_{name}.png', np.dstack([white] * 3 + [a]))
    fill = np.zeros((OH, OW), np.uint8); cv2.fillPoly(fill, [c], 255, cv2.LINE_AA)
    cv2.imwrite(f'{outdir}/shelter_fill_{name}.png', np.dstack([white] * 3 + [fill]))
    al = (a.astype(np.float32) / 255)[..., None]
    prev = (prev * (1 - al) + np.array([60, 215, 255], np.float32) * al).astype(np.uint8)
    x, y, w, h = cv2.boundingRect(c); print(f'{name}: {x/OW:.3f},{y/OH:.3f},{(x+w)/OW:.3f},{(y+h)/OH:.3f}')
cv2.imwrite(prev_path, prev)
