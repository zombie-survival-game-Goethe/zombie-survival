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
        FpsView view;
        BagView bag;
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
            sfx = gameObject.AddComponent<Sfx>();
            BuildCanvas();
            BuildTitle();
            BuildGame();
            BuildResult();
            ShowTitle();
        }

        void HookEngine()
        {
            Engine.Fx += fx => { view?.OnFx(fx); sfx?.Play(fx); if (fx == GameFx.Death || fx == GameFx.Clear) resultAt = Time.time + (fx == GameFx.Death ? 2.4f : 1.2f); };
        }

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
        void BuildGame()
        {
            gameScreen = UIKit.Fill(UIKit.Rect("Game", root));

            // 上の情報バー
            var hud = UIKit.Panel(gameScreen, "Hud", UIKit.PanelBg);
            UIKit.Place(hud.rectTransform, 20, 16, 1880, 84);
            phaseText = UIKit.Label(hud.transform, "", 30, Color.white, TextAnchor.MiddleLeft);
            UIKit.Place(phaseText.rectTransform, 20, 0, 400, 84);
            MakeBar(hud.transform, 430, "HP", UIKit.Hex("#dc2626"), out hpFill, out hpText);
            MakeBar(hud.transform, 760, "空腹", UIKit.Hex("#d97706"), out hungerFill, out hungerText);
            MakeBar(hud.transform, 1090, "汚染", UIKit.Hex("#16a34a"), out infFill, out infText);
            goldText = UIKit.Label(hud.transform, "", 30, UIKit.Yellow, TextAnchor.MiddleRight);
            UIKit.Place(goldText.rectTransform, 1420, 0, 440, 84);

            view = FpsView.Create(gameScreen, this, 20, 116, 1230, 820); // 480×320 の比率（3:2）

            statText = UIKit.Label(gameScreen, "", 20, UIKit.TextSub, TextAnchor.MiddleLeft);
            UIKit.Place(statText.rectTransform, 24, 940, 1226, 30);

            actions = UIKit.Place(UIKit.Rect("Actions", gameScreen), 20, 972, 1230, 96);
            var grid = actions.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(298, 44); grid.spacing = new Vector2(6, 6);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;

            bag = BagView.Create(gameScreen, this, 1270, 116, 630, 520);

            var logPanel = UIKit.Panel(gameScreen, "Log", UIKit.PanelBg);
            UIKit.Place(logPanel.rectTransform, 1270, 652, 630, 416);
            logText = UIKit.Label(logPanel.transform, "", 19, UIKit.TextMain, TextAnchor.LowerLeft);
            UIKit.Fill(logText.rectTransform, 14);

            toastText = UIKit.Shadow(UIKit.Label(gameScreen, "", 30, Color.white, TextAnchor.MiddleCenter));
            UIKit.Place(toastText.rectTransform, 20, 860, 1230, 60);
        }

        static void MakeBar(Transform parent, float x, string label, Color col, out RectTransform fill, out Text text)
        {
            var bg = UIKit.Panel(parent, label, UIKit.Hex("#0f0a18"));
            UIKit.Place(bg.rectTransform, x, 22, 310, 40);
            var f = UIKit.Panel(bg.transform, "Fill", col, false);
            fill = f.rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(1, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            text = UIKit.Shadow(UIKit.Label(bg.transform, label, 22, Color.white, TextAnchor.MiddleCenter));
            UIKit.Fill(text.rectTransform);
        }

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
        }

        // ===== 画面の切り替え =====
        void ShowTitle()
        {
            titleScreen.gameObject.SetActive(true);
            gameScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
            Engine.S.Status = Status.Title;
        }

        void StartRun(string classId)
        {
            Aimer = null; resultAt = -1;
            Engine.StartGame(classId);
            view.ResetRun();
            bag.Deselect();
            titleScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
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

            UpdateHud();
            string key = S.Status + "|" + S.Phase + "|" + S.Log.Count + "|" + (Aimer != null) + "|" + S.Gold + "|" + S.Bag.Count + "|" + S.AmmoCount + "|" + S.FoundItems.Count;
            if (key != actionsKey) { actionsKey = key; BuildActions(); UpdateLog(); }

            toastText.enabled = Time.time < toastUntil;
            if (resultAt > 0 && Time.time >= resultAt) { resultAt = -1; ShowResult(); }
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
            phaseText.text = S.Status == Status.Shelter ? $"セーフルーム  <size=22>{S.Phase - 1}/100</size>" : $"{stage.Name}  <size=22>フェーズ {Math.Min(S.Phase, 100)}/100</size>";
            SetBar(hpFill, hpText, "HP", S.Hp, S.MaxHp);
            SetBar(hungerFill, hungerText, "空腹", S.Hunger, S.MaxHunger);
            SetBar(infFill, infText, "汚染", S.Infection, 100);
            goldText.text = $"{S.Gold} G";
            var mods = Engine.Mods();
            statText.text = $"回避率 {Mathf.RoundToInt((float)Engine.Evasion * 100)}%   遭遇率 {Mathf.RoundToInt((float)Engine.EncounterRate * 100)}%" +
                            (mods.Notes.Count > 0 ? "   発生中: " + UIKit.Plain(string.Join(" / ", mods.Notes)) : "") +
                            (Engine.TrapArmed ? "   トラバサミ設置中" : "") + (Engine.IsLockedDown ? "   ロックダウン中" : "");
        }

        static void SetBar(RectTransform fill, Text text, string label, int v, int max)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(v / (float)max), 1);
            text.text = $"{label} {v}/{max}";
        }

        void UpdateLog()
        {
            var lines = Engine.S.Log.Skip(Math.Max(0, Engine.S.Log.Count - 11)).Select(e =>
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
            if (Aimer != null)
            {
                Add(Aimer.BossMode ? "撃つ！（顔を狙え）[Space]" : "撃つ！（頭を狙え）[Space]", UIKit.Red, FireAim);
                Add("撃つのをやめる", UIKit.Slate, () => Aimer = null);
                return;
            }
            switch (S.Status)
            {
                case Status.Explore:
                    Add("先へ進む", UIKit.Blue, Engine.NextPhase);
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
                    {
                        var f = S.FoundItems[0];
                        string name = f.Id == "ammo" && f.Count > 0 ? $"弾薬×{f.Count}" : data.Items[f.Id].Name;
                        Add($"拾う：{name}", UIKit.Green, () => Engine.TakeFoundItem());
                        Add(S.FoundItems.Count > 1 ? $"残り{S.FoundItems.Count}個を諦める" : "諦めて進む", UIKit.Slate, Engine.SkipFoundItems);
                        break;
                    }
                case Status.Choice:
                    for (int i = 0; i < S.Choice.Count; i++)
                    {
                        int idx = i;
                        Add(S.Choice[i].Label, S.Choice[i].Label.Contains("立ち去") || S.Choice[i].Label.Contains("しない") || S.Choice[i].Label.Contains("素通り") || S.Choice[i].Label.Contains("諦め") ? UIKit.Slate : UIKit.Amber,
                            () => Engine.ChooseOption(idx), !S.Choice[i].Disabled);
                    }
                    break;
                case Status.Shelter:
                    foreach (var id in Engine.ShopStock)
                    {
                        var iid = id; bool sold = Engine.ShopSold.Contains(id);
                        Add(sold ? $"{data.Items[id].Name}（売り切れ）" : $"買う：{data.Items[id].Name} {Engine.BuyPrice(id)}G", UIKit.Purple, () => Engine.Buy(iid), !sold && S.Gold >= Engine.BuyPrice(id));
                    }
                    Add($"買う：弾薬{data.AmmoPerPickup}発 {Engine.AmmoPackPrice}G", UIKit.Purple, () => Engine.BuyAmmo(), S.Gold >= Engine.AmmoPackPrice);
                    if (!S.BoughtBackpack) Add($"拡張バックパック {data.BackpackPrice}G", UIKit.Purple, () => Engine.BuyBackpack(), S.Gold >= data.BackpackPrice);
                    Add("出発する", UIKit.Blue, Engine.LeaveShelter);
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

        void ChooseWeapon(string weapon, bool boss)
        {
            if (!Engine.NeedsAim(weapon))
            {
                // ロケットランチャーは爆発するので狙わなくてよい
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
