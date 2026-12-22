// ゲーム全体のまとめ役：画面を組み立て、ボタンが押されたらゲームのルール（GameEngine）を動かす
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public class GameController : MonoBehaviour
    {
        public GameEngine Engine { get; private set; }
        public Aimer Aimer { get; private set; }
        GameData data;
        readonly System.Random aimRng = new System.Random();

        RectTransform root, titleScreen, gameScreen, resultScreen, actions;
        // エンディング（クリア時）：文章が1行ずつ浮かび上がる
        RectTransform endingScreen, endingButtons;
        readonly System.Collections.Generic.List<Text> endingLines = new System.Collections.Generic.List<Text>();
        float endingStart = -1;
        const float EndingFirst = 0.6f, EndingStep = 2.2f, EndingFade = 1f;
        FpsView view;
        BagView bag;
        BagView storage;                          // セーフルームのストレージ
        FxLayer fx;                               // 演出
        int shelterTab;                           // セーフルーム：0 = ショップ、1 = ストレージ
        Button shopTab, storageTab;
        float walkUntil = -1; Action afterWalk;   // 「先へ進む」を押してから歩いている間
        int prevHp, prevInf, prevHun, prevGold, prevStall; bool prevLock, statsReady;
        float itemShownAt = -9; int prevFound; float lastCueAt = -9;
        Image dim;                                // カバンを開いた時の暗い幕
        RectTransform itemBox; Text itemTitle, itemName, itemDesc, itemSize; RawImage itemIcon; Button takeBtn, dropBtn, skipAllBtn;
        string itemKey;
        Sfx sfx;
        Text phaseText, goldText, statText, logText, toastText, resultTitle, resultBody;
        RectTransform hpFill, hungerFill, infFill;
        Text hpText, hungerText, infText;
        float toastUntil, resultAt = -1;
        string actionsKey;

        // ===== 起動 =====
        public void Init(GameData d)
        {
            data = d;
            Engine = new GameEngine(d);
            HookEngine();
            HookCues();
            sfx = gameObject.AddComponent<Sfx>();
            BuildCanvas();
            BuildTitle();
            BuildGame();
            BuildResult();
            ShowTitle();
        }

        void HookEngine()
        {
            Engine.Fx += f =>
            {
                view?.OnFx(f); sfx?.Play(f);
                if (f == GameFx.Death || f == GameFx.Clear) resultAt = Time.time + (f == GameFx.Death ? 2.4f : 1.2f);
                if (fx == null) return;
                if (f == GameFx.Alarm)
                {
                    if (Engine.S.Status == Status.Encounter)
                    {
                        string t = Engine.S.CurrentEnemy?.Type;
                        bool strong = t == "brute" || t == "titan" || t == "horde" || t == "mutant";
                        fx.EnemyIntro(strong); view.Jolt(strong ? 16 : 10);
                    }
                    else if (Time.time - lastCueAt > 0.05f) { fx.Warning(); view.Jolt(6); }   // イベント：警告灯（専用の演出がある時は出さない）
                }
                else if (f == GameFx.BossIntro) { fx.BossIntro(); view.Jolt(22); }
                else if (f == GameFx.Heal) fx.Heal();
            };
        }

        // ハプニングの専用演出（ガス爆発・薬品・罠・警報など）
        void HookCues()
        {
            Engine.Cue += PlayCue;
        }

        public void PlayCue(string k)
        {
            {
                lastCueAt = Time.time;
                if (fx == null) return;
                fx.Happening(k);
                switch (k)
                {
                    case "explosion": view.Jolt(34, 0.7f); break;
                    case "trap": view.Jolt(18, 0.3f); break;
                    case "slash": view.Jolt(12, 0.25f); break;
                    case "quake": view.Jolt(20, 2.2f); break;
                    case "shutter": view.Jolt(10, 0.3f); break;
                    case "glass": view.Jolt(5, 0.2f); break;
                    case "chem": case "chem_masked": view.Jolt(14, 0.4f); break;
                    case "rustle": view.Jolt(6, 1.2f); break;
                }
            }
        }
        // テスト用（Unity のメニュー「ZombieSurvival > テスト」から呼ぶ）
        public void DebugShelter() { Aimer = null; walkUntil = -1; afterWalk = null; Engine.DebugJumpToShelter(); AfterAction(); }
        public void DebugGive(string id) { if (!Engine.AddItem(id)) Toast("カバンに空きがない"); AfterAction(); }
        public void DebugNextCue() { var k = DebugCues[debugCue++ % DebugCues.Length]; PlayCue(k); Toast("演出テスト：" + k); }

        static readonly string[] DebugCues = { "explosion", "chem", "chem_masked", "trap", "slash", "siren", "glass", "shutter", "pry", "rustle", "scream", "quake" };
        int debugCue;

        void BuildCanvas()
        {
            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 画面の比率が違っても全体が入るように

            var backdrop = UIKit.Panel(cgo.transform, "Backdrop", UIKit.Bg, false);
            UIKit.Fill(backdrop.rectTransform);
            root = UIKit.Rect("Root", cgo.transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(1920, 1080);
        }

        // ===== タイトル画面 =====
        void BuildTitle()
        {
            titleScreen = UIKit.Fill(UIKit.Rect("Title", root));
            var bgTex = UIKit.Tex("Walk/bg_10_extraction") ?? UIKit.Tex("Backgrounds/bg_10_extraction") ?? UIKit.Tex("Side/9");
            if (bgTex != null) { var p = UIKit.Picture(titleScreen, bgTex); UIKit.Fill(p.rectTransform); p.color = new Color(0.45f, 0.4f, 0.5f); }

            var t = UIKit.Shadow(UIKit.Label(titleScreen, "ZOMBIE SURVIVAL 100", 110, UIKit.Hex("#ef4444"), TextAnchor.MiddleCenter));
            UIKit.Place(t.rectTransform, 0, 110, 1920, 150);
            var sub = UIKit.Shadow(UIKit.Label(titleScreen, "100フェーズを生き延びて、脱出せよ。", 34, UIKit.TextMain, TextAnchor.MiddleCenter));
            UIKit.Place(sub.rectTransform, 0, 260, 1920, 50);
            var pick = UIKit.Shadow(UIKit.Label(titleScreen, "職業を選んで出撃", 30, UIKit.Yellow, TextAnchor.MiddleCenter));
            UIKit.Place(pick.rectTransform, 0, 380, 1920, 44);

            float w = 520, gap = 40, x0 = (1920 - (w * 3 + gap * 2)) / 2;
            for (int i = 0; i < data.Classes.Count && i < 3; i++)
            {
                var c = data.Classes[i];
                var card = UIKit.Panel(titleScreen, c.Id, new Color(0.08f, 0.05f, 0.12f, 0.92f));
                UIKit.Place(card.rectTransform, x0 + i * (w + gap), 440, w, 380);
                var portrait = UIKit.Tex("Portraits/pt_" + c.Id);
                if (portrait != null) { var p = UIKit.Picture(card.transform, portrait); UIKit.Place(p.rectTransform, (w - 160) / 2, 18, 160, 160); }
                var name = UIKit.Label(card.transform, c.Name, 40, Color.white, TextAnchor.MiddleCenter);
                UIKit.Place(name.rectTransform, 0, portrait != null ? 180 : 30, w, 56);
                var desc = UIKit.Label(card.transform, UIKit.Plain(c.Desc) + $"\n<color=#94a3b8>カバン {c.Cols}×{c.Rows}マス</color>", 24, UIKit.TextSub, TextAnchor.UpperCenter);
                UIKit.Place(desc.rectTransform, 24, portrait != null ? 240 : 100, w - 48, 120);
                var id = c.Id;
                var b = UIKit.Button(card.transform, "この職業で出撃", UIKit.Red, () => StartRun(id), 28);
                UIKit.Place(b.GetComponent<RectTransform>(), 40, 380 - 80, w - 80, 60);
            }

            var credit = UIKit.Label(titleScreen, "制作：キリュウ ／ 森本翼", 22, UIKit.TextSub, TextAnchor.MiddleLeft);
            UIKit.Place(credit.rectTransform, 40, 1020, 800, 40);
            var quit = UIKit.Button(titleScreen, "ゲームを終了", UIKit.Slate, Application.Quit, 22);
            UIKit.Place(quit.GetComponent<RectTransform>(), 1920 - 260, 1010, 220, 52);
        }

        // ===== ゲーム画面 =====
        // ===== ゲーム画面：一人称の画面いっぱいに、情報（HUD）を重ねる =====
        RectTransform bagRoot;
        bool bagOpen;
        RawImage weaponIcon, blood;
        Text ammoText, enemyText, stageText;

        static Image HudPanel(Transform parent, string name, float x, float y, float w, float h)
        {
            var p = UIKit.Panel(parent, name, new Color(0.03f, 0.03f, 0.05f, 0.72f));
            UIKit.Place(p.rectTransform, x, y, w, h);
            var o = p.GetComponent<Outline>(); o.effectColor = new Color(0.8f, 0.8f, 0.85f, 0.55f); o.effectDistance = new Vector2(2, -2);
            return p;
        }

        // アイコン（Art/UI の画像。無い時は文字で代わりに出す）
        static void Icon(Transform parent, string key, string fallback, float x, float y, float size, Color col)
        {
            var tex = UIKit.Tex("UI/" + key);
            if (tex != null) { var r = UIKit.Picture(parent, tex, key); UIKit.Place(r.rectTransform, x, y, size, size); }
            else { var t = UIKit.Label(parent, fallback, (int)(size * 0.7f), col, TextAnchor.MiddleCenter); UIKit.Place(t.rectTransform, x, y, size, size); }
        }

        static void Bar(Transform parent, float x, float y, float w, float h, Color col, out RectTransform fill)
        {
            var bg = UIKit.Panel(parent, "Bar", new Color(0.12f, 0.12f, 0.14f, 0.9f), false);
            UIKit.Place(bg.rectTransform, x, y, w, h);
            var f = UIKit.Panel(bg.transform, "Fill", col, false);
            fill = f.rectTransform; fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        void BuildGame()
        {
            gameScreen = UIKit.Fill(UIKit.Rect("Game", root));
            gameScreen.gameObject.AddComponent<RectMask2D>();

            // 一人称の画面（480×320 を4倍。上下を少しはみ出させて 16:9 の画面いっぱいに）
            view = FpsView.Create(gameScreen, this, 0, -100, 1920, 1280);

            // 画面のふちの血しぶき（体力が減るほど濃くなる）
            blood = UIKit.Picture(gameScreen, UIKit.Tex("UI/blood_frame"), "Blood");
            UIKit.Fill(blood.rectTransform);
            blood.raycastTarget = false;
            // 演出（暗転・「！」・光・ガス・鉄格子など）は景色の上、情報（HUD）の下
            fx = FxLayer.Create(gameScreen);

            // 左上：HP（10コマ）・汚染・空腹
            var st = HudPanel(gameScreen, "Status", 24, 24, 470, 170);
            // HP：汚染・空腹と同じ並び（アイコン・名前・右に数字・下にバー）
            Icon(st.transform, "icon_hp", "HP", 16, 16, 40, UIKit.Hex("#f87171"));
            var hpLabel = UIKit.Shadow(UIKit.Label(st.transform, "HP", 28, Color.white, TextAnchor.MiddleLeft));
            UIKit.Place(hpLabel.rectTransform, 64, 12, 90, 40);
            hpText = UIKit.Shadow(UIKit.Label(st.transform, "", 28, UIKit.Hex("#f87171"), TextAnchor.MiddleRight));
            UIKit.Place(hpText.rectTransform, 250, 8, 200, 34);
            Bar(st.transform, 160, 42, 290, 10, UIKit.Hex("#dc2626"), out hpFill);
            Icon(st.transform, "icon_bio", "汚", 16, 66, 40, UIKit.Hex("#4ade80"));
            var inf = UIKit.Shadow(UIKit.Label(st.transform, "汚染", 28, Color.white, TextAnchor.MiddleLeft));
            UIKit.Place(inf.rectTransform, 64, 62, 90, 40);
            infText = UIKit.Shadow(UIKit.Label(st.transform, "", 28, UIKit.Hex("#4ade80"), TextAnchor.MiddleRight));
            UIKit.Place(infText.rectTransform, 330, 58, 120, 34);
            Bar(st.transform, 160, 92, 290, 10, UIKit.Hex("#22c55e"), out infFill);
            Icon(st.transform, "icon_food", "食", 16, 116, 40, UIKit.Hex("#facc15"));
            var hun = UIKit.Shadow(UIKit.Label(st.transform, "空腹", 28, Color.white, TextAnchor.MiddleLeft));
            UIKit.Place(hun.rectTransform, 64, 112, 90, 40);
            hungerText = UIKit.Shadow(UIKit.Label(st.transform, "", 28, UIKit.Hex("#facc15"), TextAnchor.MiddleRight));
            UIKit.Place(hungerText.rectTransform, 330, 108, 120, 34);
            Bar(st.transform, 160, 142, 290, 10, UIKit.Hex("#eab308"), out hungerFill);

            // カバンを開くボタン（Tab キーでも）
            var bagBtn = UIKit.Button(gameScreen, "カバン [Tab]", new Color(0.03f, 0.03f, 0.05f, 0.8f), ToggleBag, 22);
            UIKit.Place(bagBtn.GetComponent<RectTransform>(), 24, 206, 200, 46);

            // 上の真ん中：PHASE 027 / 100 とステージ名
            var ph = HudPanel(gameScreen, "Phase", 760, 24, 400, 64);
            phaseText = UIKit.Shadow(UIKit.Label(ph.transform, "", 36, Color.white, TextAnchor.MiddleCenter));
            UIKit.Fill(phaseText.rectTransform);
            stageText = UIKit.Shadow(UIKit.Label(gameScreen, "", 24, UIKit.TextMain, TextAnchor.UpperCenter));
            UIKit.Place(stageText.rectTransform, 560, 96, 800, 34);
            enemyText = UIKit.Shadow(UIKit.Label(gameScreen, "", 30, Color.white, TextAnchor.UpperCenter));
            UIKit.Place(enemyText.rectTransform, 460, 136, 1000, 90);

            // 右上：お金
            var money = HudPanel(gameScreen, "Money", 1556, 24, 340, 64);
            Icon(money.transform, "icon_coin", "G", 18, 10, 44, UIKit.Yellow);
            goldText = UIKit.Shadow(UIKit.Label(money.transform, "", 38, UIKit.Yellow, TextAnchor.MiddleRight));
            UIKit.Place(goldText.rectTransform, 70, 0, 252, 64);

            // 右下：武器と弾
            var wp = HudPanel(gameScreen, "Weapon", 1556, 960, 340, 92);
            weaponIcon = UIKit.Picture(wp.transform, null, "WeaponIcon");
            UIKit.Place(weaponIcon.rectTransform, 16, 10, 120, 72);
            ammoText = UIKit.Shadow(UIKit.Label(wp.transform, "", 44, Color.white, TextAnchor.MiddleRight));
            UIKit.Place(ammoText.rectTransform, 140, 0, 184, 92);

            // 下の真ん中：行動ボタン
            actions = UIKit.Place(UIKit.Rect("Actions", gameScreen), 540, 952, 1000, 104);
            var grid = actions.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(244, 48); grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.LowerCenter;

            statText = UIKit.Shadow(UIKit.Label(gameScreen, "", 20, UIKit.TextMain, TextAnchor.LowerCenter));
            UIKit.Place(statText.rectTransform, 540, 912, 1000, 34);

            // 左下：ログ（半透明）
            var logPanel = UIKit.Panel(gameScreen, "Log", new Color(0, 0, 0, 0.45f), false);
            UIKit.Place(logPanel.rectTransform, 24, 812, 500, 244);
            logText = UIKit.Label(logPanel.transform, "", 18, UIKit.TextMain, TextAnchor.LowerLeft);
            UIKit.Fill(logText.rectTransform, 10);

            // カバン：開くと左に出て、ほかの画面は暗くなる（暗いところを押すと閉じる）
            dim = UIKit.Panel(gameScreen, "Dim", new Color(0, 0, 0, 0.6f), false);
            UIKit.Fill(dim.rectTransform);
            dim.raycastTarget = false; // 暗くするだけ。下のボタンはそのまま押せる
            dim.transform.SetSiblingIndex(blood.transform.GetSiblingIndex() + 1);
            bag = BagView.Create(gameScreen, this, 24, 270, 630, 520);
            bagRoot = bag.GetComponent<RectTransform>();
            bagRoot.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.08f, 0.5f); // 半透明：後ろの景色が透けて見える

            // セーフルームのストレージ（右側）。カバンとの間をドラッグで出し入れ
            storage = BagView.Create(gameScreen, this, 1896 - (BagView.Cell * 5 + 32), 210, BagView.Cell * 5 + 32, 48 + BagView.Cell * 4 + 14 + 160, true);
            storage.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.08f, 0.6f);
            storage.Other = bag; bag.Other = storage;
            // セーフルームの切り替え：ショップ／ストレージ
            shopTab = UIKit.Button(gameScreen, "ショップ", UIKit.Purple, () => { shelterTab = 0; AfterAction(); }, 26);
            UIKit.Place(shopTab.GetComponent<RectTransform>(), 756, 140, 200, 54);
            storageTab = UIKit.Button(gameScreen, "ストレージ", UIKit.Slate, () => { shelterTab = 1; AfterAction(); }, 26);
            UIKit.Place(storageTab.GetComponent<RectTransform>(), 964, 140, 200, 54);

            // 見つけたアイテム：真ん中の箱で「取る／捨てる」
            var ib = UIKit.Panel(gameScreen, "ItemBox", new Color(0.04f, 0.03f, 0.06f, 0.95f));
            itemBox = UIKit.Place(ib.rectTransform, 670, 200, 620, 560);
            var ibo = ib.GetComponent<Outline>(); ibo.effectColor = new Color(0.4f, 0.85f, 0.5f, 0.9f); ibo.effectDistance = new Vector2(3, -3);
            itemTitle = UIKit.Shadow(UIKit.Label(itemBox, "", 30, UIKit.Hex("#86efac"), TextAnchor.MiddleCenter));
            UIKit.Place(itemTitle.rectTransform, 0, 12, 620, 44);
            itemIcon = UIKit.Picture(itemBox, null, "Icon");
            itemIcon.rectTransform.anchorMin = itemIcon.rectTransform.anchorMax = new Vector2(0.5f, 1); itemIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            itemIcon.rectTransform.anchoredPosition = new Vector2(0, -145);
            itemName = UIKit.Shadow(UIKit.Label(itemBox, "", 34, UIKit.Yellow, TextAnchor.MiddleCenter));
            UIKit.Place(itemName.rectTransform, 0, 232, 620, 46);
            itemDesc = UIKit.Label(itemBox, "", 22, UIKit.TextMain, TextAnchor.UpperCenter);
            UIKit.Place(itemDesc.rectTransform, 30, 282, 560, 100);   // 説明は3行まで入る
            itemSize = UIKit.Label(itemBox, "", 22, UIKit.TextSub, TextAnchor.MiddleCenter);
            UIKit.Place(itemSize.rectTransform, 0, 386, 620, 32);     // 大きさは別の行に
            takeBtn = UIKit.Button(itemBox, "取る", UIKit.Green, () => { if (!Engine.TakeFoundItem()) bagOpen = true; AfterAction(); }, 28);
            UIKit.Place(takeBtn.GetComponent<RectTransform>(), 50, 432, 250, 58);
            dropBtn = UIKit.Button(itemBox, "捨てる", UIKit.Slate, () => { Engine.DiscardFoundItem(); AfterAction(); }, 28);
            UIKit.Place(dropBtn.GetComponent<RectTransform>(), 320, 432, 250, 58);
            skipAllBtn = UIKit.Button(itemBox, "", new Color(0.2f, 0.2f, 0.25f, 1), () => { Engine.SkipFoundItems(); AfterAction(); }, 18);
            UIKit.Place(skipAllBtn.GetComponent<RectTransform>(), 200, 506, 220, 36);

            toastText = UIKit.Shadow(UIKit.Label(gameScreen, "", 34, Color.white, TextAnchor.MiddleCenter));
            UIKit.Place(toastText.rectTransform, 460, 820, 1000, 60);
        }

        void ToggleBag() { bagOpen = !bagOpen; }

        // ===== 結果画面 =====
        void BuildResult()
        {
            resultScreen = UIKit.Fill(UIKit.Rect("Result", root));
            var dim = UIKit.Panel(resultScreen, "Dim", new Color(0, 0, 0, 0.72f), false);
            UIKit.Fill(dim.rectTransform);
            resultTitle = UIKit.Shadow(UIKit.Label(resultScreen, "", 120, UIKit.Hex("#ef4444"), TextAnchor.MiddleCenter));
            UIKit.Place(resultTitle.rectTransform, 0, 220, 1920, 160);
            resultBody = UIKit.Label(resultScreen, "", 32, UIKit.TextMain, TextAnchor.UpperCenter);
            UIKit.Place(resultBody.rectTransform, 360, 420, 1200, 300);
            var again = UIKit.Button(resultScreen, "同じ職業でもう一度", UIKit.Red, () => StartRun(Engine.S.Class.Id), 30);
            UIKit.Place(again.GetComponent<RectTransform>(), 560, 760, 380, 72);
            var title = UIKit.Button(resultScreen, "タイトルへ", UIKit.Slate, ShowTitle, 30);
            UIKit.Place(title.GetComponent<RectTransform>(), 980, 760, 380, 72);

            // エンディング画面（真っ黒な画面に、文章が1行ずつ浮かび上がる）
            endingScreen = UIKit.Fill(UIKit.Rect("Ending", root));
            var bg = UIKit.Panel(endingScreen, "Black", UIKit.Hex("#020617"), false);
            UIKit.Fill(bg.rectTransform);
            bg.gameObject.AddComponent<Button>().onClick.AddListener(SkipEnding);   // クリックで最後まで表示
            endingButtons = UIKit.Rect("EndingButtons", endingScreen);
            UIKit.Place(endingButtons, 660, 900, 600, 150);
            var eb1 = UIKit.Button(endingButtons, "タイトル画面へ戻る", UIKit.Purple, ShowTitle, 28);
            UIKit.Place(eb1.GetComponent<RectTransform>(), 0, 0, 600, 64);
            var eb2 = UIKit.Button(endingButtons, "ゲーム画面に戻ってログを見る", UIKit.Slate, () => endingScreen.gameObject.SetActive(false), 22);
            UIKit.Place(eb2.GetComponent<RectTransform>(), 60, 80, 480, 52);
            endingScreen.gameObject.SetActive(false);
        }

        // ブラウザ版と同じエンディングの文章（職業ごとに1行だけ変わる）
        public void ShowEnding()
        {
            var S = Engine.S;
            foreach (var t in endingLines) Destroy(t.gameObject);
            endingLines.Clear();
            data.EndingClassLine.TryGetValue(S.Class.Id, out var classLine);
            var lines = new System.Collections.Generic.List<(string text, int size, Color color, float height)>
            {
                ("極変異体ホルゼインを倒し、救助のヘリで、あなたは燃える街をあとにした。", 34, UIKit.TextMain, 70),
                ("たどり着いた避難所で、ずっと探していた家族の顔を見つけた。\n名前を呼ぶより先に駆け寄って、ただ抱きしめ合った。", 34, UIKit.TextMain, 116),
                ("避難所では、生き残った人たちがお互いに協力しながら暮らしている。\n食料を分け合い、けが人を手当てし、交代で夜を見張る。", 34, UIKit.TextMain, 116),
            };
            if (!string.IsNullOrEmpty(classLine)) lines.Add((classLine, 34, UIKit.TextMain, 70));
            lines.Add(("ゾンビのいない朝が、いつかまた来ると信じて。\nあの何でもない毎日に戻れる日を、家族と一緒に祈りながら――", 34, UIKit.TextMain, 116));
            lines.Add(("THE END", 110, UIKit.Hex("#d8b4fe"), 170));
            lines.Add(($"生還おめでとう！　職業：{S.Class.Name} ／ 所持金 {S.Gold}G", 24, UIKit.Hex("#94a3b8"), 50));
            float total = 0; foreach (var l in lines) total += l.height + 22;
            float y = Mathf.Max(40, (880 - total) / 2);
            foreach (var l in lines)
            {
                var t = UIKit.Label(endingScreen, l.text, l.size, l.color, TextAnchor.MiddleCenter, "EndingLine");
                UIKit.Place(t.rectTransform, 160, y, 1600, l.height);
                if (l.text == "THE END") { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.66f, 0.33f, 0.97f, 0.8f); o.effectDistance = new Vector2(4, -4); }
                t.raycastTarget = false;
                t.color = new Color(l.color.r, l.color.g, l.color.b, 0);
                endingLines.Add(t);
                y += l.height + 22;
            }
            endingButtons.SetAsLastSibling();
            endingButtons.gameObject.SetActive(false);
            endingStart = Time.time;
            endingScreen.gameObject.SetActive(true);
        }

        void SkipEnding() { if (endingStart > 0) endingStart = Time.time - (EndingFirst + endingLines.Count * EndingStep); }

        // 1行ずつ浮かび上がらせる（毎フレーム）
        void UpdateEnding()
        {
            if (endingStart < 0 || !endingScreen.gameObject.activeSelf) return;
            float t = Time.time - endingStart;
            for (int i = 0; i < endingLines.Count; i++)
            {
                var c = endingLines[i].color;
                c.a = Mathf.Clamp01((t - EndingFirst - i * EndingStep) / EndingFade);
                endingLines[i].color = c;
            }
            endingButtons.gameObject.SetActive(t >= EndingFirst + endingLines.Count * EndingStep);
        }

        // ===== 画面の切り替え =====
        void ShowTitle()
        {
            titleScreen.gameObject.SetActive(true);
            gameScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
            if (endingScreen != null) endingScreen.gameObject.SetActive(false);
            endingStart = -1;
            Engine.S.Status = Status.Title;
        }

        void StartRun(string classId)
        {
            Aimer = null; resultAt = -1; walkUntil = -1; afterWalk = null; shelterTab = 0; statsReady = false; prevFound = 0;
            Engine.StartGame(classId);
            view.ResetRun();
            bag.Deselect();
            titleScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
            endingScreen.gameObject.SetActive(false); endingStart = -1;
            gameScreen.gameObject.SetActive(true);
            AfterAction();
        }

        public void AfterAction() { actionsKey = null; }

        public void Toast(string msg) { toastText.text = msg; toastUntil = Time.time + 1.6f; }

        // ===== 毎フレーム =====
        void Update()
        {
            if (Engine == null || Engine.S.Status == Status.Title) return;
            var S = Engine.S;
            if (KeyEsc()) { Aimer = null; resultAt = -1; ShowTitle(); return; } // Esc でタイトルへ（全画面でもやめられる）
#if UNITY_EDITOR
            if (KeyF10()) { var k = DebugCues[debugCue++ % DebugCues.Length]; PlayCue(k); Toast("演出テスト：" + k); } // テスト用：演出を順番に
            if (KeyFn(8)) ShowEnding(); // テスト用：エンディングを表示
            if (KeyF9()) { Aimer = null; walkUntil = -1; afterWalk = null; Engine.DebugJumpToShelter(); AfterAction(); } // テスト用：次のセーフルームへ
#endif

            // 照準を動かす。スペースキーで撃つ
            if (Aimer != null)
            {
                bool valid = (S.Status == Status.Encounter && !Aimer.BossMode) || (S.Status == Status.Boss && Aimer.BossMode);
                if (!valid) Aimer = null;
                else
                {
                    Aimer.Update(Time.deltaTime, view.BodyBox, Engine.AimSpeed, data.AimNearHead);
                    if (FirePressed()) FireAim();
                }
            }

            // 歩き終わったら、そこで何かが起きる
            if (walkUntil > 0 && Time.time >= walkUntil)
            {
                walkUntil = -1; var next = afterWalk; afterWalk = null;
                next?.Invoke();
                AfterAction();
            }

            UpdateHud();
            StatEffects();
            string key = S.Status + "|" + S.Phase + "|" + S.Log.Count + "|" + (Aimer != null) + "|" + (walkUntil > 0) + "|" + shelterTab + "|" + S.Gold + "|" + S.Bag.Count + "|" + S.Storage.Count + "|" + S.AmmoCount + "|" + S.FoundItems.Count;
            if (key != actionsKey) { actionsKey = key; BuildActions(); UpdateLog(); }

            toastText.enabled = Time.time < toastUntil;
            if (resultAt > 0 && Time.time >= resultAt) { resultAt = -1; if (S.Status == Status.Clear) ShowEnding(); else ShowResult(); }
            UpdateEnding();
        }

        // 「先へ進む」：前へ歩いてから、次のフェーズの出来事を起こす
        void WalkThen(Action next)
        {
            if (walkUntil > 0) return;
            view.StartWalk(FpsView.WalkTime);
            walkUntil = Time.time + FpsView.WalkTime;
            afterWalk = next;
        }

        // 数値が変わったら、その横に「-20」などを浮かべる。お金はコイン、汚染はガス、閉じ込めは鉄格子
        void StatEffects()
        {
            var S = Engine.S;
            if (!statsReady) { prevHp = S.Hp; prevInf = S.Infection; prevHun = S.Hunger; prevGold = S.Gold; prevStall = S.StallPhases; prevLock = Engine.IsLockedDown; statsReady = true; return; }
            if (S.Hp != prevHp) fx.Float(new Vector2(560, 46), (S.Hp > prevHp ? "+" : "") + (S.Hp - prevHp), S.Hp > prevHp ? UIKit.Hex("#86efac") : UIKit.Hex("#f87171"));
            if (S.Infection != prevInf)
            {
                fx.Float(new Vector2(560, 96), (S.Infection > prevInf ? "+" : "") + (S.Infection - prevInf) + "%", S.Infection > prevInf ? UIKit.Hex("#4ade80") : UIKit.Hex("#e2e8f0"));
                if (S.Infection - prevInf >= 5 && S.Status != Status.Encounter) fx.Gas();
            }
            if (S.Hunger != prevHun && Math.Abs(S.Hunger - prevHun) != 5) // 毎フェーズの -5 は出さない（食べた・減った時だけ）
                fx.Float(new Vector2(560, 146), (S.Hunger > prevHun ? "+" : "") + (S.Hunger - prevHun), S.Hunger > prevHun ? UIKit.Hex("#fde68a") : UIKit.Hex("#fb923c"));
            if (S.Gold != prevGold)
            {
                fx.Float(new Vector2(1726, 112), (S.Gold > prevGold ? "+" : "") + (S.Gold - prevGold) + "G", S.Gold > prevGold ? UIKit.Yellow : UIKit.Hex("#cbd5e1"));
                if (S.Gold > prevGold && S.Status != Status.Shelter) fx.Coins((S.Gold - prevGold) / 15, new Vector2(1600, 56));
            }
            if (S.StallPhases > prevStall || (Engine.IsLockedDown && !prevLock)) { fx.Locked(); view.Jolt(8); }
            prevHp = S.Hp; prevInf = S.Infection; prevHun = S.Hunger; prevGold = S.Gold; prevStall = S.StallPhases; prevLock = Engine.IsLockedDown;
        }

        static bool FirePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Space);
#endif
        }

        void UpdateHud()
        {
            var S = Engine.S;
            var stage = data.Stages[S.StageIndex];
            int ph = S.Status == Status.Shelter ? S.Phase - 1 : Math.Min(S.Phase, 100);
            phaseText.text = $"PHASE <color=#ef4444>{ph:000}</color> / 100";
            stageText.text = S.Status == Status.Shelter ? "セーフルーム" : stage.Name;
            hpText.text = $"{S.Hp}/{S.MaxHp}";
            hpFill.anchorMax = new Vector2(Mathf.Clamp01(S.Hp / (float)S.MaxHp), 1);
            hpFill.GetComponent<Image>().color = S.Hp > 30 ? UIKit.Hex("#dc2626") : UIKit.Hex("#f43f5e"); // 少ない時は明るく
            infText.text = $"{S.Infection}%";
            infFill.anchorMax = new Vector2(Mathf.Clamp01(S.Infection / 100f), 1);
            hungerText.text = $"{Mathf.RoundToInt(100f * S.Hunger / S.MaxHunger)}%";
            hungerFill.anchorMax = new Vector2(Mathf.Clamp01(S.Hunger / (float)S.MaxHunger), 1);
            goldText.text = $"{S.Gold:N0} G";
            enemyText.text = view.TopLine();

            // 右下：今構えている武器と弾の数
            string w = Aimer?.Weapon ?? new[] { "rocket_launcher", "shotgun", "handgun" }.FirstOrDefault(S.Has);
            string ik = w == "handgun" ? "icon_handgun" : w == "shotgun" ? "icon_shotgun" : w == "rocket_launcher" ? "icon_rocket" : "icon_fist";
            var wt = UIKit.Tex("UI/" + ik) ?? (w != null ? UIKit.Tex("Items/" + w) : null);
            weaponIcon.texture = wt; weaponIcon.enabled = wt != null;
            if (wt != null)
            {
                float s = Mathf.Min(120f / wt.width, 72f / wt.height);
                weaponIcon.rectTransform.sizeDelta = new Vector2(wt.width * s, wt.height * s);
            }
            ammoText.text = w == null ? "素手" : w == "rocket_launcher" ? $"×{S.Bag.Count(i => i.Id == w)}" : $"{S.AmmoCount}<size=26> 発</size>";

            // 血しぶき：いつもうっすら、体力が減るほど濃く
            if (blood.texture != null) blood.color = new Color(1, 1, 1, Mathf.Lerp(0.25f, 1f, 1 - S.Hp / (float)S.MaxHp));

            // カバン：開いた時（後ろを暗く）と、お店の時に左に出す
            if (KeyTab()) bagOpen = !bagOpen;
            if (S.Status == Status.Shelter) bagOpen = false;   // お店に着いたら「開きっぱなし」は終わり（お店ではカバンが出る）
            bagRoot.gameObject.SetActive(bagOpen || S.Status == Status.Shelter);
            fx.Focus = S.Status == Status.Choice;        // 選択肢の間はまわりを暗く
            fx.HoldShutter = S.Status == Status.Choice;  // シャッターは選んでいる間は下りたまま
            bool inStorage = S.Status == Status.Shelter && shelterTab == 1;
            storage.gameObject.SetActive(inStorage);
            bag.TransferMode = inStorage; storage.TransferMode = inStorage;
            shopTab.gameObject.SetActive(S.Status == Status.Shelter); storageTab.gameObject.SetActive(S.Status == Status.Shelter);
            shopTab.GetComponent<Image>().color = shelterTab == 0 ? UIKit.Purple : UIKit.Slate;
            storageTab.GetComponent<Image>().color = shelterTab == 1 ? UIKit.Blue : UIKit.Slate;
            dim.gameObject.SetActive(false); // 画面は暗くしない（カバンの箱そのものを半透明に）
            UpdateItemBox();

            var mods = Engine.Mods();
            statText.text = $"回避率 {Mathf.RoundToInt((float)Engine.Evasion * 100)}%   遭遇率 {Mathf.RoundToInt((float)Engine.EncounterRate * 100)}%" +
                            (mods.Notes.Count > 0 ? "   " + UIKit.Plain(string.Join(" / ", mods.Notes)) : "") +
                            (Engine.TrapArmed ? "   トラバサミ設置中" : "") + (Engine.IsLockedDown ? "   ロックダウン中" : "");
        }

        void UpdateItemBox()
        {
            var S = Engine.S;
            bool found = S.Status == Status.ItemFound && S.FoundItems.Count > 0;
            if (found && prevFound == 0)
            {
                // 見つけた瞬間：光と一緒にアイテムが地面から浮かび上がり、そのあと箱が開く
                fx.ItemReveal(UIKit.Tex("Items/" + S.FoundItems[0].Id));
                itemShownAt = Time.time + FxLayer.RiseTime;
            }
            prevFound = found ? S.FoundItems.Count : 0;
            bool show = found && Time.time >= itemShownAt;
            itemBox.gameObject.SetActive(show);
            if (show)
            {
                float k = Mathf.Clamp01((Time.time - itemShownAt) / 0.22f);          // ぽんっと開く
                float e = 1 + 2.2f * Mathf.Pow(k - 1, 3) + 1.2f * Mathf.Pow(k - 1, 2); // 少し行き過ぎて戻る
                itemBox.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, e);
            }
            if (!show) { itemKey = null; return; }
            string key = string.Join(",", S.FoundItems.Select(f => f.Id)) + S.Bag.Count;
            if (key == itemKey) return;
            itemKey = key;
            var f0 = S.FoundItems[0]; var d = data.Items[f0.Id];
            itemTitle.text = S.FoundItems.Count > 1 ? $"アイテムを見つけた！（残り{S.FoundItems.Count}個）" : "アイテムを見つけた！";
            itemName.text = f0.Id == "ammo" && f0.Count > 0 ? $"弾薬 ×{f0.Count}" : d.Name;
            itemDesc.text = UIKit.Plain(d.Desc);
            itemSize.text = $"大きさ {d.W}×{d.H}マス";
            var tex = UIKit.Tex("Items/" + f0.Id);
            itemIcon.texture = tex; itemIcon.enabled = tex != null;
            if (tex != null) { float k = Mathf.Min(260f / tex.width, 150f / tex.height); itemIcon.rectTransform.sizeDelta = new Vector2(tex.width * k, tex.height * k); }
            skipAllBtn.gameObject.SetActive(S.FoundItems.Count > 1);
            skipAllBtn.GetComponentInChildren<Text>().text = $"残り{S.FoundItems.Count}個を全部捨てる";
        }

        static bool KeyEsc()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        static bool KeyFn(int n)
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && n == 8 && k.f8Key.wasPressedThisFrame;
#else
            return n == 8 && Input.GetKeyDown(KeyCode.F8);
#endif
        }

        static bool KeyF10()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f10Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F10);
#endif
        }

        static bool KeyF9()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f9Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F9);
#endif
        }

        static bool KeyTab()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        static void SetBar(RectTransform fill, Text text, string label, int v, int max)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(v / (float)max), 1);
            text.text = $"{label} {v}/{max}";
        }

        void UpdateLog()
        {
            var lines = Engine.S.Log.Skip(Math.Max(0, Engine.S.Log.Count - 8)).Select(e =>
            {
                string col = e.Kind == LogKind.Danger ? "#fca5a5" : e.Kind == LogKind.Success ? "#86efac" : e.Kind == LogKind.Warning ? "#fde68a" : "#cbd5e1";
                return $"<color={col}>{UIKit.Plain(e.Text)}</color>";
            });
            logText.text = string.Join("\n", lines);
        }

        // ===== 行動ボタン =====
        void Add(string label, Color col, Action run, bool enabled = true)
        {
            var b = UIKit.Button(actions, label, col, () => { run(); AfterAction(); }, 22);
            b.interactable = enabled;
        }

        void BuildActions()
        {
            UIKit.Clear(actions);
            var S = Engine.S;
            if (walkUntil > 0) return;   // 歩いている間はボタンなし
            if (Aimer != null)
            {
                Add(Aimer.BossMode ? "撃つ！（顔を狙え）[Space]" : "撃つ！（頭を狙え）[Space]", UIKit.Red, FireAim);
                Toast(Aimer.BossMode ? "照準が顔に重なった瞬間に撃て！（画面クリックでも撃てる）" : "照準が頭に重なった瞬間に撃て！（画面クリックでも撃てる）");
                Add("撃つのをやめる", UIKit.Slate, () => Aimer = null);
                return;
            }
            switch (S.Status)
            {
                case Status.Explore:
                    Add("先へ進む", UIKit.Blue, () => WalkThen(Engine.NextPhase));
                    break;
                case Status.Encounter:
                    {
                        bool any = false;
                        foreach (var w in new[] { "handgun", "shotgun", "rocket_launcher" })
                        {
                            if (!S.Has(w)) continue;
                            any |= Engine.CanUseWeapon(w);
                            string label = data.Weapons[w].Name + (data.Weapons[w].UsesAmmo ? $"（弾{S.AmmoCount}）" : "");
                            var wid = w;
                            Add(label, UIKit.Red, () => ChooseWeapon(wid, false), Engine.CanUseWeapon(w));
                        }
                        if (!any) Add("素手で殴る", UIKit.Hex("#7f1d1d"), () => Engine.Fight("fist"));
                        if (S.Has("flare")) Add("発煙筒で逃げる(100%)", UIKit.Amber, Engine.UseFlare);
                        if (S.Has("extinguisher")) Add("消火器で逃げる(100%)", UIKit.Amber, Engine.UseExtinguisher);
                        Add($"逃げる({Mathf.RoundToInt((float)Engine.FleeChance * 100)}%)", UIKit.Slate, Engine.Flee);
                        break;
                    }
                case Status.ItemFound:
                    break; // 真ん中の箱で選ぶ
                case Status.Choice:
                    for (int i = 0; i < S.Choice.Count; i++)
                    {
                        int idx = i;
                        Add(S.Choice[i].Label, S.Choice[i].Label.Contains("立ち去") || S.Choice[i].Label.Contains("しない") || S.Choice[i].Label.Contains("素通り") || S.Choice[i].Label.Contains("諦め") ? UIKit.Slate : UIKit.Amber,
                            () => Engine.ChooseOption(idx), !S.Choice[i].Disabled);
                    }
                    break;
                case Status.Shelter:
                    if (shelterTab == 1) { Add("出発する", UIKit.Blue, () => WalkThen(Engine.LeaveShelter)); break; } // ストレージを開いている時
                    foreach (var id in Engine.ShopStock)
                    {
                        var iid = id; bool sold = Engine.ShopSold.Contains(id);
                        Add(sold ? $"{data.Items[id].Name}（売り切れ）" : $"買う：{data.Items[id].Name} {Engine.BuyPrice(id)}G", UIKit.Purple, () => Engine.Buy(iid), !sold && S.Gold >= Engine.BuyPrice(id));
                    }
                    Add($"買う：弾薬{data.AmmoPerPickup}発 {Engine.AmmoPackPrice}G", UIKit.Purple, () => Engine.BuyAmmo(), S.Gold >= Engine.AmmoPackPrice);
                    if (!S.BoughtBackpack) Add($"拡張バックパック {data.BackpackPrice}G", UIKit.Purple, () => Engine.BuyBackpack(), S.Gold >= data.BackpackPrice);
                    Add("出発する", UIKit.Blue, () => WalkThen(Engine.LeaveShelter));
                    break;
                case Status.Boss:
                    {
                        bool any = false;
                        foreach (var w in new[] { "handgun", "shotgun", "rocket_launcher" })
                        {
                            if (!S.Has(w)) continue;
                            any |= Engine.CanBossWeapon(w);
                            var wid = w;
                            Add($"{data.Weapons[w].Name}（{data.Boss.WeaponDamage[w]}ダメージ）", UIKit.Red, () => ChooseWeapon(wid, true), Engine.CanBossWeapon(w));
                        }
                        if (S.Has("flare")) Add("発煙筒で回避", UIKit.Amber, () => Engine.BossEvade("flare"));
                        if (S.Has("extinguisher")) Add("消火器で回避", UIKit.Amber, () => Engine.BossEvade("extinguisher"));
                        if (!any && !S.Has("flare") && !S.Has("extinguisher")) Add("攻撃を受ける…", UIKit.Hex("#7f1d1d"), () => Engine.BossAttack("fist"));
                        break;
                    }
            }
        }

        // 武器を選んだら、すぐ照準が動き出す（画面の上で直接ねらう）。ロケットは狙わなくてよいのですぐ撃つ
        void ChooseWeapon(string weapon, bool boss)
        {
            if (!Engine.NeedsAim(weapon))
            {
                if (boss) Engine.BossAttack(weapon, AimZone.Body); else Engine.Fight(weapon, AimZone.Body);
                return;
            }
            Aimer = new Aimer(weapon, boss, aimRng);
        }

        public void FireAim()
        {
            if (Aimer == null) return;
            var a = Aimer; Aimer = null;
            var zone = Aim.Zone(a.X, a.Y, view.BodyBox, a.BossMode);
            view.ShowShot(zone, a.X, a.Y);
            if (a.BossMode) Engine.BossAttack(a.Weapon, zone); else Engine.Fight(a.Weapon, zone);
            AfterAction();
        }

        // ===== 結果 =====
        void ShowResult()
        {
            var S = Engine.S;
            resultScreen.gameObject.SetActive(true);
            if (S.Status == Status.Clear)
            {
                resultTitle.text = "GAME CLEAR!";
                resultTitle.color = UIKit.Yellow;
                data.EndingClassLine.TryGetValue(S.Class.Id, out var line);
                resultBody.text = $"極変異体ホルゼインを倒し、100フェーズを生き延びた！\n\n{line}\n\n所持金 {S.Gold}G";
            }
            else
            {
                resultTitle.text = "GAME OVER";
                resultTitle.color = UIKit.Hex("#ef4444");
                string why = S.Death == DeathCause.Hp ? "ダメージにより死亡した…" : S.Death == DeathCause.Infection ? "体が完全に腐敗し、ゾンビと化した…" : "飢えにより倒れた…";
                resultBody.text = $"{why}\n\n到達：{data.Stages[S.StageIndex].Name}  フェーズ {Math.Min(S.Phase, 100)}/100\n職業：{S.Class.Name}";
            }
        }
    }
}
