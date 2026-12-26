// カバン（マス目）とセーフルームのストレージ。同じ部品を2つ使う（IsStorage で切り替え）
// ・アイテムをつかんで（ドラッグ）動かす。つかんでいる間に右クリック／R キーで回せる
// ・置ける所は緑、置けない所は赤で先に見える。カバン ⇔ ストレージはドラッグで移せる
// ・回転ボタンは、その場で回せなければ近くへずらして入れる（Tスピンのように）
using System.Collections.Generic;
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
        public bool IsStorage;
        public BagView Other;                 // ドラッグで移せる相手（カバン ⇔ ストレージ）
        public bool TransferMode;             // セーフルームでストレージを開いている時
        RectTransform grid, info, buttons;
        Image ghost;
        Text title, itemName, itemDesc;
        InvItem selected;
        public const float Cell = 92;
        string lastKey;
        public bool Dragging;

        List<InvItem> Items => IsStorage ? G.S.Storage : G.S.Bag;
        int Cols => IsStorage ? G.S.StorageCols : G.S.Cols;
        int Rows => IsStorage ? G.S.StorageRows : G.S.Rows;

        public static BagView Create(Transform parent, GameController ctl, float x, float y, float w, float h, bool storage = false)
        {
            var panel = UIKit.Panel(parent, storage ? "Storage" : "Bag", UIKit.PanelBg);
            UIKit.Place(panel.rectTransform, x, y, w, h);
            var v = panel.gameObject.AddComponent<BagView>();
            v.ctl = ctl; v.IsStorage = storage;
            v.title = UIKit.Label(panel.transform, storage ? "ストレージ" : "カバン", 24, UIKit.TextMain);
            UIKit.Place(v.title.rectTransform, 16, 10, w - 32, 32);
            v.grid = UIKit.Place(UIKit.Rect("Grid", panel.transform), 16, 48, w - 32, Cell * 4);

            float infoY = 48 + Cell * (storage ? 4 : 3) + 14;
            v.info = UIKit.Place(UIKit.Rect("Info", panel.transform), 16, infoY, w - 32, h - infoY - 10);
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
            if (selected != null && !Items.Contains(selected)) selected = null;
            // 中身が変わった時だけ作り直す
            string key = G.S.Status + "|" + Cols + "x" + Rows + "|" + G.S.Gold + "|" + G.S.Hp + "|" + TransferMode + "|" + (selected?.InstanceId ?? 0) + "|" +
                         string.Join(";", Items.Select(i => $"{i.InstanceId},{i.X},{i.Y},{i.W},{i.H},{i.Count},{i.Uses},{i.Level},{i.Charge},{i.Held}"));
            if (key == lastKey || Dragging) return;
            lastKey = key;
            Rebuild();
        }

        public void Refresh() { lastKey = null; }

        void Rebuild()
        {
            var S = G.S;
            UIKit.Clear(grid);
            grid.sizeDelta = new Vector2(Cols * Cell, Rows * Cell);
            int ammo = Items.Where(i => i.Id == "ammo").Sum(i => i.Count);
            title.text = (IsStorage ? "ストレージ" : "カバン") + $"  {Cols}×{Rows}" + (ammo > 0 ? $"   弾薬 {ammo}発" : "") +
                         (TransferMode && !IsStorage ? "   <color=#94a3b8>ドラッグで出し入れ</color>" : "");

            // マス
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Cols; x++)
                {
                    int cx = x, cy = y;
                    var cell = UIKit.Panel(grid, $"Cell{x}_{y}", new Color(0.06f, 0.04f, 0.1f, 0.45f));
                    UIKit.Place(cell.rectTransform, x * Cell, y * Cell, Cell - 4, Cell - 4);
                    var b = cell.gameObject.AddComponent<Button>();
                    b.onClick.AddListener(() => ClickCell(cx, cy));
                }

            // アイテム
            foreach (var it in Items)
            {
                var item = it;
                var d = G.Data.Items[it.Id];
                bool isSel = it == selected;
                var box = UIKit.Panel(grid, it.Id, isSel ? new Color(0.25f, 0.18f, 0.07f, 0.8f) : new Color(0.13f, 0.1f, 0.2f, 0.6f));
                UIKit.Place(box.rectTransform, it.X * Cell, it.Y * Cell, it.W * Cell - 4, it.H * Cell - 4);
                if (isSel) { var o = box.GetComponent<Outline>(); o.effectColor = UIKit.Yellow; o.effectDistance = new Vector2(3, -3); }
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => Select(item));
                var drag = box.gameObject.AddComponent<BagItemDrag>(); drag.View = this; drag.Item = item;
                ItemPicture(box.transform, it, it.W, it.H);

                string badge = G.Data.Items[it.Id].Stackable ? $"×{it.Count}" : (it.Id == "extinguisher" || it.Id == "stun_gun") ? $"残{it.Uses}" : it.Id == "car_battery" ? $"{it.Charge}%" : it.Id == "flashlight" ? (it.Held ? "点灯" : "") + $"{it.Charge}%" : it.Level > 1 ? $"LV{it.Level}" : "";
                if (badge != "")
                {
                    var t = UIKit.Shadow(UIKit.Label(box.transform, badge, 20, Color.white, TextAnchor.LowerRight));
                    UIKit.Fill(t.rectTransform, 4);
                }
            }

            // 置き場所の予告（ドラッグ中だけ）
            ghost = UIKit.Panel(grid, "Ghost", new Color(0.2f, 0.9f, 0.3f, 0.3f), false);
            ghost.raycastTarget = false;
            ghost.gameObject.SetActive(false);
            RebuildInfo();
        }

        // アイテムの絵（縦長に置いた時は縦向きの絵があればそれを使い、無ければ90度回す）
        public RawImage ItemPicture(Transform box, InvItem it, int w, int h)
        {
            bool tall = h > w;
            var tex = (tall ? UIKit.Tex("Items/v_" + it.Id) : null) ?? UIKit.Tex("Items/" + it.Id);
            if (tex == null) { UIKit.Fill(UIKit.Label(box, G.Data.Items[it.Id].Name, 18, Color.white, TextAnchor.MiddleCenter).rectTransform, 4); return null; }
            bool rotate = tall && UIKit.Tex("Items/v_" + it.Id) == null && tex.width > tex.height;
            float bw = w * Cell - 16, bh = h * Cell - 16;
            float tw = rotate ? tex.height : tex.width, th = rotate ? tex.width : tex.height;
            float s = Mathf.Min(bw / tw, bh / th);
            var pic = UIKit.Picture(box, tex);
            var r = pic.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(tex.width * s, tex.height * s);
            if (rotate) r.localRotation = Quaternion.Euler(0, 0, 90);
            pic.raycastTarget = false;
            return pic;
        }

        static int it0Level(InvItem i) => i == null ? 0 : i.Level;
        void RebuildInfo()
        {
            UIKit.Clear(buttons);
            if (selected == null)
            {
                itemName.text = "";
                itemDesc.text = IsStorage ? "次のセーフルームでも取り出せます。ここで売ることもできます。"
                    : "ドラッグで移動。弾薬は弾薬の上に置くとまとまる。つかんだまま右クリック／Rで回転。" + (G.S.Status == Status.Shelter ? "選ぶと売る・捨てるもできます。" : "選ぶと使う・捨てるもできます。");
                return;
            }
            var d = G.Data.Items[selected.Id];
            itemName.text = d.Name + (it0Level(selected) > 1 ? $" LV{selected.Level}" : "");
            itemDesc.text = UIKit.Plain(d.Desc);
            var it = selected;
            if (!IsStorage && G.CanUse(it))
                UIKit.Button(buttons, G.IsDeadlyToUse(it) ? "使う(危険!)" : "使う", G.IsDeadlyToUse(it) ? UIKit.Red : UIKit.Green, () => { G.UseItem(it); ctl.AfterAction(); }, 22);
            if (TransferMode)
                UIKit.Button(buttons, IsStorage ? "取り出す" : "預ける", UIKit.Blue, () => { if (G.TransferItem(it)) { selected = null; Other?.Refresh(); } else ctl.Toast(IsStorage ? "カバンに空きがない" : "ストレージに空きがない"); Refresh(); ctl.AfterAction(); }, 22);
            if (!IsStorage && it.Id == "flashlight")
                UIKit.Button(buttons, it.Held ? "しまう" : "手に持つ", UIKit.Amber, () => { G.ToggleFlashlight(it); ctl.AfterAction(); Refresh(); }, 22);
            if (it.W != it.H) UIKit.Button(buttons, "回転", UIKit.Slate, () => { if (!G.RotateItem(it)) ctl.Toast("回せる空きがありません"); Refresh(); }, 22);
            if (G.S.Status == Status.Shelter)   // ストレージの中身も売れる
            {
                var p = G.SellPrice(it);
                if (p != null) UIKit.Button(buttons, $"売る {p}G", UIKit.Amber, () => { G.Sell(it); selected = null; ctl.AfterAction(); }, 22);
            }
            UIKit.Button(buttons, "捨てる", UIKit.Hex("#7f1d1d"), () => { G.DiscardItem(it); selected = null; ctl.AfterAction(); }, 22);
        }

        // ===== ドラッグ =====
        public bool Contains(Vector2 screenPos, Camera cam) => gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(grid, screenPos, cam);

        public Vector2Int CellAt(Vector2 screenPos, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screenPos, cam, out var lp);
            // grid の pivot は左上なので、ローカル座標 = 左上からの距離
            return new Vector2Int(Mathf.FloorToInt(lp.x / Cell), Mathf.FloorToInt(-lp.y / Cell));
        }

        public void BeginDrag(InvItem it) { selected = it; Dragging = true; RebuildInfo(); }

        // ドラッグ中：置き場所を緑／赤で見せる
        public void Preview(InvItem it, Vector2 screenPos, Camera cam, Vector2Int grab, bool rotated)
        {
            int w = rotated ? it.H : it.W, h = rotated ? it.W : it.H;
            foreach (var v in new[] { this, Other })
            {
                if (v == null || v.ghost == null) continue;
                bool over = v.Contains(screenPos, cam) && (v == this || TransferMode);
                v.ghost.gameObject.SetActive(over);
                if (!over) continue;
                var c = v.CellAt(screenPos, cam) - grab;
                bool ok = v.CanDrop(it, c.x, c.y, w, h);
                v.ghost.color = ok ? new Color(0.25f, 0.95f, 0.35f, 0.35f) : new Color(1f, 0.25f, 0.25f, 0.35f);
                UIKit.Place(v.ghost.rectTransform, c.x * Cell, c.y * Cell, w * Cell - 4, h * Cell - 4);
                v.ghost.transform.SetAsLastSibling();
            }
        }

        // 置ける：空いている、または同じ弾薬の上（まとめられる）
        bool CanDrop(InvItem it, int x, int y, int w, int h) => G.CanPlaceIn(IsStorage, w, h, x, y, it) || G.CanMergeAt(IsStorage, it, x, y) || G.CanSwapAt(it, IsStorage, x, y, w != it.W);   // 重ねた物と入れ替えもOK

        public void EndDrag(InvItem it, Vector2 screenPos, Camera cam, Vector2Int grab, bool rotated)
        {
            Dragging = false;
            foreach (var v in new[] { this, Other }) if (v != null && v.ghost != null) v.ghost.gameObject.SetActive(false);
            if (Contains(screenPos, cam))
            {
                var c = CellAt(screenPos, cam) - grab;
                bool same = c.x == it.X && c.y == it.Y && !rotated;
                if (!same && !G.PlaceItem(it, c.x, c.y, rotated) && !G.SwapItem(it, IsStorage, c.x, c.y, rotated)) ctl.Toast("そこには置けません");
            }
            else if (TransferMode && Other != null && Other.Contains(screenPos, cam))
            {
                var c = Other.CellAt(screenPos, cam) - grab;
                if (!G.TransferItemTo(it, c.x, c.y, rotated) && !G.SwapItem(it, Other.IsStorage, c.x, c.y, rotated)) ctl.Toast("そこには置けません");
                else selected = null;
                ctl.AfterAction();
            }
            Refresh(); Other?.Refresh();  // 置けなかった時は元の位置に戻して描き直す
        }

        void Select(InvItem it) { selected = selected == it ? null : it; Refresh(); }

        void ClickCell(int x, int y)
        {
            if (selected == null) return;
            if (!G.MoveItem(selected, x, y) && !G.SwapItem(selected, IsStorage, x, y, false)) ctl.Toast("そこには置けません");
            else if (!Items.Contains(selected)) selected = null;   // 弾薬がまとまって消えた
            Refresh();
        }
    }

    // アイテムをつかんで動かす。つかんでいる間は画面のいちばん上に出す（ストレージの上にも重ねて運べるように）
    public class BagItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public BagView View;
        public InvItem Item;
        Vector2Int grab;
        RectTransform rt;
        Canvas canvas;
        bool dragging, rotated;
        Vector2 lastPos; Camera lastCam;
        RawImage pic;

        public void OnBeginDrag(PointerEventData e)
        {
            rt = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            // つかんだ位置は「押した瞬間」の場所で決める（ドラッグが始まった時にはもう少し動いているため）
            var cell = View.CellAt(e.pressPosition, e.pressEventCamera);
            grab = new Vector2Int(Mathf.Clamp(cell.x - Item.X, 0, Item.W - 1), Mathf.Clamp(cell.y - Item.Y, 0, Item.H - 1));
            View.BeginDrag(Item);
            // つかんだ物をキャンバスの一番上へ（親を変えても見た目の位置は同じ）
            if (canvas != null) transform.SetParent(canvas.transform, true);
            transform.SetAsLastSibling();
            pic = GetComponentInChildren<RawImage>();
            dragging = true; rotated = false;
            lastPos = e.position; lastCam = e.pressEventCamera;
        }

        public void OnDrag(PointerEventData e)
        {
            float s = canvas != null ? canvas.scaleFactor : 1;
            if (rt != null) rt.anchoredPosition += e.delta / s;
            lastPos = e.position; lastCam = e.pressEventCamera;
            View.Preview(Item, lastPos, lastCam, grab, rotated);
        }

        void Update()
        {
            if (!dragging || !RotatePressed()) return;
            // 回す：箱の縦横を入れ替え、絵も90度回す。つかんでいる所はマウスの下のまま
            rotated = !rotated;
            float s = canvas != null ? canvas.scaleFactor : 1;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, lastPos, lastCam, out var lp); // pivot 左上 → (x, -y)
            var size = rt.sizeDelta;
            rt.sizeDelta = new Vector2(size.y, size.x);
            var nl = new Vector2(-lp.y, -lp.x);             // つかんだ点の、回した後の位置（縦横を入れ替え）
            rt.anchoredPosition += (lp - nl);
            grab = new Vector2Int(grab.y, grab.x);
            if (pic != null) pic.rectTransform.localRotation *= Quaternion.Euler(0, 0, 90);
            View.Preview(Item, lastPos, lastCam, grab, rotated);
        }

        static bool RotatePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current; var m = UnityEngine.InputSystem.Mouse.current;
            return (k != null && k.rKey.wasPressedThisFrame) || (m != null && m.rightButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1);
#endif
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragging = false;
            View.EndDrag(Item, e.position, e.pressEventCamera, grab, rotated);
            Destroy(gameObject); // 描き直すので、運んでいた絵は消す
        }
    }
}
