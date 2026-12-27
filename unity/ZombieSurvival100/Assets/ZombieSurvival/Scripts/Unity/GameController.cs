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
        int shelterMode;                          // セーフルーム：0 = 部屋、1 = ショップ（自販機）、2 = ストレージ（箱）、3 = 地図
        SafeRoomView safeRoom;
        RectTransform mapPanel;
        // 右下で選ぶ「持っている武器」
        static readonly string[] WeaponOrder = { "crowbar", "handgun", "shotgun", "rocket_launcher" };
        string equipped;
        Button weaponPrev, weaponNext;
        float walkUntil = -1; Action afterWalk;   // 「先へ進む」を押してから歩いている間
        int prevHp, prevInf, prevHun, prevGold, prevStall; bool prevLock, statsReady;
        float itemShownAt = -9; int prevFound; float lastCueAt = -9;
        Image dim;                                // カバンを開いた時の暗い幕
        RectTransform itemBox; Text itemTitle, itemName, itemDesc, itemSize; RawImage itemIcon; Button takeBtn, dropBtn, skipAllBtn;
        string itemKey;
        Sfx sfx;
        Text phaseText, goldText, statText, logText, toastText, resultTitle, resultBody;
        GameObject logRoot, weaponRoot;
        Text questHud;   // セーフルームの部屋では隠す（物をクリックしやすく）
        Button useNowBtn;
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
        // 作業台・新しいアイテムを試すための材料一式（お金も）
        public void DebugKit()
        {
            Engine.S.Gold += 200;
            foreach (var id in new[] { "scrap", "cloth", "bottle", "lighter", "car_battery", "stun_gun", "molotov" }) Engine.AddItem(id);
            Engine.AddItem("scrap", 9); Engine.AddItem("cloth", 4);
            Toast("テスト：鉄屑・布・瓶・ライター・車のバッテリー・スタンガン・火炎瓶・200G"); AfterAction();
        }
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
            // お金の下：受けている依頼
            questHud = UIKit.Shadow(UIKit.Label(gameScreen, "", 22, UIKit.Hex("#fde68a"), TextAnchor.UpperRight));
            UIKit.Place(questHud.rectTransform, 1376, 96, 520, 60);
            questHud.raycastTarget = false;

            // 右下：武器と弾
            var wp = HudPanel(gameScreen, "Weapon", 1556, 960, 340, 92);
            weaponRoot = wp.gameObject;
            weaponIcon = UIKit.Picture(wp.transform, null, "WeaponIcon");
            UIKit.Place(weaponIcon.rectTransform, 54, 10, 112, 72);
            ammoText = UIKit.Shadow(UIKit.Label(wp.transform, "", 44, Color.white, TextAnchor.MiddleRight));
            UIKit.Place(ammoText.rectTransform, 166, 0, 124, 92);
            // 持ち替えの矢印（パネルの左右のはし）
            weaponPrev = ArrowButton(wp.transform, -4, 12, false, () => CycleWeapon(-1));
            weaponNext = ArrowButton(wp.transform, 296, 12, true, () => CycleWeapon(+1));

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
            logRoot = logPanel.gameObject;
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
            // セーフルーム：部屋の物をクリック（位置は背景の絵の中の割合）
            safeRoom = SafeRoomView.Create(view.BgRect, gameScreen);
            safeRoom.transform.SetSiblingIndex(view.transform.GetSiblingIndex() + 1);   // 背景のすぐ上（HUDやボタンより下）
            safeRoom.Add("自動販売機（ショップ）", 0.062f, 0.285f, 0.279f, 0.895f, () => { shelterMode = 1; AfterAction(); }, "vending");
            safeRoom.Add("出発する", DoorArea.xMin, DoorArea.yMin, DoorArea.xMax, DoorArea.yMax, LeaveByDoor, "door");
            safeRoom.Add("作業台", 0.280f, 0.52f, 0.389f, 0.785f, () => { shelterMode = 4; AfterAction(); }, "bench");
            safeRoom.Add("依頼の掲示板", 0.630f, 0.352f, 0.716f, 0.537f, () => { shelterMode = 5; AfterAction(); }, "board");
            safeRoom.Add("地図", 0.776f, 0.213f, 0.944f, 0.545f, () => { shelterMode = 3; AfterAction(); }, "map");
            safeRoom.Add("ストレージ", 0.681f, 0.551f, 0.921f, 0.906f, () => { shelterMode = 2; AfterAction(); }, "crates");
            mapPanel = UIKit.Place(UIKit.Rect("Map", gameScreen), 260, 150, 1400, 700);
            mapPanel.gameObject.SetActive(false);
            benchPanel = UIKit.Place(UIKit.Rect("Workbench", gameScreen), 680, 130, 1216, 740);
            benchPanel.gameObject.SetActive(false);
            boardPanel = UIKit.Place(UIKit.Rect("Board", gameScreen), 460, 150, 1000, 680);
            boardPanel.gameObject.SetActive(false);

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
            // 食料・回復は、カバンに入れずにその場で使える
            useNowBtn = UIKit.Button(itemBox, "すぐに使う", UIKit.Blue, () =>
            {
                if (Engine.IsDeadlyToUseFound) { Toast("今これを食べると倒れてしまう！"); return; }
                Engine.UseFoundItem(); AfterAction();
            }, 28);
            UIKit.Place(useNowBtn.GetComponent<RectTransform>(), 227, 432, 166, 58);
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
            Aimer = null; resultAt = -1; walkUntil = -1; afterWalk = null; shelterMode = 0; equipped = null; statsReady = false; prevFound = 0;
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
                    Aimer.Update(Time.deltaTime, view.BodyBox, Engine.AimSpeedFor(Aimer.Weapon), Engine.AimNearHeadFor(Aimer.Weapon));   // 強化した銃ほどゆっくり・ぶれにくい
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
            string key = S.Status + "|" + S.Phase + "|" + S.Log.Count + "|" + (Aimer != null) + "|" + (walkUntil > 0) + "|" + shelterMode + "|" + Equipped + "|" + S.Gold + "|" + S.Bag.Count + "|" + S.Storage.Count + "|" + S.AmmoCount + "|" + S.FoundItems.Count;
            if (key != actionsKey) { actionsKey = key; BuildActions(); UpdateLog(); }

            toastText.enabled = Time.time < toastUntil;
            if (resultAt > 0 && Time.time >= resultAt) { resultAt = -1; if (S.Status == Status.Clear) ShowEnding(); else ShowResult(); }
            UpdateEnding();
        }

        // ===== 持っている武器 =====
        // 選んでいる武器（持っていなくなったら、持っている中で一番使いやすい物に戻す）
        public string Equipped
        {
            get
            {
                if (Engine == null) return null;
                var owned = WeaponOrder.Where(Engine.S.Has).ToList();
                if (owned.Count == 0) return null;
                if (equipped == null || !owned.Contains(equipped))
                    equipped = owned.LastOrDefault(x => x != "rocket_launcher" && (Engine.CanUseWeapon(x) || owned.Count == 1)) ?? owned[0];
                return equipped;
            }
        }
        void CycleWeapon(int dir)
        {
            if (Engine == null || Aimer != null) return;
            var owned = WeaponOrder.Where(Engine.S.Has).ToList();
            if (owned.Count < 2) return;
            int i = owned.IndexOf(Equipped);
            equipped = owned[(i + dir + owned.Count) % owned.Count];
            sfx?.Play(GameFx.Item);
            AfterAction();
        }
        static Texture2D arrowTex;
        Button ArrowButton(Transform parent, float x, float y, bool right, Action onClick)
        {
            if (arrowTex == null)
            {
                int n = 32; arrowTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var px = new Color32[n * n];
                for (int yy = 0; yy < n; yy++) for (int xx = 0; xx < n; xx++)
                    {
                        float half = (n - 6) / 2f * (1 - (xx - 6) / (float)(n - 10));   // 右向きの三角
                        bool on = xx >= 6 && xx < n - 4 && Mathf.Abs(yy - n / 2f + 0.5f) <= half;
                        px[yy * n + xx] = on ? new Color32(250, 204, 21, 255) : new Color32(0, 0, 0, 0);
                    }
                arrowTex.SetPixels32(px); arrowTex.Apply();
            }
            var b = UIKit.Button(parent, "", UIKit.Hex("#1e1b2e"), onClick, 20);
            UIKit.Place(b.GetComponent<RectTransform>(), x + 4, y, 44, 68);
            var pic = UIKit.Picture(b.transform, arrowTex, "Arrow");
            var r = pic.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(32, 40);
            if (!right) r.localScale = new Vector3(-1, 1, 1);
            pic.raycastTarget = false;
            var cb = b.colors; cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.35f); b.colors = cb;
            return b;
        }
        static bool KeyQE(out int dir)
        {
            dir = 0;
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            if (k.qKey.wasPressedThisFrame) dir = -1; else if (k.eKey.wasPressedThisFrame) dir = 1;
#else
            if (Input.GetKeyDown(KeyCode.Q)) dir = -1; else if (Input.GetKeyDown(KeyCode.E)) dir = 1;
#endif
            return dir != 0;
        }

        // ===== 地図（セーフルームの壁の地図をクリック） =====
        static readonly string[] StageHint = {
            "見通しがよく、敵も少なめ。",
            "遭遇が多め。アイテムも見つかりやすい。",
            "大群に注意。アイテムは一度に2つ見つかる。",
            "停電すると逃げにくい。懐中電灯が役に立つ。",
            "毎フェーズ汚染+15。ガスマスクか抗生剤が必須！",
            "シャッターで閉じ込められることがある。",
            "金属探知機に注意。ランナーが増えることも。",
            "超変異体タイタンが出ることがある。ロケランか発煙筒を。",
            "入るとロックダウン！看守の鍵を探すまで出られない。食料を多めに。",
            "極変異体ホルゼインとの最終決戦。弾・回復・食料を万全に。" };
        void BuildMap()
        {
            UIKit.Clear(mapPanel);
            var S = Engine.S;
            var bg = UIKit.Panel(mapPanel, "Paper", UIKit.Hex("#e8dcc0"), false); UIKit.Fill(bg.rectTransform);
            var ol = bg.gameObject.AddComponent<Outline>(); ol.effectColor = UIKit.Hex("#5b4a2e"); ol.effectDistance = new Vector2(5, -5);
            var title = UIKit.Label(mapPanel, "脱出ルートの地図", 36, UIKit.Hex("#3b2f1e"), TextAnchor.MiddleCenter);
            UIKit.Place(title.rectTransform, 0, 14, 1400, 50);
            int next = Math.Min(S.Phase / 10, data.Stages.Count - 1);   // セーフルームを出た先のステージ
            // 10個のステージを、上の段（左→右）と下の段（右→左）の道でつなぐ
            var pos = new Vector2[10];
            for (int i = 0; i < 10; i++) pos[i] = i < 5 ? new Vector2(170 + i * 265, 170) : new Vector2(170 + (9 - i) * 265, 360);
            for (int i = 0; i < 9; i++)
            {
                var a = pos[i]; var b = pos[i + 1];
                var line = UIKit.Panel(mapPanel, "Road", i < next ? UIKit.Hex("#9ca3af") : UIKit.Hex("#b91c1c"), false);
                var lr = line.rectTransform; lr.anchorMin = lr.anchorMax = new Vector2(0, 1); lr.pivot = new Vector2(0, 0.5f);
                lr.anchoredPosition = new Vector2(a.x, -a.y); lr.sizeDelta = new Vector2(Vector2.Distance(a, b), i < next ? 6 : 8);
                lr.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 10; i++)
            {
                bool done = i < next, isNext = i == next;
                var dot = UIKit.Panel(mapPanel, "Stage" + i, done ? UIKit.Hex("#6b7280") : isNext ? UIKit.Hex("#dc2626") : UIKit.Hex("#7c5c2e"), false);
                var dr = dot.rectTransform; dr.anchorMin = dr.anchorMax = new Vector2(0, 1); dr.pivot = new Vector2(0.5f, 0.5f);
                dr.anchoredPosition = new Vector2(pos[i].x, -pos[i].y); dr.sizeDelta = Vector2.one * (isNext ? 46 : 32);
                if (isNext) { var o = dot.gameObject.AddComponent<Outline>(); o.effectColor = UIKit.Hex("#fde047"); o.effectDistance = new Vector2(4, -4); }
                var name = UIKit.Label(mapPanel, $"{i + 1}. {data.Stages[i].Name}" + (done ? "（済）" : ""), isNext ? 28 : 22, done ? UIKit.Hex("#6b7280") : UIKit.Hex("#3b2f1e"), TextAnchor.UpperCenter);
                UIKit.Place(name.rectTransform, pos[i].x - 130, pos[i].y + 30, 260, 40);
                // カーソルを合わせると、そのエリアの遭遇率などを下に出す
                var hit = UIKit.Panel(mapPanel, "Hover" + i, new Color(1, 1, 1, 0.001f), false);
                hit.raycastTarget = true;
                UIKit.Place(hit.rectTransform, pos[i].x - 125, pos[i].y - 40, 250, 110);
                int si = i;
                var hv = hit.gameObject.AddComponent<HoverHook>();
                hv.Enter = () => { mapInfo.text = StageInfo(si, next); hit.color = new Color(0.72f, 0.11f, 0.11f, 0.12f); };
                hv.Exit = () => { mapInfo.text = StageInfo(next, next); hit.color = new Color(1, 1, 1, 0.001f); };
            }
            // 今いる場所（セーフルーム）と、次のエリアの説明
            var here = UIKit.Label(mapPanel, "★ いまここ（セーフルーム）", 24, UIKit.Hex("#b91c1c"), TextAnchor.MiddleCenter);
            var hp = next > 0 ? (pos[next - 1] + pos[next]) / 2 : pos[0] + new Vector2(-60, 0);
            UIKit.Place(here.rectTransform, hp.x - 160, hp.y - 70, 320, 36);
            mapInfo = UIKit.Label(mapPanel, StageInfo(next, next), 28, UIKit.Hex("#3b2f1e"), TextAnchor.UpperLeft);
            UIKit.Place(mapInfo.rectTransform, 80, 470, 1240, 200);
            var tip = UIKit.Label(mapPanel, "エリアにカーソルを合わせると詳しく見られます", 20, UIKit.Hex("#7c6a4a"), TextAnchor.MiddleRight);
            UIKit.Place(tip.rectTransform, 700, 650, 640, 30);
        }
        Text mapInfo;
        // ===== 作業台（合成・分解・修理・強化） =====
        RectTransform benchPanel, boardPanel; int benchTab; string benchKey, boardKey;
        static readonly string[] BenchTabs = { "合成", "分解", "修理", "強化" };
        string InvKey() => string.Join(";", Engine.S.Bag.Concat(Engine.S.Storage).Select(i => $"{i.InstanceId},{i.Count},{i.Uses},{i.Level},{i.Charge}")) + "|" + Engine.S.Gold;
        string BenchKey() => benchTab + "|" + InvKey();
        string BoardKey() => (Engine.S.Quest == null ? "-" : Engine.S.Quest.Id + Engine.S.Quest.Progress) + "|" + string.Join(",", Engine.S.QuestOffers.Select(q => q.Id)) + "|" + InvKey();
        string N(string id) => data.Items[id].Name;
        Text PanelBase(RectTransform panel, string title, Color paper, Color ink, float w, float h)
        {
            UIKit.Clear(panel);
            var bg = UIKit.Panel(panel, "Paper", paper, false); UIKit.Fill(bg.rectTransform);
            var ol = bg.gameObject.AddComponent<Outline>(); ol.effectColor = UIKit.Hex("#5b4a2e"); ol.effectDistance = new Vector2(5, -5);
            var t = UIKit.Label(panel, title, 36, ink, TextAnchor.MiddleCenter); UIKit.Place(t.rectTransform, 0, 12, w, 50);
            return t;
        }
        void Row(RectTransform panel, float y, float w, string text, string btn, Color btnColor, bool enabled, Action onClick, Color ink)
        {
            var row = UIKit.Panel(panel, "Row", new Color(0, 0, 0, 0.06f), false);
            UIKit.Place(row.rectTransform, 30, y, w - 60, 66);
            var l = UIKit.Label(panel, text, 23, enabled ? ink : new Color(ink.r, ink.g, ink.b, 0.45f), TextAnchor.MiddleLeft);
            UIKit.Place(l.rectTransform, 48, y, w - 300, 66);
            var b = UIKit.Button(panel, btn, btnColor, () => { onClick(); AfterAction(); }, 24);
            UIKit.Place(b.GetComponent<RectTransform>(), w - 250, y + 8, 200, 50);
            b.interactable = enabled;
        }
        void BuildBench()
        {
            benchKey = BenchKey();
            var ink = UIKit.Hex("#e7e5e4"); const float W = 1216;
            PanelBase(benchPanel, "作業台", UIKit.Hex("#292524"), ink, W, 740);
            for (int i = 0; i < 4; i++)
            {
                int ti = i;
                var tb = UIKit.Button(benchPanel, BenchTabs[i], i == benchTab ? UIKit.Amber : UIKit.Slate, () => { benchTab = ti; benchKey = null; AfterAction(); }, 24);
                UIKit.Place(tb.GetComponent<RectTransform>(), 30 + i * 200, 72, 190, 52);
            }
            var note = UIKit.Label(benchPanel, $"カバンとストレージの両方の材料が使えます　鉄屑 {Engine.Have("scrap")}　布 {Engine.Have("cloth")}", 20, UIKit.Hex("#a8a29e"), TextAnchor.MiddleRight);
            UIKit.Place(note.rectTransform, 830, 72, 356, 52); note.fontSize = 18;
            float y = 140; int rows = 0;
            Func<bool> full = () => rows >= 8;
            if (benchTab == 0)
                foreach (var r in GameEngine.Recipes)
                {
                    if (full()) break;
                    string ins = string.Join("・", r.Inputs.Select(kv => $"{N(kv.Key)}{kv.Value}（{Engine.Have(kv.Key)}）"));
                    var rr = r;
                    Row(benchPanel, y, W, $"{N(r.Result)} ← {ins}" + (r.Tool != null ? $"　道具：{N(r.Tool)}{(Engine.Have(r.Tool) > 0 ? "あり" : "なし")}" : ""), "作る", UIKit.Green, Engine.CanCraft(r), () => Engine.Craft(rr), ink);
                    y += 74; rows++;
                }
            else if (benchTab == 1)
            {
                foreach (var it in Engine.S.Bag.Concat(Engine.S.Storage).Where(i => GameEngine.Dismantle.ContainsKey(i.Id)).ToList())
                {
                    if (full()) break;
                    var got = GameEngine.Dismantle[it.Id]; var ii = it;
                    Row(benchPanel, y, W, $"{N(it.Id)}{(it.Level > 1 ? " LV" + it.Level : "")}{(Engine.S.Storage.Contains(it) ? "（ストレージ）" : "")} → {N(got.Key)}×{got.Value}" + (it.Level > 1 ? "＋強化分" : ""), "分解", UIKit.Red, true, () => Engine.DismantleItem(ii), ink);
                    y += 74; rows++;
                }
                if (rows == 0) Row(benchPanel, y, W, "分解できる物がない（ハンドガン・ショットガン・トラバサミ・懐中電灯・ライター・小型カメラ・包帯）", "分解", UIKit.Red, false, () => { }, ink);
            }
            else if (benchTab == 2)
            {
                var bat = Engine.S.Bag.Concat(Engine.S.Storage).Where(i => i.Id == "car_battery").Select(i => i.Charge + "%");
                var bl = UIKit.Label(benchPanel, "車のバッテリー：" + (bat.Any() ? string.Join("・", bat) : "なし") + $"（修理1回で{GameEngine.BatteryPerRepair}%使う）", 22, UIKit.Hex("#fde68a"), TextAnchor.MiddleLeft);
                UIKit.Place(bl.rectTransform, 40, 132, 1200, 40); y = 180;
                foreach (var it in Engine.S.Bag.Concat(Engine.S.Storage).Where(i => i.Id == "stun_gun" || i.Id == "flashlight").ToList())
                {
                    if (full()) break;
                    var ii = it;
                    string txt = it.Id == "stun_gun" ? $"スタンガン　残り{it.Uses}/{data.Items["stun_gun"].Uses}回 → 1回分充電" : $"懐中電灯　{it.Charge}% → +10%";
                    Row(benchPanel, y, W, txt, "修理", UIKit.Blue, Engine.CanRepair(it), () => Engine.Repair(ii), ink);
                    y += 74; rows++;
                }
                if (rows == 0) Row(benchPanel, y, W, "修理できる物がない（スタンガン・懐中電灯）", "修理", UIKit.Blue, false, () => { }, ink);
            }
            else
            {
                foreach (var it in Engine.S.Bag.Concat(Engine.S.Storage).Where(i => i.Id == "handgun" || i.Id == "shotgun" || i.Id == "armor").ToList())
                {
                    if (full()) break;
                    var u = Engine.NextUpgrade(it); var ii = it;
                    if (u == null) Row(benchPanel, y, W, $"{N(it.Id)} LV{it.Level}（最大）", "強化", UIKit.Purple, false, () => { }, ink);
                    else Row(benchPanel, y, W, $"{N(it.Id)} LV{it.Level}→LV{u.ToLevel}：鉄屑{u.Scrap}（{Engine.Have("scrap")}）　{u.Effect}", "強化", UIKit.Purple, Engine.CanUpgrade(it), () => Engine.UpgradeItem(ii), ink);
                    y += 74; rows++;
                }
                if (rows == 0) Row(benchPanel, y, W, "強化できる物がない（ハンドガン・ショットガン・防弾装備）", "強化", UIKit.Purple, false, () => { }, ink);
            }
        }

        // ===== 依頼の掲示板 =====
        void BuildBoard()
        {
            boardKey = BoardKey();
            var S = Engine.S; var ink = UIKit.Hex("#3b2f1e"); const float W = 1000;
            PanelBase(boardPanel, "依頼の掲示板", UIKit.Hex("#c8a676"), ink, W, 680);
            float y = 80;
            var h1 = UIKit.Label(boardPanel, "受けている依頼", 26, UIKit.Hex("#7c2d12"), TextAnchor.MiddleLeft); UIKit.Place(h1.rectTransform, 40, y, 600, 40); y += 44;
            var q = S.Quest;
            if (q == null) { var l = UIKit.Label(boardPanel, "（なし）", 23, ink, TextAnchor.MiddleLeft); UIKit.Place(l.rectTransform, 48, y, 600, 50); y += 60; }
            else
            {
                string prog = q.Kind == "deliver" ? (q.Done ? "届けた" : $"持っている数 {Engine.Have(q.Target)}/{q.Need}") : q.Kind == "hp" ? (q.Done ? "達成" : "次のセーフルームでHP60以上なら達成") : $"{q.Progress}/{q.Need}";
                if (q.Done) Row(boardPanel, y, W, $"{q.Title}（達成！）　報酬：{q.RewardText(data)}", "報酬をもらう", UIKit.Green, true, () => Engine.ClaimQuest(), ink);
                else if (q.Kind == "deliver") Row(boardPanel, y, W, $"{q.Title}（{prog}）　報酬：{q.RewardText(data)}", "届ける", UIKit.Blue, Engine.CanDeliver, () => Engine.Deliver(), ink);
                else Row(boardPanel, y, W, $"{q.Title}（{prog}）　報酬：{q.RewardText(data)}", "あきらめる", UIKit.Slate, true, () => Engine.AbandonQuest(), ink);
                y += 74;
            }
            y += 16;
            var h2 = UIKit.Label(boardPanel, "新しい依頼（受けられるのは1つずつ）", 26, UIKit.Hex("#7c2d12"), TextAnchor.MiddleLeft); UIKit.Place(h2.rectTransform, 40, y, 800, 40); y += 44;
            foreach (var o in S.QuestOffers.ToList())
            {
                var oo = o;
                Row(boardPanel, y, W, $"{o.Title}　報酬：{o.RewardText(data)}", "受ける", UIKit.Amber, q == null || q.Done, () => Engine.AcceptQuest(oo), ink);
                y += 74;
            }
            if (S.QuestOffers.Count == 0) { var l = UIKit.Label(boardPanel, "（今は新しい依頼がない）", 23, ink, TextAnchor.MiddleLeft); UIKit.Place(l.rectTransform, 48, y, 600, 50); }
            var tip = UIKit.Label(boardPanel, "倒す依頼は出発してから数えます。達成したら、次のセーフルームのこの掲示板で報酬を受け取れます。", 19, UIKit.Hex("#5b4a2e"), TextAnchor.MiddleLeft);
            UIKit.Place(tip.rectTransform, 40, 620, 920, 40);
        }
        string StageInfo(int i, int next)
        {
            var st = data.Stages[i];
            string head = i == next ? "次のエリア" : i < next ? "通ってきたエリア" : "この先のエリア";
            return $"{head}：<color=#b91c1c><b>{st.Name}</b></color>（フェーズ {i * 10 + 1}〜{Math.Min(100, i * 10 + 10)}）\n" +
                   $"遭遇率 {Mathf.RoundToInt((float)st.Encounter * 100)}%　アイテム {Mathf.RoundToInt((float)st.Item * 100)}%" + (st.InfectPerTurn > 0 ? $"　汚染 毎フェーズ+{st.InfectPerTurn}" : "") + "\n" +
                   StageHint[i];
        }

        // 「先へ進む」：前へ歩いてから、次のフェーズの出来事を起こす
        // セーフルームの扉（絵の中の割合）。扉を開けて外に出る演出のあと、外を歩き出す
        static readonly Rect DoorArea = Rect.MinMaxRect(0.413f, 0.309f, 0.586f, 0.717f);
        void LeaveByDoor()
        {
            if (walkUntil > 0 || view.DoorOpening) return;
            walkUntil = Time.time + 1.7f;   // 演出の間は他の操作を受けない
            sfx?.Play(GameFx.Shelter);
            view.StartDoorExit(DoorArea, () => { walkUntil = -1; Engine.LeaveShelter(); AfterAction(); WalkThen(() => { }); });
        }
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
            var qq = S.Quest;
            questHud.text = qq == null || S.Status == Status.Shelter ? "" : $"依頼：{qq.Title}" + (qq.Done ? "（達成！）" : qq.Kind == "kill" ? $"（{qq.Progress}/{qq.Need}）" : "");
            enemyText.text = view.TopLine();

            // 右下：今構えている武器と弾の数
            string w = Aimer?.Weapon ?? Equipped;
            int owned = WeaponOrder.Count(S.Has);
            weaponPrev.interactable = weaponNext.interactable = Aimer == null;
            weaponPrev.gameObject.SetActive(owned >= 2); weaponNext.gameObject.SetActive(owned >= 2);   // 2つ以上持っている時だけ矢印を出す
            string ik = w == "handgun" ? "icon_handgun" : w == "shotgun" ? "icon_shotgun" : w == "rocket_launcher" ? "icon_rocket" : w == "crowbar" ? "icon_crowbar" : "icon_fist";
            var wt = UIKit.Tex("UI/" + ik) ?? (w != null ? UIKit.Tex("Items/" + w) : null);
            weaponIcon.texture = wt; weaponIcon.enabled = wt != null;
            if (wt != null)
            {
                float s = Mathf.Min(112f / wt.width, 72f / wt.height);
                weaponIcon.rectTransform.sizeDelta = new Vector2(wt.width * s, wt.height * s);
            }
            ammoText.text = w == null ? "素手" : w == "crowbar" ? "<size=30>近接</size>" : w == "rocket_launcher" ? $"×{S.Bag.Count(i => i.Id == w)}" : $"{S.AmmoCount}<size=26> 発</size>";

            // 血しぶき：いつもうっすら、体力が減るほど濃く
            if (blood.texture != null) blood.color = new Color(1, 1, 1, Mathf.Lerp(0.25f, 1f, 1 - S.Hp / (float)S.MaxHp));

            // カバン：開いた時（後ろを暗く）と、お店の時に左に出す
            if (KeyTab())
            {
                // セーフルームでショップ・ストレージ・地図・作業台・掲示板を開いている時は、Tabで部屋に戻る
                if (Engine != null && Engine.S.Status == Status.Shelter && shelterMode != 0) { shelterMode = 0; bagOpen = false; AfterAction(); }
                else bagOpen = !bagOpen;
            }
            if (KeyQE(out int dir)) CycleWeapon(dir);   // Q / E で持ち替え
            // セーフルームの部屋でも Tab／ボタンでカバンを開ける
            bagRoot.gameObject.SetActive(bagOpen || (S.Status == Status.Shelter && (shelterMode == 1 || shelterMode == 2 || shelterMode == 4)));   // 自販機・ストレージの時に出す
            fx.Focus = S.Status == Status.Choice;        // 選択肢の間はまわりを暗く
            fx.HoldShutter = S.Status == Status.Choice;  // シャッターは選んでいる間は下りたまま
            if (S.Status != Status.Shelter) shelterMode = 0;   // セーフルームを出たら部屋に戻しておく
            bool inStorage = S.Status == Status.Shelter && shelterMode == 2;
            safeRoom.Show(S.Status == Status.Shelter && shelterMode == 0 && walkUntil < 0);
            bool inRoom = S.Status == Status.Shelter && walkUntil < 0;
            if (logRoot.activeSelf == inRoom) logRoot.SetActive(!inRoom);
            if (weaponRoot.activeSelf == inRoom) weaponRoot.SetActive(!inRoom);
            bool wantBench = S.Status == Status.Shelter && shelterMode == 4, wantBoard = S.Status == Status.Shelter && shelterMode == 5;
            if (benchPanel.gameObject.activeSelf != wantBench) benchPanel.gameObject.SetActive(wantBench);
            if (wantBench && benchKey != BenchKey()) BuildBench();
            if (boardPanel.gameObject.activeSelf != wantBoard) boardPanel.gameObject.SetActive(wantBoard);
            if (wantBoard && boardKey != BoardKey()) BuildBoard();
            if (mapPanel.gameObject.activeSelf != (S.Status == Status.Shelter && shelterMode == 3)) { mapPanel.gameObject.SetActive(S.Status == Status.Shelter && shelterMode == 3); if (shelterMode == 3) BuildMap(); }
            storage.gameObject.SetActive(inStorage);
            bag.TransferMode = inStorage; storage.TransferMode = inStorage;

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
            // 「すぐに使う」がある時は3つ並べる
            bool useNow = Engine.CanUseFoundNow;
            useNowBtn.gameObject.SetActive(useNow);
            UIKit.Place(takeBtn.GetComponent<RectTransform>(), 50, 432, useNow ? 166 : 250, 58);
            UIKit.Place(dropBtn.GetComponent<RectTransform>(), useNow ? 404 : 320, 432, useNow ? 166 : 250, 58);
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
                Toast(Engine.StatusShake > 1 ? $"手がふるえている…（{Engine.ShakeReason}）照準がぶれやすい！"
                    : Aimer.BossMode ? "照準が顔に重なった瞬間に撃て！（画面クリックでも撃てる）" : "照準が頭に重なった瞬間に撃て！（画面クリックでも撃てる）");
                Add("撃つのをやめる", UIKit.Slate, () => Aimer = null);
                return;
            }
            switch (S.Status)
            {
                case Status.Explore:
                    Add("先へ進む", UIKit.Blue, () => WalkThen(Engine.NextPhase));
                    break;
                case Status.Clear:   // 「ゲーム画面に戻ってログを見る」の後：エンディングやタイトルへ戻れるように
                    if (resultAt < 0)
                    {
                        Add("エンディングに戻る", UIKit.Purple, () => { ShowEnding(); SkipEnding(); });
                        Add("タイトル画面へ戻る", UIKit.Slate, ShowTitle);
                    }
                    break;
                case Status.Encounter:
                    {
                        // 右下で持っている武器で戦う（持ち替えは右下の矢印／Q・E）
                        var w = Equipped;
                        if (w == null) Add("素手で殴る" + (Engine.CanUseWeapon("fist") ? $"（あと{Engine.ShotsLeft("fist")}回）" : "：効かない"), UIKit.Hex("#7f1d1d"), () => Engine.Fight("fist"), Engine.CanUseWeapon("fist"));
                        else if (Engine.CanUseWeapon(w) && data.Weapons[w].Melee) Add($"{data.Weapons[w].Name}で殴る（あと{Engine.ShotsLeft(w)}回）", UIKit.Red, () => ChooseWeapon(w, false));
                        else if (Engine.CanUseWeapon(w)) Add($"{data.Weapons[w].Name}で戦う" + (data.Weapons[w].UsesAmmo ? $"（弾{S.AmmoCount}）" : ""), UIKit.Red, () => ChooseWeapon(w, false));
                        else { Add($"{data.Weapons[w].Name}：" + (S.CurrentEnemy.Def.ImmuneTo.Contains(w) ? "効かない" : "弾がない"), UIKit.Red, () => { }, false); if (!WeaponOrder.Any(Engine.CanUseWeapon) && Engine.CanUseWeapon("fist")) Add($"素手で殴る（あと{Engine.ShotsLeft("fist")}回）", UIKit.Hex("#7f1d1d"), () => Engine.Fight("fist")); }
                        if (S.Has("molotov")) Add(S.CurrentEnemy.Type == "titan" ? "火炎瓶を投げる（ショットガン1発分）" : "火炎瓶を投げる（焼き払う）", UIKit.Hex("#c2410c"), () => Engine.Fight("molotov", AimZone.Body), Engine.CanUseWeapon("molotov"));
                        if (S.Has("flare")) Add("発煙筒で逃げる(100%)", UIKit.Amber, Engine.UseFlare);
                        if (S.Has("extinguisher")) Add("消火器で逃げる(100%)", UIKit.Amber, Engine.UseExtinguisher);
                        if (Engine.HasStunCharge) Add($"スタンガンで逃げる(100%・残り{S.Bag.First(i => i.Id == "stun_gun" && i.Uses > 0).Uses})", UIKit.Amber, Engine.UseStunGun);
                        if (S.Has("bottle")) Add(S.FleeBonus > 0 ? "瓶を投げた（回避+20%）" : "瓶を投げる（このターン回避+20%）", UIKit.Hex("#0f766e"), Engine.ThrowBottle, Engine.CanThrowBottle);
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
                    if (shelterMode == 0) { Add("出発する", UIKit.Blue, LeaveByDoor); break; }   // 部屋：物をクリック
                    if (shelterMode != 1) { Add("部屋に戻る [Tab]", UIKit.Slate, () => { shelterMode = 0; AfterAction(); }); break; }   // ストレージ・地図・作業台・掲示板
                    foreach (var id in Engine.ShopStock)
                    {
                        var iid = id; bool sold = Engine.ShopSold.Contains(id);
                        Add(sold ? $"{data.Items[id].Name}（売り切れ）" : $"買う：{data.Items[id].Name} {Engine.BuyPrice(id)}G", UIKit.Purple, () => Engine.Buy(iid), !sold && S.Gold >= Engine.BuyPrice(id));
                    }
                    Add($"買う：弾薬{data.AmmoPerPickup}発 {Engine.AmmoPackPrice}G", UIKit.Purple, () => Engine.BuyAmmo(), S.Gold >= Engine.AmmoPackPrice);
                    if (!S.BoughtBackpack) Add($"拡張バックパック {data.BackpackPrice}G", UIKit.Purple, () => Engine.BuyBackpack(), S.Gold >= data.BackpackPrice);
                    Add("部屋に戻る [Tab]", UIKit.Slate, () => { shelterMode = 0; AfterAction(); });
                    break;
                case Status.Boss:
                    {
                        var w = Equipped;
                        bool any = WeaponOrder.Any(Engine.CanBossWeapon);
                        if (w != null) Add($"{data.Weapons[w].Name}で攻撃（{data.Boss.WeaponDamage[w]}ダメージ）" + (Engine.CanBossWeapon(w) ? "" : "：弾がない"), UIKit.Red, () => ChooseWeapon(w, true), Engine.CanBossWeapon(w));
                        if (S.Has("flare")) Add("発煙筒で回避", UIKit.Amber, () => Engine.BossEvade("flare"));
                        if (S.Has("extinguisher")) Add("消火器で回避", UIKit.Amber, () => Engine.BossEvade("extinguisher"));
                        if (Engine.HasStunCharge) Add("スタンガンで回避", UIKit.Amber, () => Engine.BossEvade("stun_gun"));
                        if (S.Has("molotov")) Add($"火炎瓶を投げる（{data.Boss.WeaponDamage["molotov"]}ダメージ）", UIKit.Hex("#c2410c"), () => Engine.BossAttack("molotov", AimZone.Body));
                        if (!any && !S.Has("flare") && !S.Has("extinguisher")) Add($"素手で殴る（{data.Boss.WeaponDamage["fist"]}ダメージ）", UIKit.Hex("#7f1d1d"), () => Engine.BossAttack("fist"));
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
            Aimer = new Aimer(weapon, boss, aimRng) { Steady = Engine.AimSteadyFor(weapon) };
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

    // カーソルが乗った／離れた時に呼ぶだけの小さな部品（地図のエリアなど）
    public class HoverHook : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Action Enter, Exit;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => Enter?.Invoke();
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Exit?.Invoke();
    }
}
