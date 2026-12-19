#!/usr/bin/env python3
"""fps_assets/ の絵を index.html の FPS_ASSETS に書き込む。

ファイル名（拡張子なし）がそのまま名前になる：bg_01_farm, en_zombie, wp_handgun, pt_police など。
使い方: python3 tools/build-fps-assets.py
"""
import base64, json, pathlib, re, sys

root = pathlib.Path(__file__).resolve().parent.parent
mime = {'.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.webp': 'image/webp'}
assets = {}
for f in sorted((root / 'fps_assets').iterdir()):
    if f.suffix.lower() in mime:
        assets[f.stem] = f'data:{mime[f.suffix.lower()]};base64,' + base64.b64encode(f.read_bytes()).decode()
path = root / 'index.html'
s = path.read_bytes().decode('utf-8')
blob = json.dumps(assets, separators=(',', ':'))
s, n = re.subn(r'/\*FPS_ASSETS\*/.*?/\*END_FPS_ASSETS\*/', lambda m: '/*FPS_ASSETS*/' + blob + '/*END_FPS_ASSETS*/', s, flags=re.S)
if n != 1:
    sys.exit('index.html に /*FPS_ASSETS*/ が見つかりません')
path.write_bytes(s.encode('utf-8'))
print(f'{len(assets)} 枚の絵を書き込みました: ' + ', '.join(assets))
