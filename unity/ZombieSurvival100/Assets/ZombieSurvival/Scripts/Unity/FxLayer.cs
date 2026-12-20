// 演出の層：文字を読まなくても「何が起きたか」が見えるようにする
// ・ゾンビ出現：画面が暗転 →「！」が飛び出し、画面が揺れる
// ・アイテム発見：地面から光と一緒にアイテムが浮かび上がる
// ・ハプニング：黄色い警告灯が回る／汚染なら緑のガス、閉じ込めなら鉄格子が落ちてくる
// ・数値の変化：HP・汚染・空腹の横に「-20」などが浮かび、お金はコインが飛んでいく
// 座標は 1920×1080 の画面（左上が 0,0、下向きが +y）
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UnityView
{
    public partial class FxLayer : MonoBehaviour
    {
        class P
        {
            public RectTransform R; public RawImage Img; public Text Txt;
            public Vector2 Pos, Vel, Target; public bool Homing;
            public float T0, Life, Size0, Size1, Grav, Spin, Delay;
            public Color Col;
        }
        readonly List<P> live = new List<P>();
        readonly List<P> poolImg = new List<P>(), poolTxt = new List<P>();
        RectTransform rt;
        RawImage dark, glow, beacon, bars, gasA, gasB, rise;
        Text bang;
        float darkAt = -9, darkDur = 0.5f, darkMax = 0.7f, bangAt = -9, glowAt = -9, beaconAt = -9, barsAt = -9, gasAt = -9, riseAt = -9;
        Color glowCol = Color.white, bangCol = Color.red;
        public static Texture2D Soft, Pixel, Ring;

        public static FxLayer Create(Transform parent)
        {
            var r = UIKit.Fill(UIKit.Rect("Fx", parent));
            var f = r.gameObject.AddComponent<FxLayer>();
            f.rt = r;
            f.Build();
            return f;
        }

        void Build()
        {
            MakeTextures();
            dark = Full("Dark", null, new Color(0, 0, 0, 0));
            gasA = Full("GasA", Soft, new Color(0.3f, 0.9f, 0.35f, 0)); gasA.rectTransform.sizeDelta = new Vector2(1500, 1100);
            gasB = Full("GasB", Soft, new Color(0.3f, 0.9f, 0.35f, 0)); gasB.rectTransform.sizeDelta = new Vector2(1300, 1000);
            glow = Full("Glow", Soft, new Color(1, 1, 1, 0)); glow.rectTransform.sizeDelta = new Vector2(900, 900);
            beacon = Full("Beacon", BeamTexture(), new Color(1, 0.75f, 0.1f, 0)); beacon.rectTransform.sizeDelta = new Vector2(2600, 2600);
            bars = Full("Bars", BarsTexture(), new Color(1, 1, 1, 0)); UIKit.Fill(bars.rectTransform);
            rise = UIKit.Picture(rt, null, "Rise"); Center(rise.rectTransform); rise.enabled = false;
            bang = UIKit.Shadow(UIKit.Label(rt, "!", 260, Color.red, TextAnchor.MiddleCenter, "Bang"));
            Center(bang.rectTransform); bang.rectTransform.sizeDelta = new Vector2(400, 400);
            var o = bang.gameObject.AddComponent<Outline>(); o.effectColor = Color.black; o.effectDistance = new Vector2(6, -6);
            bang.enabled = false;
            BuildHappenings();
            foreach (var g in GetComponentsInChildren<Graphic>()) g.raycastTarget = false; // 演出はクリックを邪魔しない
        }

        RawImage Full(string name, Texture tex, Color c)
        {
            var img = UIKit.Picture(rt, tex, name);
            Center(img.rectTransform); img.rectTransform.sizeDelta = new Vector2(1920, 1080);
            img.color = c; img.raycastTarget = false;
            return img;
        }
        static void Center(RectTransform r) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(960, -540); }
        static Vector2 UI(Vector2 p) => new Vector2(p.x, -p.y);

        // ===== 外から呼ぶ演出 =====
        // ゾンビ出現：暗転 →「！」。強い敵ほど長く・赤く
        public void EnemyIntro(bool strong)
        {
            float now = Time.time;
            darkAt = now; darkDur = strong ? 0.9f : 0.45f; darkMax = strong ? 0.85f : 0.65f;
            bangAt = now + (strong ? 0.25f : 0.08f); bangCol = strong ? UIKit.Hex("#ff2d2d") : UIKit.Hex("#ff4444");
            bang.text = strong ? "!!" : "!";
        }
        public void BossIntro()
        {
            EnemyIntro(true);
            darkDur = 1.6f; darkMax = 0.95f;
            Burst(new Vector2(960, 560), 40, UIKit.Hex("#7f1d1d"), 900, 1.2f, 26, 400);
        }
        // アイテム発見：光が広がり、アイテムが地面から浮かび上がる
        public void ItemReveal(Texture icon)
        {
            glowAt = Time.time; glowCol = UIKit.Hex("#fde68a");
            riseAt = Time.time;
            rise.texture = icon; rise.enabled = icon != null;
            if (icon != null) { float k = Mathf.Min(260f / icon.width, 200f / icon.height); rise.rectTransform.sizeDelta = new Vector2(icon.width * k, icon.height * k); }
            Burst(new Vector2(960, 640), 26, UIKit.Hex("#fef3c7"), 500, 0.9f, 10, -120);
        }
        public const float RiseTime = 0.45f;   // この時間のあとに「取る／捨てる」の箱が開く
        // ハプニング：黄色い警告灯が回る
        public void Warning() { beaconAt = Time.time; }
        // 汚染：緑のガスが立ちこめる
        public void Gas() { gasAt = Time.time; Burst(new Vector2(960, 900), 30, UIKit.Hex("#4ade80"), 260, 1.6f, 40, -160); }
        // 回復：緑の光と、上にのぼる粒
        public void Heal()
        {
            glowAt = Time.time; glowCol = UIKit.Hex("#86efac");
            for (int i = 0; i < 24; i++) Spawn(Pixel, new Vector2(760 + Random.value * 400, 700 + Random.value * 260), new Vector2(Random.Range(-30f, 30f), Random.Range(-260f, -140f)), UIKit.Hex("#4ade80"), 1.1f, 14, 6, 0, Random.value * 0.3f);
        }
        // 閉じ込められた：鉄格子が上から落ちてくる
        public void Locked() { barsAt = Time.time; }
        // お金：コインが真ん中からお金の欄へ飛んでいく
        public void Coins(int n, Vector2 to)
        {
            var tex = UIKit.Tex("UI/icon_coin") ?? Ring;
            for (int i = 0; i < Mathf.Clamp(n, 3, 14); i++)
            {
                var p = Spawn(tex, new Vector2(960, 560), Random.insideUnitCircle * 520, tex == Ring ? UIKit.Yellow : Color.white, 1.1f, 44, 36, 0, i * 0.04f);
                p.Homing = true; p.Target = to;
            }
        }
        // 数値の変化を浮かべる
        public void Float(Vector2 at, string text, Color c)
        {
            P p = poolTxt.Count > 0 ? Take(poolTxt) : NewText();
            p.Txt.text = text; p.Txt.color = c; p.Col = c;
            p.Pos = at; p.Vel = new Vector2(0, -70); p.T0 = Time.time; p.Life = 1.2f; p.Grav = 0; p.Spin = 0; p.Homing = false; p.Delay = 0; p.Size0 = p.Size1 = 1;
            p.R.gameObject.SetActive(true);
            live.Add(p);
        }
        // 粒をまき散らす
        public void Burst(Vector2 at, int n, Color c, float speed, float life, float size, float grav, Texture tex = null)
        {
            for (int i = 0; i < n; i++)
                Spawn(tex ?? Pixel, at, Random.insideUnitCircle.normalized * speed * Random.Range(0.3f, 1f), c, life * Random.Range(0.6f, 1f), size, size * 0.3f, grav, 0);
        }

        // ===== 粒の管理 =====
        P Spawn(Texture tex, Vector2 at, Vector2 vel, Color c, float life, float s0, float s1, float grav, float delay)
        {
            P p = poolImg.Count > 0 ? Take(poolImg) : NewImg();
            p.Img.texture = tex; p.Col = c; p.Img.color = c;
            p.Pos = at; p.Vel = vel; p.T0 = Time.time; p.Life = life; p.Size0 = s0; p.Size1 = s1; p.Grav = grav; p.Delay = delay;
            p.Spin = Random.Range(-360f, 360f); p.Homing = false;
            p.R.gameObject.SetActive(true);
            live.Add(p);
            return p;
        }
        static P Take(List<P> pool) { var p = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); return p; }
        P NewImg()
        {
            var img = UIKit.Picture(rt, null, "P"); img.raycastTarget = false;
            var r = img.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f);
            return new P { R = r, Img = img };
        }
        P NewText()
        {
            var t = UIKit.Shadow(UIKit.Label(rt, "", 34, Color.white, TextAnchor.MiddleCenter, "F")); t.raycastTarget = false;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(220, 50);
            return new P { R = r, Txt = t };
        }

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                float t = now - p.T0 - p.Delay;
                if (t < 0) { p.R.gameObject.SetActive(false); continue; }
                p.R.gameObject.SetActive(true);
                float k = t / p.Life;
                if (k >= 1) { p.R.gameObject.SetActive(false); live.RemoveAt(i); (p.Txt != null ? poolTxt : poolImg).Add(p); continue; }
                if (p.Homing && k > 0.35f) p.Pos = Vector2.Lerp(p.Pos, p.Target, Mathf.Clamp01(dt * 9));
                else { p.Vel += new Vector2(0, p.Grav * dt); p.Vel *= p.Homing ? 0.9f : 1; p.Pos += p.Vel * dt; }
                p.R.anchoredPosition = UI(p.Pos);
                float a = p.Homing ? 1 : 1 - k * k;
                if (p.Txt != null) { var c = p.Col; c.a = k > 0.7f ? (1 - k) / 0.3f : 1; p.Txt.color = c; p.R.localScale = Vector3.one * (k < 0.12f ? 0.6f + k / 0.12f * 0.6f : 1.2f - Mathf.Min(0.2f, k)); }
                else
                {
                    var c = p.Col; c.a *= a; p.Img.color = c;
                    float s = Mathf.Lerp(p.Size0, p.Size1, k);
                    p.R.sizeDelta = new Vector2(s, s);
                    p.R.localRotation = Quaternion.Euler(0, 0, p.Spin * t);
                }
            }

            UpdateHappenings(now);

            // 暗転（ゾンビ出現）
            float dk = (now - darkAt) / darkDur;
            dark.color = new Color(0, 0, 0, dk < 0 || dk > 1 ? 0 : darkMax * (dk < 0.25f ? 1 : 1 - (dk - 0.25f) / 0.75f));
            // 「！」：大きく飛び出して少し縮み、震えて消える
            float bt = now - bangAt;
            bang.enabled = bt >= 0 && bt < 0.75f;
            if (bang.enabled)
            {
                float s = bt < 0.12f ? Mathf.Lerp(2.2f, 0.9f, bt / 0.12f) : bt < 0.2f ? Mathf.Lerp(0.9f, 1f, (bt - 0.12f) / 0.08f) : 1;
                bang.rectTransform.localScale = Vector3.one * s;
                bang.rectTransform.anchoredPosition = new Vector2(960, -430) + Random.insideUnitCircle * (bt < 0.4f ? 8 : 0);
                var c = bangCol; c.a = bt > 0.55f ? (0.75f - bt) / 0.2f : 1; bang.color = c;
            }
            // 光（アイテム・回復）
            float gt = now - glowAt;
            glow.color = new Color(glowCol.r, glowCol.g, glowCol.b, gt < 0.9f ? 0.75f * Mathf.Sin(Mathf.Clamp01(gt / 0.9f) * Mathf.PI) : 0);
            glow.rectTransform.localScale = Vector3.one * (0.4f + Mathf.Clamp01(gt / 0.6f) * 1.1f);
            glow.rectTransform.anchoredPosition = new Vector2(960, -560);
            // 浮かび上がるアイテム
            float rtm = now - riseAt;
            if (rise.enabled)
            {
                if (rtm > RiseTime + 0.15f) rise.enabled = false;
                else
                {
                    float k = Mathf.Clamp01(rtm / RiseTime), e = 1 - Mathf.Pow(1 - k, 3);
                    rise.rectTransform.anchoredPosition = new Vector2(960, -Mathf.Lerp(980, 470, e) + Mathf.Sin(rtm * 18) * 4 * (1 - k));
                    rise.color = new Color(1, 1, 1, rtm > RiseTime ? 1 - (rtm - RiseTime) / 0.15f : Mathf.Min(1, rtm * 6));
                    rise.rectTransform.localRotation = Quaternion.Euler(0, 0, (1 - e) * 25);
                }
            }
            // 警告灯：画面の奥で黄色い光が回る
            float wt = now - beaconAt;
            beacon.color = new Color(1, 0.72f, 0.1f, wt < 1.4f ? 0.38f * (wt < 0.15f ? wt / 0.15f : 1 - (wt - 0.15f) / 1.25f) : 0);
            beacon.rectTransform.localRotation = Quaternion.Euler(0, 0, -wt * 420);
            // ガス：2枚の緑のもやが揺れながら広がって消える
            float gas = now - gasAt;
            float ga = gas < 2.2f ? 0.5f * (gas < 0.3f ? gas / 0.3f : 1 - (gas - 0.3f) / 1.9f) : 0;
            gasA.color = new Color(0.3f, 0.9f, 0.35f, ga); gasB.color = new Color(0.45f, 0.95f, 0.3f, ga * 0.8f);
            gasA.rectTransform.anchoredPosition = new Vector2(760 + Mathf.Sin(gas * 1.7f) * 80, -700 + gas * 60);
            gasB.rectTransform.anchoredPosition = new Vector2(1200 + Mathf.Cos(gas * 1.3f) * 90, -760 + gas * 40);
            gasA.rectTransform.localScale = Vector3.one * (0.8f + gas * 0.3f); gasB.rectTransform.localScale = Vector3.one * (0.7f + gas * 0.35f);
            // 鉄格子：上から落ちて弾み、しばらくして消える
            float lt = now - barsAt;
            bars.enabled = lt < 1.8f;
            if (bars.enabled)
            {
                float k = Mathf.Clamp01(lt / 0.22f);
                float y = lt < 0.22f ? Mathf.Lerp(1080, 0, k * k) : lt < 0.4f ? -Mathf.Sin((lt - 0.22f) / 0.18f * Mathf.PI) * 40 : 0;
                bars.rectTransform.anchoredPosition = new Vector2(0, -y);
                bars.color = new Color(1, 1, 1, lt > 1.3f ? (1.8f - lt) / 0.5f : 1);
            }
        }

        public bool JoltingOld(float now) => now - darkAt < 0.3f || (now - barsAt > 0.2f && now - barsAt < 0.45f);

        // ===== コードで作る画像 =====
        static void MakeTextures()
        {
            if (Soft != null) return;
            int n = 64;
            Soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Ring = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d) * 255));
                }
            Soft.SetPixels32(px); Soft.Apply();
            var rp = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8));
                    rp[y * 16 + x] = d < 7 ? (d > 5 ? new Color32(160, 110, 10, 255) : new Color32(255, 220, 60, 255)) : new Color32(0, 0, 0, 0);
                }
            Ring.SetPixels32(rp); Ring.Apply();
            Pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Pixel.SetPixels32(new[] { new Color32(255, 255, 255, 255) }); Pixel.Apply();
        }

        // 警告灯の光の帯（真ん中から2方向に伸びる）
        static Texture2D BeamTexture()
        {
            int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n / 2 + 0.5f, dy = y - n / 2 + 0.5f;
                    float ang = Mathf.Abs(Mathf.Atan2(dy, dx));                 // 0〜π
                    float a = Mathf.Min(ang, Mathf.PI - ang);                    // 横向きの帯
                    float k = Mathf.Clamp01(1 - a / 0.32f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(k * k * Mathf.Clamp01(1.1f - r) * 255));
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        // 鉄格子
        static Texture2D BarsTexture()
        {
            int w = 192, h = 108; var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int m = x % 24;
                    bool bar = m >= 9 && m <= 14, edge = m == 9 || m == 14;
                    bool cross = (y >= 14 && y <= 18) || (y >= 88 && y <= 92);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (cross) c = new Color32(52, 50, 58, 255);
                    if (bar) c = edge ? new Color32(30, 28, 34, 255) : new Color32((byte)(70 + (m == 11 ? 40 : 0)), (byte)(68 + (m == 11 ? 40 : 0)), (byte)(78 + (m == 11 ? 40 : 0)), 255);
                    px[y * w + x] = c;
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }
    }
}
