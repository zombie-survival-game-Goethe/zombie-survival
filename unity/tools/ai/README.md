# ゾンビサバイバル100 を遊ぶAI（シミュレーション用）

ゲームのルール部分（Assets/ZombieSurvival/Scripts/Core）をそのまま使って、AIに何千回も遊ばせるための道具です。

- `Bot.cs`：AI本体。
  - `Bot`：数値で調整できる考え方で、すばやく判断する。
  - `Planner`：先読み。迷う場面（戦闘・ハプニングの選択肢・カバンがいっぱいの時の拾う物・買い物・ボス戦）だけ、ゲームの状態をコピーし、選択肢ごとに32回ずつ15フェーズ先まで試して、一番生き残る方を選ぶ。
    コピーの乱数は振り直すので、本当の未来はのぞかない。
- `Clone.cs`：ゲームの状態（乱数・選択肢の中身まで）を丸ごとコピーする。
- `Run.cs` / `Main.cs`：まとめて遊ばせて、クリア率・平均到達フェーズ・死因を出す。
- `Baseline.cs`：前回の比較用AI。
- `Tune.cs`：Bot の数値を山登りで調整する。
- `Learn.cs`：先読みAIがハプニングでどれを選んだかを記録する（`choice_prefs.tsv`）。

照準ミニゲームの腕前は人間並みに固定しています（頭40%・ど真ん中15%・体35%・外す10%）。

## 動かし方（Linux / mono）
```
D=../../ZombieSurvival100/Assets/ZombieSurvival/Scripts/Core
mcs -optimize -out:ai.exe Main.cs Run.cs Bot.cs Baseline.cs Clone.cs $D/*.cs
mono ai.exe base 300          # 前回のAI
mono ai.exe bot 300           # 調整したAI
mono ai.exe plan 300 9000000 32 15   # 先読みAI（K=32回, 15フェーズ先まで）
```
`Main.cs` の gamedata.json のパスは環境に合わせて直してください。
