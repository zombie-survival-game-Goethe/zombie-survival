# 確認用の道具（Unity には入れない）

- `AutoPlay.cs` … ルール部分（Scripts/Core）だけで 300 回自動プレイし、止まったり壊れたりしないか確かめる
- `AimTest.cs` … 照準と当たり判定の確認
- `UnityStubs.cs` … Unity が無くても画面部分のコードがコンパイルできるか確かめるための「形だけ」の部品
- `extract_sprites.py` … ブラウザ版 index.html に埋め込まれたドット絵を PNG に書き出す

```
cd unity
C=ZombieSurvival100/Assets/ZombieSurvival/Scripts
mcs -out:/tmp/autoplay.exe $C/Core/*.cs tools/AutoPlay.cs && mono /tmp/autoplay.exe ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json
mcs -target:library -out:/tmp/u.dll tools/UnityStubs.cs $C/Core/*.cs $C/Unity/*.cs $C/Editor/*.cs
```
