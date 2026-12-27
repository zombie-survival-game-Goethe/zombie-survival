// 一人称視点の画面：背景・敵・構えた武器・照準・命中表示・やられた時の演出
// 中の計算はブラウザ版と同じ 480×320 の仮想画面で行い、表示の大きさに合わせて拡大する
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public class FpsView : MonoBehaviour, IPointerDownHandler
    {
        GameController ctl;
        GameEngine G => ctl.Engine;
        RectTransform content;            // 揺れ・倒れこみで動かす中身
        RawImage bg, bgNew, weapon, crosshair, vignette, flash, zombieTint;
        float walkPhase, walkTime; // 前に歩く演出（0〜1をくり返す）
        float walkStart = -9, walkEnd = -9;  // 「先へ進む」を押した時だけ歩く
        float joltAt = -9, joltPow, joltDur = 0.35f;
        readonly List<RawImage> enemyImgs = new List<RawImage>();
        readonly List<RawImage> dyingImgs = new List<RawImage>();
        Text hitText, topText, centerText;
        RectTransform itemsRow;
        float scale;                      // 仮想画面1ピクセル → 表示のピクセル数

        Enemy lastEnemy; bool lastBoss;
        float encounterStart, hurtAt = -9, shotAt = -9, killAt = -9, deathAt = -1, flashAt = -9;
        AimZone shotZone; Vector2 shotPos;
        public Box? BodyBox { get; private set; }
        public Texture CurrentBg => bg != null ? bg.texture : null;
        public Texture CrosshairTex => crosshair != null ? crosshair.texture : null;
        string itemsKey;

        public static FpsView Create(Transform parent, GameController ctl, float x, float y, float w, float h)
        {
            var r = UIKit.Place(UIKit.Rect("FpsView", parent), x, y, w, h);
            r.gameObject.AddComponent<RectMask2D>();
            var v = r.gameObject.AddComponent<FpsView>();
            v.ctl = ctl;
            v.scale = w / (float)Aim.ViewW;
            v.Build(r);
            return v;
        }

        void Build(RectTransform root)
        {
            var back = root.gameObject.AddComponent<Image>(); // クリックを受け取るための下地
            back.color = Color.black;

            content = UIKit.Fill(UIKit.Rect("Content", root));
            content.pivot = new Vector2(0.5f, 0.5f);
            // 背景は2枚重ね：奥の1枚がじわじわ大きくなり、上の1枚が等倍から薄く出てきて入れ替わる → ずっと前に進んで見える
            bg = UIKit.Picture(content, null, "Background"); UIKit.Fill(bg.rectTransform, -24);
            bgNew = UIKit.Picture(content, null, "BackgroundNext"); UIKit.Fill(bgNew.rectTransform, -24);
            foreach (var b in new[] { bg, bgNew }) b.rectTransform.pivot = new Vector2(0.5f, VanishY);

            for (int i = 0; i < 5; i++) { enemyImgs.Add(MakeVirtual("Enemy" + i)); dyingImgs.Add(MakeVirtual("Dying" + i)); }

            itemsRow = UIKit.Rect("FoundItems", content);
            UIKit.Place(itemsRow, 0, 190 * scale, (float)Aim.ViewW * scale, 110 * scale);
            var hl = itemsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 30; hl.childControlWidth = hl.childControlHeight = false;

            weapon = MakeVirtual("Weapon");
            zombieTint = UIKit.Picture(content, null, "ZombieTint"); UIKit.Fill(zombieTint.rectTransform, -40);
            zombieTint.color = new Color(0.2f, 0.9f, 0.3f, 0);

            crosshair = MakeVirtual("Crosshair");
            crosshair.texture = CrosshairTexture();
            hitText = UIKit.Shadow(UIKit.Label(content, "", 40, Color.white, TextAnchor.MiddleCenter, "Hit"));
            UIKit.Place(hitText.rectTransform, 0, 0, 400, 60);
            hitText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            flash = UIKit.Picture(root, null, "Flash"); UIKit.Fill(flash.rectTransform); flash.color = new Color(1, 0.95f, 0.7f, 0);
            vignette = UIKit.Picture(root, VignetteTexture(), "Hurt"); UIKit.Fill(vignette.rectTransform); vignette.color = new Color(1, 0, 0, 0);

            topText = UIKit.Shadow(UIKit.Label(root, "", 28, Color.white, TextAnchor.UpperLeft, "Top"));
            UIKit.Fill(topText.rectTransform, 18);
            centerText = UIKit.Shadow(UIKit.Label(root, "", 64, UIKit.Yellow, TextAnchor.MiddleCenter, "Center"));
            UIKit.Fill(centerText.rectTransform);
        }

        RawImage MakeVirtual(string name)
        {
            var img = UIKit.Picture(content, null, name);
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
            img.enabled = false;
            return img;
        }

        void PutVirtual(RawImage img, Texture tex, Box b)
        {
            img.texture = tex; img.enabled = tex != null;
            img.rectTransform.anchoredPosition = new Vector2(Mathf.Round((float)b.X * scale), -Mathf.Round((float)b.Y * scale));
            img.rectTransform.sizeDelta = new Vector2((float)b.W * scale, (float)b.H * scale);
        }

        // ===== 外から呼ばれる合図 =====
        public void OnFx(GameFx fx)
        {
            float now = Time.time;
            switch (fx)
            {
                case GameFx.PlayerHurt: hurtAt = now; break;
                case GameFx.Shoot: flashAt = now; break;
                case GameFx.EnemyKilled: case GameFx.BossKilled: StartDying(); killAt = now; break;
                case GameFx.Death: deathAt = now; break;
            }
        }
        public void ShowShot(AimZone zone, double x, double y) { shotAt = Time.time; shotZone = zone; shotPos = new Vector2((float)x, (float)y); }
        // 「先へ進む」を押した：dur 秒だけ前へ歩く（ゆっくり歩き出して、止まる）
        public void StartWalk(float dur) { walkStart = Time.time; walkEnd = Time.time + dur; }

        // ===== セーフルームの扉を開けて外に出る演出 =====
        // 扉に向かって近づきながら、扉の真ん中から外の光が広がり、画面が白くなったら外へ
        float doorStart = -1, whiteStart = -1; const float DoorDur = 1.6f;
        Rect doorArea; System.Action doorDone; RawImage doorLight; Image whiteOut;
        public bool DoorOpening => doorStart > 0;
        public void StartDoorExit(Rect door, System.Action done)
        {
            if (doorLight == null)
            {
                doorLight = UIKit.Picture(bg.rectTransform, null, "DoorLight"); doorLight.raycastTarget = false;
                whiteOut = UIKit.Panel(transform, "WhiteOut", new Color(1, 0.97f, 0.88f, 0), false); UIKit.Fill(whiteOut.rectTransform); whiteOut.raycastTarget = false;
            }
            doorArea = door; doorDone = done; doorStart = Time.time; whiteStart = -1;
            whiteOut.transform.SetAsLastSibling();
        }
        void UpdateDoor(float now)
        {
            if (doorLight == null) return;
            if (doorStart > 0)
            {
                float t = Mathf.Clamp01((now - doorStart) / DoorDur), e = t * t * (3 - 2 * t);
                // 扉の真ん中に向かって近づく
                var c = new Vector2(doorArea.center.x, 1 - doorArea.center.y);
                bg.rectTransform.pivot = Vector2.Lerp(new Vector2(0.5f, VanishY), c, Mathf.Clamp01(t * 2));
                bg.rectTransform.localScale = Vector3.one * (1 + WalkZoom) * (1 + 1.8f * e);
                bgNew.color = new Color(1, 1, 1, 0);
                // 扉が真ん中から開いて、外の光がもれる
                float open = Mathf.Clamp01((t - 0.12f) / 0.45f);
                float half = doorArea.width / 2 * open;
                var r = doorLight.rectTransform;
                r.anchorMin = new Vector2(doorArea.center.x - half, 1 - doorArea.yMax); r.anchorMax = new Vector2(doorArea.center.x + half, 1 - doorArea.yMin);
                r.offsetMin = r.offsetMax = Vector2.zero;
                doorLight.color = new Color(1, 0.96f, 0.82f, open > 0 ? 0.95f : 0);
                whiteOut.color = new Color(1, 0.97f, 0.88f, Mathf.Clamp01((t - 0.62f) / 0.38f));
                if (t >= 1)
                {
                    doorStart = -1; whiteStart = now;
                    doorLight.color = new Color(1, 1, 1, 0);
                    bg.rectTransform.pivot = new Vector2(0.5f, VanishY);
                    var d = doorDone; doorDone = null; d?.Invoke();
                }
            }
            else if (whiteStart > 0)
            {
                float a = 1 - Mathf.Clamp01((now - whiteStart) / 0.6f);   // 外の景色が白い光の中から見えてくる
                whiteOut.color = new Color(1, 0.97f, 0.88f, a);
                if (a <= 0) whiteStart = -1;
            }
        }
        public bool Walking => Time.time < walkEnd;
        public RectTransform BgRect => bg.rectTransform;   // セーフルームの押せる場所は背景の絵に重ねる
        public void Jolt(float pow, float dur = 0.35f) { joltAt = Time.time; joltPow = pow; joltDur = dur; }
        public void ResetRun() { walkEnd = -9; deathAt = -1; lastEnemy = null; lastBoss = false; foreach (var d in dyingImgs) d.enabled = false; }

        void StartDying()
        {
            for (int i = 0; i < enemyImgs.Count; i++)
            {
                dyingImgs[i].texture = enemyImgs[i].texture;
                dyingImgs[i].enabled = enemyImgs[i].enabled;
                dyingImgs[i].rectTransform.anchoredPosition = enemyImgs[i].rectTransform.anchoredPosition;
                dyingImgs[i].rectTransform.sizeDelta = enemyImgs[i].rectTransform.sizeDelta;
            }
        }

        public void OnPointerDown(PointerEventData e) => ctl.FireAim();

        // ===== 毎フレーム =====
        void Update()
        {
            if (G == null || G.S.Status == Status.Title) return;
            var S = G.S;
            float now = Time.time;

            // 背景：ステージ（拠点ではセーフルーム、ボス戦は脱出地点）
            string bgKey = S.Status == Status.Shelter ? "bg_shelter" : Ctl.BgKeys[S.Status == Status.Boss ? 9 : S.StageIndex];
            var bgTex = UIKit.Tex("Walk/" + bgKey) ?? UIKit.Tex("Backgrounds/" + bgKey) ?? UIKit.Tex("Side/" + (S.Status == Status.Boss ? 9 : S.StageIndex));
            bg.texture = bgTex; bgNew.texture = bgTex;
            bool walking = now < walkEnd && deathAt < 0;
            // 歩く速さ：歩き出しと止まる所はゆっくり（0→1→0）
            float wk = walking ? Mathf.Clamp01((now - walkStart) / (walkEnd - walkStart)) : 0;
            float speed = walking ? Mathf.Sin(wk * Mathf.PI) * WalkBoost : 0;
            // 1回の「進む」でちょうど1区切り（奥の景色が手前に来る）進む。止まった時は必ず絵が1枚に重なる
            walkPhase = walking ? (1 - Mathf.Cos(wk * Mathf.PI)) / 2 : 0;
            if (walking) walkTime += Time.deltaTime * Mathf.Max(0.35f, speed);
            float p = walkPhase;
            bg.rectTransform.localScale = Vector3.one * (1 + WalkZoom * (1 + p));
            bgNew.rectTransform.localScale = Vector3.one * (1 + WalkZoom * p);
            bgNew.color = new Color(1, 1, 1, p);
            // 歩く揺れ：一歩ごとに上下、二歩で左右
            float step = walking ? walkTime * StepsPerSec * Mathf.PI : 0;
            float amp = Mathf.Clamp01(speed);
            Vector2 bob = walking ? new Vector2(Mathf.Sin(step) * 3 * amp, (-Mathf.Abs(Mathf.Cos(step)) * 5 + 2.5f) * amp) + new Vector2(0, Mathf.Sin(now * 1.3f) * 4 * (1 - amp))
                                  : new Vector2(0, Mathf.Sin(now * 1.3f) * 4); // 立ち止まっている時は息づかいだけ
            bg.rectTransform.anchoredPosition = bob; bgNew.rectTransform.anchoredPosition = bob;
            walkBob = bob;
            UpdateDoor(now);

            // 敵
            bool boss = S.Status == Status.Boss;
            bool fighting = S.Status == Status.Encounter || boss || (S.Status == Status.GameOver && (lastEnemy != null || lastBoss));
            if ((S.Status == Status.Encounter && S.CurrentEnemy != lastEnemy) || (boss && !lastBoss))
            { encounterStart = now; lastEnemy = S.CurrentEnemy; lastBoss = boss; }
            if (!fighting && S.Status != Status.GameOver) { lastEnemy = null; lastBoss = false; }
            DrawEnemies(fighting ? (boss || lastBoss ? "boss" : lastEnemy?.Type) : null, now);

            // 倒した敵：白く光って沈みながら消える
            float kt = now - killAt;
            for (int i = 0; i < dyingImgs.Count; i++)
            {
                var d = dyingImgs[i];
                if (!d.enabled) continue;
                if (kt > 0.7f) { d.enabled = false; continue; }
                d.color = kt < 0.08f ? new Color(3, 3, 3, 1) : new Color(1, 0.6f, 0.6f, 1 - kt / 0.7f);
                d.rectTransform.anchoredPosition += new Vector2(0, -Time.deltaTime * 120);
            }

            DrawWeapon(now);
            // 見つけたアイテムは GameController の真ん中の箱に出す

            // 照準と命中表示
            var am = ctl.Aimer;
            bool fightNow = (S.Status == Status.Encounter || S.Status == Status.Boss) && deathAt < 0; // 照準は戦闘中だけ
            crosshair.enabled = fightNow;
            if (am != null && fightNow)
            {
                // 狙っている間：照準が画面の上を動きまわる。頭に重なると赤く、体なら黄色
                var z = Aim.Zone(am.X, am.Y, BodyBox, am.BossMode);
                crosshair.color = z == AimZone.Crit || z == AimZone.Head ? UIKit.Hex("#ff4d4d") : z == AimZone.Body ? UIKit.Hex("#fde68a") : Color.white;
                float pulse = z == AimZone.Head || z == AimZone.Crit ? 1.25f : 1f;
                PutVirtual(crosshair, crosshair.texture, new Box(am.X - 14 * pulse, am.Y - 14 * pulse, 28 * pulse, 28 * pulse));
            }
            else if (fightNow) { crosshair.color = new Color(1, 1, 1, 0.55f); PutVirtual(crosshair, crosshair.texture, new Box(Aim.ViewW / 2 - 12, Aim.ViewH / 2 - 12, 24, 24)); }
            float st = now - shotAt;
            hitText.enabled = st < 0.7f;
            if (hitText.enabled)
            {
                hitText.text = shotZone == AimZone.Crit ? "CRITICAL!" : shotZone == AimZone.Head ? "HEADSHOT!" : shotZone == AimZone.Miss ? "MISS" : "HIT";
                hitText.color = shotZone == AimZone.Crit ? UIKit.Hex("#fbbf24") : shotZone == AimZone.Head ? UIKit.Hex("#f87171") : shotZone == AimZone.Miss ? UIKit.Hex("#cbd5e1") : UIKit.Hex("#fde68a");
                var c = hitText.color; c.a = Mathf.Min(1, (0.7f - st) / 0.25f); hitText.color = c;
                hitText.rectTransform.anchoredPosition = new Vector2(shotPos.x * scale, -(shotPos.y - 18 - st * 30) * scale);
            }

            // 発砲の光・攻撃を受けた時の赤いふちと揺れ
            float ft = now - flashAt;
            flash.color = new Color(1, 0.95f, 0.7f, ft < 0.06f ? 0.35f : 0);
            float ht = now - hurtAt;
            vignette.color = new Color(1, 0, 0, ht < 0.6f ? 0.85f * (1 - ht / 0.6f) : 0);
            Vector2 shake = ht < 0.3f ? Random.insideUnitCircle * 14 * (1 - ht / 0.3f) : Vector2.zero;
            float jt = now - joltAt;
            if (jt < joltDur) shake += Random.insideUnitCircle * joltPow * (1 - jt / joltDur);
            // 大きい敵が近づいてくる時：一歩ごとに地面が揺れる
            string heavy = lastBoss ? "boss" : lastEnemy?.Type;
            if (fighting && (heavy == "brute" || heavy == "titan" || heavy == "boss"))
            {
                float et = now - encounterStart, stepT = 0.42f;
                if (et < stepT * 4) { float ph = (et % stepT) / stepT; if (ph < 0.15f) shake += new Vector2(0, -Mathf.Sin(ph / 0.15f * Mathf.PI) * 10); }
            }

            // やられた時：横に倒れこんで地面に落ちる。汚染なら緑に染まって起き上がる（ゾンビ化）
            float rot = 0, drop = 0;
            zombieTint.color = new Color(0.2f, 0.9f, 0.3f, 0);
            if (deathAt >= 0)
            {
                float t = now - deathAt, k = Mathf.Clamp01(t / 0.9f), e = 1 - Mathf.Pow(1 - k, 3);
                rot = 75 * e; drop = 260 * e;
                if (S.Death == DeathCause.Infection && t > 1.3f)
                {
                    float z = Mathf.Clamp01((t - 1.3f) / 0.8f);
                    rot = Mathf.Lerp(75, 0, z); drop = Mathf.Lerp(260, -20, z);
                    zombieTint.color = new Color(0.2f, 0.9f, 0.3f, 0.45f * z);
                }
            }
            content.localRotation = Quaternion.Euler(0, 0, rot);
            content.anchoredPosition = shake + new Vector2(0, -drop);

            // 画面の上の文字
            topText.text = ""; // 敵の情報は GameController の HUD に出す
            centerText.text = S.Status == Status.Clear ? "ESCAPED!" : "";   // セーフルームは部屋の絵そのものを見せる
        }

        public string TopLine()
        {
            var S = G.S;
            if (S.Status == Status.Encounter && S.CurrentEnemy != null)
                {
                    var wpn = ctl.Aimer?.Weapon ?? ctl.Equipped;   // 今持っている武器で、あと何発か
                    int body = wpn != null && G.CanUseWeapon(wpn) ? G.ShotsLeft(wpn) : 0, head = wpn != null && G.CanUseWeapon(wpn) ? G.ShotsLeft(wpn, AimZone.Head) : 0;
                    string left = body > 1 ? (head < body ? $"  あと 頭{head}発／体{body}発" : $"  あと{body}発") : "";
                    return $"{S.CurrentEnemy.Def.Name}" + left + $"\n<size=22>逃走成功率 {Mathf.RoundToInt((float)G.FleeChance * 100)}%</size>";
                }
            if (S.Status == Status.Boss && S.Boss != null)
                return $"{G.Data.Boss.Name}  HP {S.Boss.Hp}/{S.Boss.MaxHp}\n<size=22>次の攻撃：{S.Boss.NextAttack.Name}（{S.Boss.NextAttack.Desc}）</size>";
            return "";
        }

        void DrawEnemies(string type, float now)
        {
            foreach (var e in enemyImgs) e.enabled = false;
            BodyBox = null;
            if (type == null) return;
            var cfg = G.Data.EnemyView.TryGetValue(type, out var c) ? c : G.Data.EnemyView["normal"];
            float et = now - encounterStart;
            Aim.EnemyLayout(cfg, et * EntranceSpeed(type), now, out double cx, out double foot, out double h);

            var tex = EnemyTex(type, out bool own);
            if (type == "horde" && !own)
            {
                var t1 = EnemyTex("normal", out _);
                for (int i = 0; i < Aim.HordeSpots.Length; i++)
                {
                    var s = Aim.HordeSpots[i];
                    // 大群：1体ずつ霧の中から現れる
                    float appear = Mathf.Clamp01((et - (4 - i) * 0.14f) / 0.25f);
                    if (appear <= 0) continue;
                    BodyBox = Box.Union(BodyBox, Draw(enemyImgs[i], t1, cx + s[0] * h / 200, foot + s[1], h * s[2]));
                    enemyImgs[i].color = new Color(appear, appear, appear, appear);
                }
                return;
            }
            BodyBox = Draw(enemyImgs[4], tex, cx, foot, h);
            var im = enemyImgs[4];
            if (type == "mutant" && et < 0.6f) im.enabled = ((int)(et * 30)) % 3 != 0;           // 変異体：ちらつきながら現れる
            else if (type == "runner" && et < 0.25f) im.color = new Color(1, 0.6f, 0.6f, 1);       // 走ってくる：赤くぶれる
            else if (type == "spreader") im.color = Color.Lerp(Color.white, UIKit.Hex("#bbf7d0"), 0.5f + 0.5f * Mathf.Sin(now * 4)); // 汚染をまく：緑っぽく脈打つ
            if (et < 0.12f) im.color = new Color(0.1f, 0.1f, 0.1f, 1);                             // 最初は影だけ
        }

        // 敵ごとの出てくる速さ（走る敵は一瞬で、大きい敵はのっそり）
        static float EntranceSpeed(string type) => type == "runner" ? 2.4f : type == "brute" || type == "titan" ? 0.45f : type == "boss" ? 0.35f : type == "mutant" ? 1.4f : 1f;

        Box? Draw(RawImage img, Texture2D tex, double cx, double foot, double h)
        {
            if (tex == null) return null;
            var whole = Aim.PlaceSprite(tex.width, tex.height, UIKit.Bounds(tex), cx, foot, h, out var body);
            PutVirtual(img, tex, whole);
            img.color = Color.white;
            return body;
        }

        // FPS用の正面の絵（Art/Enemies/en_*）があれば使い、無ければ横向きのドット絵（Art/EnemiesSide/en_*）を大きくして使う
        public static Texture2D EnemyTex(string type, out bool own)
        {
            string key = type == "normal" ? "zombie" : type;
            var t = UIKit.Tex("Enemies/en_" + key);
            own = t != null;
            return t ?? UIKit.Tex("EnemiesSide/en_" + type) ?? UIKit.Tex("EnemiesSide/en_normal");
        }

        void DrawWeapon(float now)
        {
            var S = G.S;
            bool show = (S.Status == Status.Encounter || S.Status == Status.Boss || S.Status == Status.Explore) && deathAt < 0; // 歩いている間も武器を構える
            if (!show) { weapon.enabled = false; return; }
            string w = ctl.Aimer?.Weapon ?? ctl.Equipped;   // 右下で選んで持っている武器
            string key = w == "handgun" ? "wp_handgun" : w == "shotgun" ? "wp_shotgun" : w == "rocket_launcher" ? "wp_rocket" : w == "crowbar" ? "wp_crowbar" : "wp_fists";
            var tex = UIKit.Tex("Weapons/" + key);
            // 撃った反動：一瞬下がって戻る（ロケットは大きく）
            float kt = now - flashAt, kickPow = w == "rocket_launcher" ? 26 : w == "shotgun" ? 18 : 10;
            float kick = kt < 0.18f ? kickPow * (1 - kt / 0.18f) : 0;
            float bob = Mathf.Sin(now * 2.2f) * 3 - walkBob.y * 0.6f;
            // 武器の絵は画面いっぱいの大きさ（手が画面の端から入ってくる絵）で、透明な部分に背景が見える
            // ロケットは大きいので少し右下へ（真ん中の敵が隠れないように）
            float ox = 0, oy = 0; // どの武器の絵も、右下に持った構図でそろえてある
            if (tex != null) PutVirtual(weapon, tex, new Box(-12 + ox + walkBob.x * 0.8 + kick * 0.4, -10 + oy + bob + kick, Aim.ViewW + 24, Aim.ViewH + 20));
            else
            {
                // 武器の絵がまだ無い時は、カバンのアイコンを大きくして右下に出す
                var icon = w != null ? UIKit.Tex("Items/" + w) : null;
                if (icon == null) { weapon.enabled = false; return; }
                double ww = 150, hh = ww * icon.height / icon.width;
                PutVirtual(weapon, icon, new Box(310, 320 - hh + 10 + bob + kick, ww, hh));
            }
            weapon.transform.SetAsLastSibling();
            crosshair.transform.SetAsLastSibling();
            hitText.transform.SetAsLastSibling();
        }

        void DrawFoundItems()
        {
            var S = G.S;
            string key = S.Status == Status.ItemFound ? string.Join(",", S.FoundItems.ConvertAll(f => f.Id)) : "";
            if (key == itemsKey) return;
            itemsKey = key;
            UIKit.Clear(itemsRow);
            if (key == "") return;
            foreach (var f in S.FoundItems)
            {
                var tex = UIKit.Tex("Items/" + f.Id);
                if (tex == null) continue;
                var p = UIKit.Picture(itemsRow, tex, f.Id);
                float s = Mathf.Min(70 * scale / tex.height, 120 * scale / tex.width);
                p.rectTransform.sizeDelta = new Vector2(tex.width * s, tex.height * s);
            }
        }

        // ===== コードで作る画像 =====
        static Texture2D CrosshairTexture()
        {
            int n = 48; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n / 2 + 0.5f, dy = y - n / 2 + 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = Mathf.Abs(d - 13) < 1.2f, ringEdge = Mathf.Abs(d - 13) < 2.4f;
                    bool tick = (Mathf.Abs(dx) < 1.1f && Mathf.Abs(dy) > 6 && Mathf.Abs(dy) < 22) || (Mathf.Abs(dy) < 1.1f && Mathf.Abs(dx) > 6 && Mathf.Abs(dx) < 22);
                    bool tickEdge = (Mathf.Abs(dx) < 2.2f && Mathf.Abs(dy) > 5 && Mathf.Abs(dy) < 23) || (Mathf.Abs(dy) < 2.2f && Mathf.Abs(dx) > 5 && Mathf.Abs(dx) < 23);
                    bool dot = Mathf.Abs(dx) < 1.6f && Mathf.Abs(dy) < 1.6f;
                    px[y * n + x] = ring || tick || dot ? new Color32(255, 255, 255, 255) : ringEdge || tickEdge ? new Color32(0, 0, 0, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        static Texture2D VignetteTexture()
        {
            int w = 96, h = 64; var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2 - 1, dy = (y + 0.5f) / h * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    byte a = (byte)(Mathf.Clamp01((d - 0.45f) / 0.55f) * 255);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        // 歩きの速さ・ズームの強さ・消失点（道の先）の高さ。絵に合わせて調整する
        const float WalkPeriod = 5.5f, WalkZoom = 0.12f, StepsPerSec = 1.3f, VanishY = 0.55f, WalkBoost = 1.6f;
        public const float WalkTime = 2.2f; // 1回の「進む」で歩く時間
        Vector2 walkBob;

        static class Ctl
        {
            public static readonly string[] BgKeys = { "bg_01_farm", "bg_02_town", "bg_03_school", "bg_04_police", "bg_05_hospital",
                "bg_06_mall", "bg_07_airport", "bg_08_mansion", "bg_09_prison", "bg_10_extraction" };
        }
    }

    static class OwnedExt
    {
        public static string FirstOrDefaultOwned(this string[] ids, GameState s)
        {
            foreach (var id in ids) if (s.Has(id)) return id;
            return null;
        }
    }
}
