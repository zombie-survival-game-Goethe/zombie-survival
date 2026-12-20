// ハプニングごとの専用演出（見ただけで何が起きたかわかるように）
//  explosion   ガス爆発：白い閃光 → 火の玉がふくらむ → 衝撃波の輪 → 破片と火の粉 → 黒煙
//  chem        薬品爆発：緑の閃光 → 毒ガスがもくもく広がる（chem_masked はガスマスク越しに見える）
//  trap        トラバサミ：下から鉄の歯が「ガチン」と閉じる
//  slash       ブービートラップ：刃が画面を横切り、赤い切り傷が残る
//  siren       警報：赤と青の回転灯が回り、画面のふちが赤・青に点滅する
//  glass       ガラス：画面にヒビが走り、破片が落ちる
//  shutter     防火シャッター：上から落ちてきて道をふさぐ（選んでいる間は下りたまま）
//  pry         バールでこじ開ける：火花が散る
//  rustle      畑の物音：草が揺れ、葉っぱが舞う
//  scream      襲われている生存者：赤い光が何度も明滅する
//  quake       タイタン：画面が大きく揺れ、天井から砂ぼこりが落ちる
//  （選択肢が出ている間は、まわりが暗くなり真ん中だけ照らされる＝「何かある」）
using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UnityView
{
    public partial class FxLayer
    {
        RawImage white, tint, fire1, fire2, wave, jawL, jawR, slash, slashScar, sirenR, sirenB, edge, crack, mask, shutter, spot;
        float explodeAt = -9, chemAt = -9, jawAt = -9, slashAt = -9, sirenAt = -9, crackAt = -9, shutterAt = -9, shutterUpAt = -9, screamAt = -9, quakeAt = -9;
        bool chemMasked;
        float spotA;
        public bool Focus;          // 選択肢が出ている間 true（GameController が毎フレーム入れる）
        public bool HoldShutter;    // シャッターのハプニングで選んでいる間 true
        Vector2 crackPos;
        static Texture2D RingTex, JawTex, CrackTex, MaskTex, ShutterTex, SpotTex;
        // 絵（Art/Fx/）があれば使い、無ければコードで描いた形で代わりにする
        static Texture2D ArtBoom => UIKit.Tex("Fx/fx_explosion");
        static Texture2D ArtSmoke => UIKit.Tex("Fx/fx_smoke");
        static Texture2D ArtGas => UIKit.Tex("Fx/fx_gas");
        static Texture2D ArtSlash => UIKit.Tex("Fx/fx_slash");
        static Texture2D ArtTrap => UIKit.Tex("Fx/fx_trap");

        void BuildHappenings()
        {
            MakeHappeningTextures();
            spot = Full("Spot", SpotTex, new Color(0, 0, 0, 0)); UIKit.Fill(spot.rectTransform);
            fire2 = Full("Fire2", Soft, new Color(1, 0.5f, 0.1f, 0));
            fire1 = Full("Fire1", Soft, new Color(1, 0.9f, 0.6f, 0));
            wave = Full("Shockwave", RingTex, new Color(1, 0.9f, 0.7f, 0));
            jawL = Full("JawL", JawTex, Color.white); jawL.enabled = false;
            jawR = Full("JawR", JawTex, Color.white); jawR.enabled = false;
            jawR.rectTransform.localScale = new Vector3(1, -1, 1);   // 上あご（歯が下向き）
            slashScar = Full("SlashScar", Pixel, new Color(0.7f, 0, 0, 0));
            slash = Full("Slash", Soft, new Color(1, 1, 1, 0));
            crack = Full("Crack", CrackTex, new Color(1, 1, 1, 0));
            shutter = Full("Shutter", ShutterTex, Color.white); UIKit.Fill(shutter.rectTransform); shutter.enabled = false;
            sirenR = Full("SirenRed", BeamTexture(), new Color(1, 0.1f, 0.1f, 0)); sirenR.rectTransform.sizeDelta = new Vector2(2600, 2600);
            sirenB = Full("SirenBlue", BeamTexture(), new Color(0.15f, 0.35f, 1, 0)); sirenB.rectTransform.sizeDelta = new Vector2(2600, 2600);
            edge = Full("EdgePulse", VignetteTex(), new Color(1, 0, 0, 0)); UIKit.Fill(edge.rectTransform);
            mask = Full("GasMask", MaskTex, new Color(1, 1, 1, 0)); UIKit.Fill(mask.rectTransform);
            tint = Full("Tint", Pixel, new Color(1, 0.5f, 0, 0)); UIKit.Fill(tint.rectTransform);
            white = Full("WhiteFlash", Pixel, new Color(1, 1, 1, 0)); UIKit.Fill(white.rectTransform);
        }

        // ===== 合図 → 演出 =====
        public void Happening(string kind)
        {
            float now = Time.time;
            switch (kind)
            {
                case "explosion":
                    explodeAt = now;
                    fire1.texture = ArtBoom ?? Soft; fire2.texture = ArtBoom != null ? (Texture)ArtBoom : Soft;
                    Burst(new Vector2(560, 540), 50, UIKit.Hex("#1c1917"), 1500, 1.3f, 16, 1600);      // 破片
                    Burst(new Vector2(560, 540), 40, UIKit.Hex("#fb923c"), 900, 1.6f, 9, -200);        // 火の粉
                    for (int i = 0; i < 14; i++)                                                       // 黒煙（遅れてもくもく）
                        Spawn(ArtSmoke ?? Soft, new Vector2(460 + Random.value * 260, 560 + Random.value * 80), new Vector2(Random.Range(-40f, 60f), Random.Range(-140f, -60f)),
                              ArtSmoke != null ? new Color(1, 1, 1, 0.85f) : new Color(0.12f, 0.1f, 0.1f, 0.8f), 2.6f, ArtSmoke != null ? 160 : 120, ArtSmoke != null ? 460 : 520, -20, 0.25f + i * 0.04f).Spin *= 0.15f;
                    break;
                case "chem":
                case "chem_masked":
                    chemAt = now; chemMasked = kind == "chem_masked";
                    Gas();
                    for (int i = 0; i < 18; i++)
                        Spawn(ArtGas ?? Soft, new Vector2(Random.Range(200f, 1720f), Random.Range(700f, 1000f)), new Vector2(Random.Range(-60f, 60f), Random.Range(-120f, -40f)),
                              ArtGas != null ? new Color(1, 1, 1, 0.7f) : new Color(0.35f, 0.95f, 0.3f, 0.55f), 3f, ArtGas != null ? 240 : 200, ArtGas != null ? 620 : 760, 0, i * 0.05f).Spin *= 0.1f;
                    Burst(new Vector2(960, 620), 40, UIKit.Hex("#bef264"), 700, 1.2f, 12, -100);
                    break;
                case "trap":
                    jawAt = now;
                    if (ArtTrap != null) jawL.texture = jawR.texture = ArtTrap;
                    for (int i = 0; i < 26; i++)   // 噛み合った瞬間の火花（0.25秒遅れ）
                        Spawn(Pixel, new Vector2(Random.Range(500f, 1420f), 710), Random.insideUnitCircle * 900, UIKit.Hex("#fde68a"), 0.6f, 16, 4, 1400, 0.25f);
                    break;
                case "slash":
                    slashAt = now;
                    slash.texture = ArtSlash ?? Soft;
                    break;
                case "siren":
                    sirenAt = now;
                    break;
                case "glass":
                    crackAt = now; crackPos = new Vector2(Random.Range(700f, 1220f), Random.Range(380f, 600f));
                    crack.rectTransform.anchoredPosition = new Vector2(crackPos.x, -crackPos.y);
                    crack.rectTransform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                    for (int i = 0; i < 60; i++)
                        Spawn(Pixel, crackPos + Random.insideUnitCircle * 60, new Vector2(Random.Range(-260f, 260f), Random.Range(-300f, 50f)),
                              new Color(0.75f, 0.92f, 1f, 0.95f), Random.Range(1f, 1.8f), Random.Range(18f, 44f), 10, 1400, 0);
                    break;
                case "shutter":
                    shutterAt = now; shutterUpAt = -9;
                    break;
                case "pry":
                    for (int i = 0; i < 3; i++)
                        Burst(new Vector2(960 + Random.Range(-80f, 80f), 560 + Random.Range(-40f, 40f)), 22, i == 0 ? UIKit.Hex("#fde047") : UIKit.Hex("#fb923c"), 900, 0.7f, 18, 1500);  // 火花は大きめに
                    if (shutter.enabled) shutterUpAt = now;   // シャッターをこじ開けた → 上がる
                    break;
                case "rustle":
                    for (int i = 0; i < 70; i++)
                    {
                        bool left = i % 2 == 0;
                        Spawn(Pixel, new Vector2(left ? Random.Range(0f, 500f) : Random.Range(1420f, 1920f), Random.Range(760f, 1060f)),
                              new Vector2(left ? Random.Range(40f, 260f) : Random.Range(-260f, -40f), Random.Range(-420f, -160f)),
                              Color.Lerp(UIKit.Hex("#4d7c0f"), UIKit.Hex("#bef264"), Random.value), Random.Range(1.2f, 2f), Random.Range(26f, 48f), 14, 420, (i % 3) * 0.25f + Random.value * 0.1f);
                    }
                    break;
                case "scream":
                    screamAt = now;
                    break;
                case "quake":
                    quakeAt = now;
                    for (int i = 0; i < 130; i++)
                        Spawn(Pixel, new Vector2(Random.Range(0f, 1920f), Random.Range(-40f, 60f)), new Vector2(Random.Range(-30f, 30f), Random.Range(0f, 160f)),
                              new Color(0.7f, 0.62f, 0.5f, 0.95f), Random.Range(1.4f, 2.4f), Random.Range(12f, 26f), 6, 700, Random.value * 1f);
                    for (int i = 0; i < 6; i++)   // 天井から落ちる土けむり
                        Spawn(Soft, new Vector2(Random.Range(200f, 1720f), 40), new Vector2(0, Random.Range(60f, 140f)), new Color(0.55f, 0.48f, 0.4f, 0.6f), 2f, 200, 600, 0, i * 0.2f).Spin = 0;
                    break;
            }
        }

        void UpdateHappenings(float now)
        {
            // 選択肢が出ている間は、まわりが暗くなり真ん中だけ照らされる
            spotA = Mathf.MoveTowards(spotA, Focus ? 0.7f : 0, Time.deltaTime * 2.2f);
            spot.color = new Color(0, 0, 0, spotA);

            // --- ガス爆発 ---
            float e = now - explodeAt;
            float wa = e < 0 ? 0 : e < 0.06f ? 1 : e < 0.25f ? 1 - (e - 0.06f) / 0.19f : 0;
            float ta = e < 0.1f ? 0 : e < 1.2f ? 0.45f * (1 - (e - 0.1f) / 1.1f) : 0;
            bool fireOn = e >= 0 && e < 1.1f;
            fire1.enabled = fire2.enabled = wave.enabled = fireOn;
            if (fireOn)
            {
                float k = Mathf.Clamp01(e / 0.35f), grow = 1 - Mathf.Pow(1 - k, 3);
                Place(fire1, 560, 540, 120 + 900 * grow);
                Place(fire2, 600, 520, 160 + 1250 * grow);
                float fa = e < 0.35f ? 1 : 1 - (e - 0.35f) / 0.75f;
                if (ArtBoom != null)
                {
                    // 爆発の絵：大きくふくらみながら、少し回って赤黒く燃え尽きる
                    fire1.color = Color.Lerp(new Color(1, 1, 1, fa), new Color(1, 0.55f, 0.35f, fa), Mathf.Clamp01(e / 0.7f));
                    fire2.color = new Color(1, 0.7f, 0.5f, fa * 0.55f);
                    fire1.rectTransform.localRotation = Quaternion.Euler(0, 0, e * 20);
                    fire2.rectTransform.localRotation = Quaternion.Euler(0, 0, -e * 14 + 40);
                }
                else
                {
                    fire1.color = Color.Lerp(new Color(1, 0.97f, 0.8f, fa), new Color(1, 0.45f, 0.05f, fa), Mathf.Clamp01(e / 0.6f));
                    fire2.color = Color.Lerp(new Color(1, 0.6f, 0.1f, fa * 0.9f), new Color(0.45f, 0.08f, 0.02f, fa * 0.8f), Mathf.Clamp01(e / 0.8f));
                }
                float wk = Mathf.Clamp01(e / 0.55f);
                Place(wave, 560, 540, 100 + 2600 * wk);
                wave.color = new Color(1, 0.9f, 0.7f, 0.85f * (1 - wk));
            }

            // --- 薬品爆発（緑の閃光）とガスマスク ---
            float c = now - chemAt;
            if (c >= 0 && c < 0.3f) { wa = Mathf.Max(wa, 0); ta = Mathf.Max(ta, 0.6f * (1 - c / 0.3f)); }
            tint.color = c >= 0 && c < 0.3f ? new Color(0.5f, 1, 0.3f, ta) : new Color(1, 0.45f, 0.05f, ta);
            white.color = new Color(1, 1, 1, wa);
            float ma = chemMasked && c > 0.25f && c < 3f ? (c < 0.5f ? (c - 0.25f) / 0.25f : c > 2.5f ? (3f - c) / 0.5f : 1) * 0.92f : 0;
            mask.color = new Color(1, 1, 1, ma);

            // --- トラバサミ：上下のあごが「ガチン」と噛み合う ---
            float j = now - jawAt;
            bool jaw = j >= 0 && j < 1.35f;
            jawL.enabled = jawR.enabled = jaw;
            if (jaw)
            {
                // 最初の0.25秒：あごが大きく開いて、ぶるぶる震える（来るぞ…）→ 一気に「ガチン」
                const float snapAt = 0.25f;
                float k = Mathf.Clamp01((j - snapAt) / 0.07f);
                float open = j < snapAt ? 330 + Mathf.Sin(j * 90) * 8 : (1 - k) * 330 + (j > snapAt + 0.07f && j < snapAt + 0.2f ? Mathf.Sin((j - snapAt - 0.07f) / 0.13f * Mathf.PI) * 30 : 0);
                float jh = ArtTrap != null ? Mathf.Min(520, 2000f * ArtTrap.height / ArtTrap.width) : 420;
                jawL.rectTransform.sizeDelta = jawR.rectTransform.sizeDelta = new Vector2(2000, jh);
                jawL.rectTransform.anchoredPosition = new Vector2(960, -(860 + open));   // 下あご（歯が上向き）
                jawR.rectTransform.anchoredPosition = new Vector2(960, -(560 - open));   // 上あご
                float a = j < 0.06f ? j / 0.06f : j > 0.95f ? 1 - (j - 0.95f) / 0.4f : 1;
                jawL.color = jawR.color = new Color(1, 1, 1, a);
            }

            // --- 刃：画面を斜めに横切り、赤い傷が残る ---
            float sl = now - slashAt;
            if (ArtSlash != null && sl >= 0 && sl < 0.95f)
            {
                // 刃の絵：画面の左上から右下へ一気に伸びて、ゆっくり消える
                float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(sl / 0.22f), 3);   // 0.22秒かけてシュッと伸びる
                slash.rectTransform.sizeDelta = new Vector2(1500, 1500);
                slash.rectTransform.localRotation = Quaternion.identity;
                slash.rectTransform.anchoredPosition = new Vector2(960, -540);
                slash.rectTransform.localScale = new Vector3(0.3f + 0.7f * k, 0.3f + 0.7f * k, 1);
                slash.color = new Color(1, 1, 1, sl < 0.5f ? 1 : 1 - (sl - 0.5f) / 0.4f);
            }
            else if (ArtSlash == null && sl >= 0 && sl < 0.14f)
            {
                float k = sl / 0.14f;
                slash.rectTransform.sizeDelta = new Vector2(900, 60);
                slash.rectTransform.localRotation = Quaternion.Euler(0, 0, -28);
                slash.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-300, 2200, k), -Mathf.Lerp(200, 900, k));
                slash.color = new Color(1, 1, 1, 0.95f);
            }
            else slash.color = new Color(1, 1, 1, 0);
            float scar = ArtSlash == null && sl > 0.1f && sl < 1.3f ? (sl < 0.2f ? 1 : 1 - (sl - 0.2f) / 1.1f) : 0;
            slashScar.rectTransform.sizeDelta = new Vector2(2600, 14 * Mathf.Clamp01((sl - 0.1f) / 0.06f) + 2);
            slashScar.rectTransform.localRotation = Quaternion.Euler(0, 0, -28);
            slashScar.rectTransform.anchoredPosition = new Vector2(960, -560);
            slashScar.color = new Color(0.75f, 0.02f, 0.02f, scar * 0.9f);

            // --- 警報：赤と青の回転灯 ---
            float si = now - sirenAt;
            float sa = si >= 0 && si < 2.6f ? (si > 2f ? (2.6f - si) / 0.6f : 1) : 0;
            sirenR.color = new Color(1, 0.1f, 0.1f, 0.42f * sa); sirenB.color = new Color(0.15f, 0.35f, 1, 0.42f * sa);
            sirenR.rectTransform.localRotation = Quaternion.Euler(0, 0, si * 300);
            sirenB.rectTransform.localRotation = Quaternion.Euler(0, 0, si * 300 + 90);
            bool redPhase = ((int)(si * 6)) % 2 == 0;
            float sc = now - screamAt, scA = sc >= 0 && sc < 1.4f ? (((int)(sc * 8)) % 2 == 0 ? 0.55f : 0.15f) * (1 - sc / 1.4f) : 0;
            edge.color = sa > 0 ? (redPhase ? new Color(1, 0.1f, 0.1f, 0.6f * sa) : new Color(0.2f, 0.4f, 1, 0.6f * sa)) : new Color(1, 0.05f, 0.05f, scA);

            // --- ガラスのヒビ ---
            float cr = now - crackAt;
            if (cr >= 0 && cr < 2.2f)
            {
                float k = Mathf.Clamp01(cr / 0.12f);
                crack.rectTransform.sizeDelta = Vector2.one * (300 + 1100 * k);
                crack.color = new Color(1, 1, 1, cr > 1.4f ? 0.95f * (2.2f - cr) / 0.8f : 0.95f);
            }
            else crack.color = new Color(1, 1, 1, 0);

            // --- 防火シャッター：落ちてきて、選んでいる間は下りたまま。こじ開けるか立ち去ると上がる ---
            float sh = now - shutterAt;
            if (sh >= 0 && sh < 60)
            {
                if (!HoldShutter && shutterUpAt < 0 && sh > 0.5f) shutterUpAt = now;
                float y;
                if (sh < 0.3f) { float k = sh / 0.3f; y = Mathf.Lerp(-1080, -300, k * k); }
                else y = -300 + (sh < 0.45f ? -Mathf.Sin((sh - 0.3f) / 0.15f * Mathf.PI) * 30 : 0);
                if (shutterUpAt > 0) { float u = Mathf.Clamp01((now - shutterUpAt) / 0.6f); y = Mathf.Lerp(-300, -1100, u * u); if (u >= 1) shutterAt = -99; }
                shutter.enabled = true;
                shutter.rectTransform.anchoredPosition = new Vector2(0, -y);   // y はマイナス = 上に隠れている量
            }
            else shutter.enabled = false;
        }

        void Place(RawImage img, float x, float y, float size)
        {
            img.rectTransform.anchoredPosition = new Vector2(x, -y);
            img.rectTransform.sizeDelta = new Vector2(size, size);
        }

        // ===== コードで作る画像 =====
        static void MakeHappeningTextures()
        {
            if (RingTex != null) return;
            // 衝撃波の輪
            {
                int n = 128; RingTex = NewTex(n, n, true); var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                        float a = Mathf.Clamp01(1 - Mathf.Abs(d - 0.9f) / 0.08f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                RingTex.SetPixels32(px); RingTex.Apply();
            }
            // トラバサミの歯（左半分。右は左右反転して使う）。下が根元、上にギザギザ
            {
                int w = 100, h = 42; JawTex = NewTex(w, h, false); var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int tooth = x % 14; float peak = 18 + (7 - Mathf.Abs(tooth - 7)) * 3.2f; // 歯の高さ
                        bool body = y < 14 || (y < peak && x > 4);
                        bool rim = y < 14 && (y == 13 || y == 0);
                        bool edgeL = y >= 14 && y < peak && (y > peak - 2);
                        Color32 c = new Color32(0, 0, 0, 0);
                        if (body) c = y < 14 ? new Color32(70, 66, 72, 255) : new Color32(150, 150, 158, 255);
                        if (rim || edgeL) c = new Color32(30, 28, 32, 255);
                        if (body && y >= 14 && tooth == 7) c = new Color32(210, 210, 220, 255);
                        if (body && y < 14 && (x % 25 == 3)) c = new Color32(120, 40, 30, 255); // さび
                        px[y * w + x] = c;
                    }
                JawTex.SetPixels32(px); JawTex.Apply();
            }
            // ガラスのヒビ（真ん中から放射状の線と、輪の線）
            {
                int n = 256; CrackTex = NewTex(n, n, true); var px = new Color32[n * n];
                var rng = new System.Random(7);
                for (int r = 0; r < 14; r++)
                {
                    float ang = (float)(r / 14.0 * Mathf.PI * 2 + rng.NextDouble() * 0.3);
                    float x = n / 2, y = n / 2, len = 50 + (float)rng.NextDouble() * 75;
                    for (int s = 0; s < len; s++)
                    {
                        ang += (float)(rng.NextDouble() - 0.5) * 0.25f;
                        x += Mathf.Cos(ang); y += Mathf.Sin(ang);
                        Dot(px, n, (int)x, (int)y, 230);
                    }
                }
                for (int ring = 0; ring < 3; ring++)
                {
                    float rad = 22 + ring * 26 + (float)rng.NextDouble() * 6;
                    for (int s = 0; s < 360; s += 1) { if (rng.NextDouble() < 0.25) continue; float a = s * Mathf.PI / 180; Dot(px, n, (int)(n / 2 + Mathf.Cos(a) * rad), (int)(n / 2 + Mathf.Sin(a) * rad), 170); }
                }
                CrackTex.SetPixels32(px); CrackTex.Apply();
            }
            // ガスマスク越しの視界（黒いふちに、丸いレンズ2つ）
            {
                int w = 192, h = 108; MaskTex = NewTex(w, h, true); var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        float d1 = Ellipse(x, y, 60, 56, 50, 46), d2 = Ellipse(x, y, 132, 56, 50, 46);
                        float d = Mathf.Min(d1, d2);
                        byte a = d < 0.92f ? (byte)0 : d < 1f ? (byte)200 : (byte)250;
                        byte g = d >= 0.92f && d < 1f ? (byte)70 : (byte)8;
                        px[y * w + x] = new Color32(g, g, (byte)(g + 4), a);
                    }
                MaskTex.SetPixels32(px); MaskTex.Apply();
            }
            // 防火シャッター（横じまの金属板＋下に黄色と黒の警告帯）
            {
                int w = 96, h = 54; ShutterTex = NewTex(w, h, false); var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int band = y % 6;
                        byte v = (byte)(band == 0 ? 60 : band == 1 ? 140 : 110 - band * 4);
                        Color32 c = new Color32(v, (byte)(v - 6), (byte)(v - 14), 255);
                        if (y < 5) c = ((x + y) / 4) % 2 == 0 ? new Color32(240, 190, 20, 255) : new Color32(20, 20, 20, 255); // テクスチャは下が y=0
                        px[y * w + x] = c;
                    }
                ShutterTex.SetPixels32(px); ShutterTex.Apply();
            }
            // スポットライト（真ん中が明るい楕円、まわりが暗い）
            {
                int w = 96, h = 54; SpotTex = NewTex(w, h, true); var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        float d = Ellipse(x, y, w / 2f, h * 0.48f, w * 0.3f, h * 0.42f);
                        px[y * w + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01((d - 0.7f) / 0.6f) * 255));
                    }
                SpotTex.SetPixels32(px); SpotTex.Apply();
            }
        }

        static Texture2D NewTex(int w, int h, bool smooth) => new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        static float Ellipse(float x, float y, float cx, float cy, float rx, float ry) { float dx = (x - cx) / rx, dy = (y - cy) / ry; return Mathf.Sqrt(dx * dx + dy * dy); }
        static void Dot(Color32[] px, int n, int x, int y, byte a)
        {
            for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                    px[yy * n + xx] = new Color32(235, 245, 255, a);
                }
        }
        static Texture2D vig;
        static Texture2D VignetteTex()
        {
            if (vig != null) return vig;
            int w = 96, h = 54; vig = NewTex(w, h, true); var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float d = Ellipse(x, y, w / 2f, h / 2f, w / 2f, h / 2f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((d - 0.65f) / 0.5f) * 255));
                }
            vig.SetPixels32(px); vig.Apply();
            return vig;
        }
    }
}
