// 戦闘のミニゲーム：画面の真ん中に箱が開き、その中で動く照準を敵の頭に合わせて撃つ
// 中の計算は 480×320 の仮想画面（Aim と同じ）で、箱の大きさに合わせて拡大する
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public class MinigameView : MonoBehaviour, IPointerDownHandler
    {
        GameController ctl;
        RectTransform area;
        RawImage bg, enemy, cross;
        Text title, result;
        float scale;
        string type; bool boss;
        float resultUntil = -1;
        AimZone lastZone; Vector2 lastPos;
        public Box? BodyBox { get; private set; }

        const float BoxW = 720, BoxH = 480; // 中の表示の大きさ（480×320 の1.5倍）

        public static MinigameView Create(Transform parent, GameController ctl)
        {
            var panel = UIKit.Panel(parent, "Minigame", new Color(0.04f, 0.03f, 0.06f, 0.94f));
            UIKit.Place(panel.rectTransform, (1920 - BoxW - 40) / 2, 150, BoxW + 40, BoxH + 120);
            var o = panel.GetComponent<Outline>(); o.effectColor = new Color(0.95f, 0.8f, 0.3f, 0.9f); o.effectDistance = new Vector2(3, -3);
            var v = panel.gameObject.AddComponent<MinigameView>();
            v.ctl = ctl;
            v.scale = BoxW / (float)Aim.ViewW;

            v.title = UIKit.Shadow(UIKit.Label(panel.transform, "", 32, UIKit.Yellow, TextAnchor.MiddleCenter));
            UIKit.Place(v.title.rectTransform, 0, 8, BoxW + 40, 50);

            v.area = UIKit.Place(UIKit.Rect("Area", panel.transform), 20, 62, BoxW, BoxH);
            v.area.gameObject.AddComponent<RectMask2D>();
            v.bg = UIKit.Picture(v.area, null, "Bg"); UIKit.Fill(v.bg.rectTransform);
            v.bg.color = new Color(0.32f, 0.3f, 0.36f);
            v.enemy = v.Virtual("Enemy");
            v.cross = v.Virtual("Cross");
            v.result = UIKit.Shadow(UIKit.Label(v.area, "", 64, Color.white, TextAnchor.MiddleCenter));
            UIKit.Fill(v.result.rectTransform);

            var hint = UIKit.Label(panel.transform, "照準が頭に重なった瞬間に撃て！  [Space]／クリック", 22, UIKit.TextMain, TextAnchor.MiddleCenter);
            UIKit.Place(hint.rectTransform, 0, BoxH + 70, BoxW + 40, 40);
            panel.gameObject.SetActive(false);
            return v;
        }

        RawImage Virtual(string name)
        {
            var img = UIKit.Picture(area, null, name);
            var r = img.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            return img;
        }

        void Put(RawImage img, Texture tex, Box b)
        {
            img.texture = tex; img.enabled = tex != null;
            img.rectTransform.anchoredPosition = new Vector2((float)b.X * scale, -(float)b.Y * scale);
            img.rectTransform.sizeDelta = new Vector2((float)b.W * scale, (float)b.H * scale);
        }

        public void Open(string enemyType, bool isBoss, Texture background, Texture crosshair)
        {
            type = isBoss ? "boss" : (enemyType == "horde" ? "normal" : enemyType);
            boss = isBoss;
            bg.texture = background;
            cross.texture = crosshair;
            resultUntil = -1;
            result.text = "";
            title.text = isBoss ? "ねらえ！ 弱点（顔）" : "ねらえ！ ヘッドショット";
            gameObject.SetActive(true);
        }

        public void ShowResult(AimZone z, double x, double y)
        {
            lastZone = z; lastPos = new Vector2((float)x, (float)y);
            resultUntil = Time.time + 0.7f;
            result.text = z == AimZone.Crit ? "CRITICAL!" : z == AimZone.Head ? "HEADSHOT!" : z == AimZone.Miss ? "MISS" : "HIT";
            result.color = z == AimZone.Crit ? UIKit.Hex("#fbbf24") : z == AimZone.Head ? UIKit.Hex("#f87171") : z == AimZone.Miss ? UIKit.Hex("#cbd5e1") : UIKit.Hex("#fde68a");
        }

        public void OnPointerDown(PointerEventData e) => ctl.FireAim();

        void Update()
        {
            var am = ctl.Aimer;
            bool showingResult = Time.time < resultUntil;
            if (am == null && !showingResult) { gameObject.SetActive(false); return; }

            // 敵：箱の中で大きく、左右にゆれる（撃った後の結果表示中は止める）
            if (ctl.Engine.Data.EnemyView.TryGetValue(type, out var cfg))
            {
                float t = showingResult ? resultUntil - 0.7f : Time.time;
                double sway = System.Math.Sin(t * 1000 * cfg.Speed) * cfg.Sway * 1.6;
                double h = boss ? 290 : 270, foot = boss ? 330 : 318;
                var tex = FpsView.EnemyTex(type, out _);
                if (tex != null)
                {
                    var whole = Aim.PlaceSprite(tex.width, tex.height, UIKit.Bounds(tex), Aim.ViewW / 2 + sway, foot, h, out var body);
                    Put(enemy, tex, whole);
                    BodyBox = body;
                }
            }

            // 照準
            Vector2 p = am != null ? new Vector2((float)am.X, (float)am.Y) : lastPos;
            var z = am != null ? Aim.Zone(am.X, am.Y, BodyBox, boss) : lastZone;
            cross.color = z == AimZone.Crit || z == AimZone.Head ? UIKit.Hex("#f87171") : z == AimZone.Body ? UIKit.Hex("#fde68a") : UIKit.Hex("#e2e8f0");
            Put(cross, cross.texture, new Box(p.x - 24, p.y - 24, 48, 48));
            cross.transform.SetAsLastSibling();
            result.transform.SetAsLastSibling();
            result.enabled = showingResult;
        }
    }
}
