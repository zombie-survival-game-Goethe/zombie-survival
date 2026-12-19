# ZOMBIE SURVIVAL 100（Unity版・PC向け）

ブラウザ版のルールをそのまま Unity に移し、一人称視点（狙って撃つ）で遊べるようにしたものです。
ブラウザ版（main ブランチ）はそのまま残しています。

## 動かし方（はじめの1回だけ）

1. **Unity Hub** を入れる（https://unity.com/download ）。
2. Unity Hub の「Installs」から **Unity 6（6000.0 LTS 以降）** を入れる。
   追加モジュールは「Windows Build Support (IL2CPP)」があれば十分です（あとからでも入れられます）。
3. Unity Hub の「New project」で、テンプレート **Universal 2D** を選んで新しいプロジェクトを作る。
   名前は `ZombieSurvival100` など好きなもので大丈夫です。
4. この中の **`Assets/ZombieSurvival`** フォルダを、作ったプロジェクトの `Assets` フォルダに丸ごとコピーする
   （Unity の画面下の Project 欄にドラッグ＆ドロップでもOK）。
5. 上の ▶（Play）ボタンを押す → タイトル画面が出れば成功です。

シーンに何かを置く必要はありません。Play を押すと自動でゲームが組み立てられます。

## 操作

| やること | 操作 |
|---|---|
| 先へ進む・逃げる・拾うなど | 画面下のボタン |
| 銃で撃つ | 武器のボタン → 照準が勝手に動くので、**頭（ボスは顔）に重なった瞬間**に「撃つ！」／スペースキー／画面クリック |
| アイテムを動かす | カバンのアイテムをクリックで選ぶ → 空いたマスをクリック |
| 使う・回す・捨てる・売る | アイテムを選ぶと、カバンの下にボタンが出る |

命中した場所で威力が変わります：ど真ん中（CRITICAL）3倍 ／ 頭 2倍 ／ 胴体 1倍 ／ 外れ＝弾だけ減って反撃を受ける。
ロケットランチャーは狙わなくても当たります。

## 絵・音の差し替え

`Assets/ZombieSurvival/Resources/Art/` の中に、プロンプト集と同じ名前の画像を入れると自動で使われます。

| フォルダ | 中身 | 名前 |
|---|---|---|
| Backgrounds | ステージの背景（今は仮の絵） | bg_01_farm 〜 bg_10_extraction, bg_shelter |
| Enemies | 正面向きの敵（背景透明PNG） | en_zombie, en_runner, en_spreader, en_brute, en_mutant, en_riot, en_titan, en_horde, en_boss |
| Weapons | 右下に構える武器 | wp_handgun, wp_shotgun, wp_rocket, wp_fists |
| Portraits | タイトルの職業カードの顔 | pt_police, pt_doctor, pt_civilian |

- 敵・武器の絵がまだ無い間は、ブラウザ版のドット絵を大きくして代わりに出します。
- 敵の当たり判定は、絵の「透明でない部分」に合わせて自動で決まります。
- マゼンタ（#FF00FF）背景で作った絵は、透明にしてから入れてください。
- 効果音は `Resources/Audio/` に shoot, hit, kill, item, alarm, heal, death, clear の名前で入れると差し替わります。

数値（敵の体力・アイテムの値段など）は `Resources/Data/gamedata.json` にまとまっています。

## Steam 向けに書き出す

File → Build Profiles → Windows を選んで Build。できた .exe のフォルダがそのまま配布物になります。
Steam に出すには、このあと Steamworks（ストアページ・実績など）の準備が別に必要です。

## フォルダの中身

```
Assets/ZombieSurvival/
  Scripts/Core/    ゲームのルール（Unity に頼らない C#。ブラウザ版から移したもの）
    GameData.cs        データの読み込み
    GameState.cs       1プレイの状態（体力・カバンなど）
    GameEngine.cs      探索・戦闘・カバン・拠点ショップ・ボス戦
    GameEngine.Events.cs  ステージイベント・ハプニング
    Aim.cs             狙って撃つ計算（当たり判定・照準の動き）
    MiniJson.cs        JSON の読み込み
  Scripts/Unity/   画面（Unity の部品で、コードから組み立てる）
    GameBootstrap.cs   Play で自動起動
    GameController.cs  画面の組み立て・ボタン
    FpsView.cs         一人称視点の画面
    BagView.cs         カバン
    Sfx.cs             効果音
    UIKit.cs           画面部品の道具
  Scripts/Editor/PixelArtImporter.cs  画像をドット絵向けの設定で読み込む
  Resources/       データ・フォント（DotGothic16, OFL）・絵
```

## まだブラウザ版から移していないもの

- 拠点の保管庫（アイテムを預ける）
- 多言語（英語・中国語）／セーブと続きから
- 設定画面（音量・フルスクリーン切り替え）
- 撃破時の細かい演出（ブラウザ版のパーティクルなど）

## 制作

キリュウ ／ 森本翼
