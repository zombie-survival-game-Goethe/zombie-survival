// 画面の部品（パネル・文字・ボタン・画像）をコードで作るための道具
// 位置はすべて 1920×1080 の画面での「左上からのピクセル」で指定する
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieSurvival.UnityView
{
    public static class UIKit
    {
        public static Font Font;
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();

        public static readonly Color Bg = Hex("#0b0712");
        public static readonly Color PanelBg = Hex("#161022");
        public static readonly Color Border = Hex("#3b2f52");
        public static readonly Color TextMain = Hex("#e2e8f0");
        public static readonly Color TextSub = Hex("#94a3b8");
        public static readonly Color Red = Hex("#b91c1c");
        public static readonly Color Green = Hex("#15803d");
        public static readonly Color Amber = Hex("#b45309");
        public static readonly Color Blue = Hex("#1d4ed8");
        public static readonly Color Slate = Hex("#334155");
        public static readonly Color Purple = Hex("#6d28d9");
        public static readonly Color Yellow = Hex("#facc15");

        // Play のたびに前回の読み込み結果を捨てる（Unity 6 の高速 Play ではstaticが残るため）
        public static void ResetCaches() { texCache.Clear(); boundsCache.Clear(); }

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        // Resources/Art/... の画像を読む（無ければ null）。ドット絵がぼやけないようにする
        public static Texture2D Tex(string path)
        {
            if (texCache.TryGetValue(path, out var t)) return t;
            t = Resources.Load<Texture2D>("Art/" + path);
            // 歩くたびにズームする背景はなめらかに、それ以外のドット絵はくっきり
            if (t != null) { t.filterMode = (path.StartsWith("Walk/") || path.StartsWith("Weapons/")) ? FilterMode.Bilinear : FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; }
            texCache[path] = t;
            return t;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static RectTransform Fill(RectTransform r, float pad = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
            return r;
        }

        public static Image Panel(Transform parent, string name, Color color, bool border = true)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            if (border) { var o = r.gameObject.AddComponent<Outline>(); o.effectColor = Border; o.effectDistance = new Vector2(2, -2); }
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, string name = "Text")
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow; // ドット絵フォントは行の高さが大きいので、はみ出しても消えないように
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        public static Text Shadow(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.9f);
            s.effectDistance = new Vector2(3, -3);
            return t;
        }

        public static Button Button(Transform parent, string label, Color bg, Action onClick, int fontSize = 24)
        {
            var img = Panel(parent, "Button", bg);
            var b = img.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
            cols.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            cols.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            cols.colorMultiplier = 1.4f;
            b.colors = cols;
            b.onClick.AddListener(() =>
            {
                // スペースキーで同じボタンがもう一度押されないよう、選択を外す
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick?.Invoke();
            });
            var t = Label(img.transform, Plain(label), fontSize, Color.white, TextAnchor.MiddleCenter, "Label");
            Fill(t.rectTransform, 6);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = fontSize;
            return b;
        }

        public static RawImage Picture(Transform parent, Texture tex, string name = "Picture")
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        // 中身を消す
        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        // ゲームの文章に入っている絵文字を取り除く（ドット絵フォントには絵文字が無く、□になってしまうため）
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c)) { i++; continue; }           // 😀 など
                if (c >= 0x2600 && c <= 0x27BF) continue;                   // ☣ ✨ など
                if (c >= 0x2B00 && c <= 0x2BFF) continue;
                if (c == 0xFE0F || c == 0x200D || c == 0x20E3) continue;    // 絵文字の付属文字
                sb.Append(c);
            }
            return sb.ToString().Replace("  ", " ").Trim();
        }

        // 透明でない部分の範囲（当たり判定用）。画像が読めない設定なら全体を返す
        static readonly Dictionary<Texture2D, Core.PixelBounds> boundsCache = new Dictionary<Texture2D, Core.PixelBounds>();
        public static Core.PixelBounds Bounds(Texture2D t)
        {
            if (boundsCache.TryGetValue(t, out var b)) return b;
            b = new Core.PixelBounds { X0 = 0, Y0 = 0, X1 = t.width - 1, Y1 = t.height - 1 };
            if (t.isReadable)
            {
                var px = t.GetPixels32();
                int x0 = t.width, y0 = t.height, x1 = -1, y1 = -1;
                for (int y = 0; y < t.height; y++)
                    for (int x = 0; x < t.width; x++)
                        if (px[y * t.width + x].a > 100)
                        {
                            int ty = t.height - 1 - y; // Unity は下から数えるので、上からに直す
                            if (x < x0) x0 = x; if (x > x1) x1 = x; if (ty < y0) y0 = ty; if (ty > y1) y1 = ty;
                        }
                if (x1 >= 0) b = new Core.PixelBounds { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 };
            }
            boundsCache[t] = b;
            return b;
        }
    }
}
