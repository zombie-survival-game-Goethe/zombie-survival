// 狙って撃つ仕組み（画面の見え方とは別に、計算だけ）
// 座標はブラウザ版と同じ 480×320 の仮想画面（左上が 0,0、下向きが +y）
using System;

namespace ZombieSurvival.Core
{
    public struct Box
    {
        public double X, Y, W, H;
        public Box(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        public static Box? Union(Box? a, Box? b)
        {
            if (a == null) return b; if (b == null) return a;
            var p = a.Value; var q = b.Value;
            double x0 = Math.Min(p.X, q.X), y0 = Math.Min(p.Y, q.Y);
            double x1 = Math.Max(p.X + p.W, q.X + q.W), y1 = Math.Max(p.Y + p.H, q.Y + q.H);
            return new Box(x0, y0, x1 - x0, y1 - y0);
        }
    }

    public struct Circle { public double X, Y, R; }

    // 絵の中の、透明でない部分（ピクセル単位。y は上から）
    public struct PixelBounds { public int X0, Y0, X1, Y1; }

    public static class Aim
    {
        public const double ViewW = 480, ViewH = 320, GroundY = 302;

        // 頭の当たり判定（円）。ボスは顔
        public static Circle Head(Box b, bool boss) => new Circle
        {
            X = b.X + b.W / 2,
            Y = b.Y + b.H * (boss ? 0.16 : 0.11),
            R = Math.Max(10, Math.Min(b.W * (boss ? 0.22 : 0.3), b.H * (boss ? 0.16 : 0.12)))
        };

        public static AimZone Zone(double x, double y, Box? box, bool boss)
        {
            if (box == null) return AimZone.Miss;
            var b = box.Value; var h = Head(b, boss);
            double d = Math.Sqrt((x - h.X) * (x - h.X) + (y - h.Y) * (y - h.Y));
            if (d < h.R * 0.3) return AimZone.Crit;
            if (d < h.R) return AimZone.Head;
            if (y >= b.Y && y <= b.Y + b.H && x >= b.X + b.W * 0.08 && x <= b.X + b.W * 0.92) return AimZone.Body;
            return AimZone.Miss;
        }

        // 敵の立ち位置：遭遇から 0.55秒で奥から近づき、そのあと左右に揺れる
        // t: 遭遇してからの秒数 / now: ゲーム開始からの秒数
        public static void EnemyLayout(EnemyViewDef cfg, double t, double now, out double cx, out double foot, out double h)
        {
            double k = Math.Min(1, t / 0.55);
            double ease = 1 - Math.Pow(1 - k, 3);
            double ms = now * 1000;
            double sway = Math.Sin(ms * cfg.Speed) * cfg.Sway * ease;
            double bob = Math.Abs(Math.Sin(ms * cfg.Speed * 2.2)) * 4 * ease;
            cx = ViewW / 2 + sway;
            foot = GroundY - (1 - ease) * 50 - bob;
            h = cfg.H * (0.32 + 0.68 * ease);
        }

        // 絵を「体の高さが h、体の真ん中が cx、足元が foot」になるように置く。戻り値は絵全体の位置と、体の範囲
        public static Box PlaceSprite(int texW, int texH, PixelBounds b, double cx, double foot, double h, out Box body)
        {
            double bh = b.Y1 - b.Y0 + 1, bw = b.X1 - b.X0 + 1;
            double s = h / bh;
            double x = cx - (b.X0 + bw / 2) * s, y = foot - (b.Y1 + 1) * s;
            body = new Box(x + b.X0 * s, y + b.Y0 * s, bw * s, bh * s);
            return new Box(x, y, texW * s, texH * s);
        }

        // 大群：ゾンビ5体を奥と手前に並べる（dx, dy, 大きさ）
        public static readonly double[][] HordeSpots = {
            new[] { -75.0, -22, 0.6 }, new[] { 75.0, -22, 0.6 }, new[] { -130.0, -8, 0.8 }, new[] { 130.0, -8, 0.8 }, new[] { 0.0, 0, 1 } };
    }

    // 勝手に動きまわる照準。行き先へまっすぐ進み、着いたら次の行き先を決める（一定の割合で頭の近く）
    public class Aimer
    {
        public double X, Y;
        double wx, wy; bool hasWay;
        readonly Random rng;
        public string Weapon;
        public bool BossMode;
        public double Steady = 1;   // 銃を強化すると小さくなる（手ぶれ）

        public Aimer(string weapon, bool bossMode, Random rng)
        {
            Weapon = weapon; BossMode = bossMode; this.rng = rng;
            X = 60 + rng.NextDouble() * 360; Y = 250;
        }

        void NewTarget(Box? box, double nearHead)
        {
            if (box != null && rng.NextDouble() < nearHead)
            {
                var h = Aim.Head(box.Value, BossMode);
                wx = h.X + (rng.NextDouble() - 0.5) * 26 * Steady; wy = h.Y + (rng.NextDouble() - 0.5) * 22 * Steady; // 頭のすぐ近くを通る
            }
            else { wx = 40 + rng.NextDouble() * 400; wy = 40 + rng.NextDouble() * 240; }
            hasWay = true;
        }

        public void Update(double dt, Box? box, double speed, double nearHead)
        {
            if (!hasWay) NewTarget(box, nearHead);
            double dx = wx - X, dy = wy - Y, d = Math.Sqrt(dx * dx + dy * dy), step = speed * dt;
            if (d <= step) { X = wx; Y = wy; NewTarget(box, nearHead); }
            else { X += dx / d * step; Y += dy / d * step; }
        }
    }
}
