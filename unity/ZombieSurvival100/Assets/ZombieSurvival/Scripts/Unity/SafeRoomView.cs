// セーフルーム：部屋に置いてある物をクリックして使う
//  左の自動販売機 → ショップ / 右の箱 → ストレージ / 右の壁の地図 → 地図 / 真ん中の扉 → 出発
// 押せる場所は背景の絵（RectTransform）の子として置くので、絵と一緒に動く。カーソルを乗せると光って名前が出る
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieSurvival.UnityView
{
    public class SafeRoomView : MonoBehaviour
    {
        public class Spot
        {
            public string Name; public Rect Area; // Area は絵の中の位置（0〜1、左上が 0,0）
            public Action OnClick;
            public Image Glow; public Image[] Frame; public Text Label; public bool Hover;
            public RawImage Outline, Fill;   // 物の形に沿った光る輪郭（絵から切り抜いた形）
        }
        readonly List<Spot> spots = new List<Spot>();
        RectTransform root, follow;
        readonly Vector3[] corners = new Vector3[4];

        // 押せる場所は画面の手前（overlay）に置き、毎フレーム背景の絵と同じ位置・大きさに合わせる
        // （背景の子にすると、上に重なる演出のレイヤーにクリックを取られてしまうため）
        public static SafeRoomView Create(RectTransform background, Transform overlay)
        {
            var r = UIKit.Rect("SafeRoomSpots", overlay);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            var v = r.gameObject.AddComponent<SafeRoomView>();
            v.root = r; v.follow = background;
            return v;
        }

        void LateUpdate()
        {
            if (follow == null) return;
            follow.GetWorldCorners(corners);
            var parent = (RectTransform)root.parent;
            Vector3 a = parent.InverseTransformPoint(corners[0]), b = parent.InverseTransformPoint(corners[2]);
            root.localPosition = (a + b) / 2;
            root.sizeDelta = new Vector2(b.x - a.x, b.y - a.y);
        }

        // shape：物の形の絵（Walk/shelter_ol_◯◯ と shelter_fill_◯◯）。あれば四角い枠の代わりに形に沿って光らせる
        public void Add(string name, float x0, float y0, float x1, float y1, Action onClick, string shape = null)
        {
            var s = new Spot { Name = name, Area = Rect.MinMaxRect(x0, y0, x1, y1), OnClick = onClick };
            var olTex = shape == null ? null : UIKit.Tex("Walk/shelter_ol_" + shape);
            if (olTex != null)
            {
                // 輪郭と塗りは背景の絵と同じ大きさで重ねる（位置合わせ不要）。クリックは下の四角で受ける
                s.Fill = UIKit.Picture(root, UIKit.Tex("Walk/shelter_fill_" + shape), "Fill_" + shape);
                UIKit.Fill(s.Fill.rectTransform); s.Fill.raycastTarget = false; s.Fill.color = new Color(1, 0.85f, 0.4f, 0);
                s.Outline = UIKit.Picture(root, olTex, "Outline_" + shape);
                UIKit.Fill(s.Outline.rectTransform); s.Outline.raycastTarget = false;
            }
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(SpotHover));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = new Vector2(x0, 1 - y1); rt.anchorMax = new Vector2(x1, 1 - y0);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            s.Glow = go.GetComponent<Image>();
            s.Glow.color = new Color(1, 0.85f, 0.4f, 0);
            // 細い枠（上下左右の4本）
            s.Frame = new Image[s.Outline != null ? 0 : 4];
            for (int i = 0; i < s.Frame.Length; i++)
            {
                var f = UIKit.Panel(rt, "Frame" + i, new Color(1, 0.85f, 0.4f, 0), false); f.raycastTarget = false;
                var fr = f.rectTransform;
                fr.anchorMin = new Vector2(i == 1 ? 1 : 0, i == 3 ? 1 : 0); fr.anchorMax = new Vector2(i == 0 ? 0 : 1, i == 2 ? 0 : 1);
                if (i >= 2) { fr.anchorMin = new Vector2(0, i == 3 ? 1 : 0); fr.anchorMax = new Vector2(1, i == 3 ? 1 : 0); }
                fr.pivot = new Vector2(0.5f, 0.5f); fr.anchoredPosition = Vector2.zero;
                fr.sizeDelta = i < 2 ? new Vector2(4, 0) : new Vector2(0, 4);
                s.Frame[i] = f;
            }
            go.GetComponent<Button>().onClick.AddListener(() => s.OnClick());
            go.GetComponent<SpotHover>().Spot = s;
            s.Label = UIKit.Shadow(UIKit.Label(rt, name, 30, UIKit.Yellow, TextAnchor.LowerCenter, "Label"));
            var lr = s.Label.rectTransform; lr.anchorMin = new Vector2(0, 0.5f); lr.anchorMax = new Vector2(1, 0.5f); lr.pivot = new Vector2(0.5f, 0.5f);
            lr.anchoredPosition = Vector2.zero; lr.sizeDelta = new Vector2(80, 50); s.Label.alignment = TextAnchor.MiddleCenter;   // 物の真ん中に名前
            s.Label.raycastTarget = false;
            spots.Add(s);
        }

        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

        void Update()
        {
            float t = Time.time;
            foreach (var s in spots)
            {
                // ふだんはうっすら脈打つ（押せるとわかるように）、カーソルを乗せるとはっきり光る
                float pulse = 0.25f + 0.2f * Mathf.Sin(t * 2.4f);
                float a = s.Hover ? 1f : pulse;
                s.Glow.color = new Color(1, 0.85f, 0.4f, s.Outline == null && s.Hover ? 0.12f : 0.001f);
                if (s.Outline != null) { s.Outline.color = new Color(1, 0.85f, 0.4f, a * 0.85f); s.Fill.color = new Color(1, 0.85f, 0.4f, s.Hover ? 0.16f : 0); }
                foreach (var f in s.Frame) f.color = new Color(1, 0.85f, 0.4f, a * 0.9f);
                s.Label.color = new Color(1, 0.9f, 0.5f, s.Hover ? 1 : 0f);   // 名前はカーソルを乗せた時だけ
                s.Label.fontSize = s.Hover ? 34 : 28;
            }
        }
    }

    public class SpotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SafeRoomView.Spot Spot;
        public void OnPointerEnter(PointerEventData e) { if (Spot != null) Spot.Hover = true; }
        public void OnPointerExit(PointerEventData e) { if (Spot != null) Spot.Hover = false; }
    }
}
