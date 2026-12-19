// カバン（マス目）。アイテムをクリックで選ぶ → 空いたマスをクリックでそこへ移動
// 選んだアイテムは下の欄で「使う・回転・捨てる・売る」ができる
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public class BagView : MonoBehaviour
    {
        GameController ctl;
        GameEngine G => ctl.Engine;
        RectTransform grid, info;
        Text title, itemName, itemDesc;
        RectTransform buttons;
        InvItem selected;
        const float Cell = 92;
        string lastKey;
        public bool Dragging;

        public static BagView Create(Transform parent, GameController ctl, float x, float y, float w, float h)
        {
            var panel = UIKit.Panel(parent, "Bag", UIKit.PanelBg);
            UIKit.Place(panel.rectTransform, x, y, w, h);
            var v = panel.gameObject.AddComponent<BagView>();
            v.ctl = ctl;
            v.title = UIKit.Label(panel.transform, "カバン", 24, UIKit.TextMain);
            UIKit.Place(v.title.rectTransform, 16, 10, w - 32, 32);
            v.grid = UIKit.Place(UIKit.Rect("Grid", panel.transform), 16, 48, w - 32, Cell * 4);

            v.info = UIKit.Place(UIKit.Rect("Info", panel.transform), 16, 48 + Cell * 3 + 14, w - 32, h - (48 + Cell * 3 + 24));
            v.itemName = UIKit.Label(v.info, "", 24, UIKit.Yellow);
            UIKit.Place(v.itemName.rectTransform, 0, 0, w - 32, 32);
            v.itemDesc = UIKit.Label(v.info, "", 19, UIKit.TextSub);
            UIKit.Place(v.itemDesc.rectTransform, 0, 34, w - 32, 62);
            v.buttons = UIKit.Place(UIKit.Rect("Buttons", v.info), 0, 100, w - 32, 52);
            var hl = v.buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childForceExpandWidth = true; hl.childControlWidth = true; hl.childControlHeight = true;
            return v;
        }

        public void Deselect() { selected = null; lastKey = null; }

        void Update()
        {
            if (G == null || G.S.Status == Status.Title) return;
            if (selected != null && !G.S.Bag.Contains(selected)) selected = null;
            // 中身が変わった時だけ作り直す
            string key = G.S.Status + "|" + G.S.Cols + "|" + G.S.Gold + "|" + G.S.Hp + "|" + (selected?.InstanceId ?? 0) + "|" +
                         string.Join(";", G.S.Bag.Select(i => $"{i.InstanceId},{i.X},{i.Y},{i.W},{i.H},{i.Count},{i.Uses}"));
            if (key == lastKey || Dragging) return;
            lastKey = key;
            Rebuild();
        }

        void Rebuild()
        {
            var S = G.S;
            UIKit.Clear(grid);
            title.text = $"カバン  {S.Cols}×{S.Rows}マス" + (S.AmmoCount > 0 ? $"   弾薬 {S.AmmoCount}発" : "");

            // マス
            for (int y = 0; y < S.Rows; y++)
                for (int x = 0; x < S.Cols; x++)
                {
                    int cx = x, cy = y;
                    var cell = UIKit.Panel(grid, $"Cell{x}_{y}", new Color(0.06f, 0.04f, 0.1f, 0.45f));
                    UIKit.Place(cell.rectTransform, x * Cell, y * Cell, Cell - 4, Cell - 4);
                    var b = cell.gameObject.AddComponent<Button>();
                    b.onClick.AddListener(() => ClickCell(cx, cy));
                }

            // アイテム
            foreach (var it in S.Bag)
            {
                var item = it;
                var d = G.Data.Items[it.Id];
                bool isSel = it == selected;
                var box = UIKit.Panel(grid, it.Id, isSel ? new Color(0.25f, 0.18f, 0.07f, 0.8f) : new Color(0.13f, 0.1f, 0.2f, 0.6f));
                UIKit.Place(box.rectTransform, it.X * Cell, it.Y * Cell, it.W * Cell - 4, it.H * Cell - 4);
                if (isSel) { var o = box.GetComponent<Outline>(); o.effectColor = UIKit.Yellow; o.effectDistance = new Vector2(3, -3); }
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => Select(item));
                var drag = box.gameObject.AddComponent<BagItemDrag>(); drag.View = this; drag.Item = item;

                // 縦長に置いた時は縦向きの絵があればそれを使い、無ければ絵を90度回す
                bool tall = it.H > it.W;
                var tex = (tall ? UIKit.Tex("Items/v_" + it.Id) : null) ?? UIKit.Tex("Items/" + it.Id);
                if (tex != null)
                {
                    bool rotate = tall && UIKit.Tex("Items/v_" + it.Id) == null && tex.width > tex.height;
                    float bw = it.W * Cell - 16, bh = it.H * Cell - 16;
                    float tw = rotate ? tex.height : tex.width, th = rotate ? tex.width : tex.height;
                    float s = Mathf.Min(bw / tw, bh / th);
                    var pic = UIKit.Picture(box.transform, tex);
                    var r = pic.rectTransform;
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                    r.sizeDelta = new Vector2(tex.width * s, tex.height * s);
                    if (rotate) r.localRotation = Quaternion.Euler(0, 0, 90);
                }
                else UIKit.Fill(UIKit.Label(box.transform, d.Name, 18, Color.white, TextAnchor.MiddleCenter).rectTransform, 4);

                string badge = it.Id == "ammo" ? $"×{it.Count}" : it.Id == "extinguisher" ? $"残{it.Uses}" : "";
                if (badge != "")
                {
                    var t = UIKit.Shadow(UIKit.Label(box.transform, badge, 20, Color.white, TextAnchor.LowerRight));
                    UIKit.Fill(t.rectTransform, 4);
                }
            }
            RebuildInfo();
        }

        void RebuildInfo()
        {
            UIKit.Clear(buttons);
            if (selected == null)
            {
                itemName.text = "";
                itemDesc.text = G.S.Status == Status.Shelter ? "アイテムを選ぶと、使う・回す・捨てる・売るができます。" : "アイテムを選ぶと、使う・回す・捨てるができます。選んでから空いたマスを押すと移動します。";
                return;
            }
            var d = G.Data.Items[selected.Id];
            itemName.text = d.Name;
            itemDesc.text = UIKit.Plain(d.Desc);
            var it = selected;
            if (G.CanUse(it))
                UIKit.Button(buttons, G.IsDeadlyToUse(it) ? "使う(危険!)" : "使う", G.IsDeadlyToUse(it) ? UIKit.Red : UIKit.Green, () => { G.UseItem(it); ctl.AfterAction(); }, 22);
            if (it.W != it.H) UIKit.Button(buttons, "回転", UIKit.Slate, () => { if (!G.RotateItem(it)) ctl.Toast("回すと他のアイテムに重なります"); lastKey = null; }, 22);
            if (G.S.Status == Status.Shelter)
            {
                var p = G.SellPrice(it);
                if (p != null) UIKit.Button(buttons, $"売る {p}G", UIKit.Amber, () => { G.Sell(it); selected = null; ctl.AfterAction(); }, 22);
            }
            UIKit.Button(buttons, "捨てる", UIKit.Hex("#7f1d1d"), () => { G.DiscardItem(it); selected = null; ctl.AfterAction(); }, 22);
        }

        // ドラッグ用：画面の位置 → カバンのマス
        public Vector2Int CellAt(Vector2 screenPos, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screenPos, cam, out var lp);
            return new Vector2Int(Mathf.FloorToInt(lp.x / Cell), Mathf.FloorToInt(-lp.y / Cell));
        }

        public void BeginDrag(InvItem it) { selected = it; Dragging = true; }

        public void EndDrag(InvItem it, Vector2Int target)
        {
            Dragging = false;
            if (!(target.x == it.X && target.y == it.Y) && !G.MoveItem(it, target.x, target.y)) ctl.Toast("そこには置けません");
            lastKey = null; // 置けなかった時は元の位置に戻して描き直す
        }

        void Select(InvItem it) { selected = selected == it ? null : it; lastKey = null; }

        void ClickCell(int x, int y)
        {
            if (selected == null) return;
            if (!G.MoveItem(selected, x, y)) ctl.Toast("そこには置けません");
            lastKey = null;
        }
    }

    // アイテムをつかんで動かす（離したマスに置く。置けなければ元に戻る）
    public class BagItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public BagView View;
        public InvItem Item;
        Vector2Int grabOffset;
        RectTransform rt;
        float scale = 1;

        public void OnBeginDrag(PointerEventData e)
        {
            rt = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null) scale = canvas.scaleFactor;
            var cell = View.CellAt(e.position, e.pressEventCamera);
            grabOffset = new Vector2Int(cell.x - Item.X, cell.y - Item.Y);
            View.BeginDrag(Item);
            transform.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (rt != null) rt.anchoredPosition += e.delta / scale;
        }

        public void OnEndDrag(PointerEventData e)
        {
            var cell = View.CellAt(e.position, e.pressEventCamera);
            View.EndDrag(Item, new Vector2Int(cell.x - grabOffset.x, cell.y - grabOffset.y));
        }
    }
}
