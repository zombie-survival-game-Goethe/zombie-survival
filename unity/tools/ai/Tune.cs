using System; using System.IO; using System.Linq; using ZombieSurvival.Core;
// 山登り：設定を少しずつ変え、同じ乱数のゲームで平均フェーズが上がったら採用
class Tune { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  int n = int.Parse(a[0]), iters = int.Parse(a[1]);
  var rnd = new Random(7);
  double[] lo = { 30, 15, 25, 15, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, hi = { 95, 70, 90, 80, 100, 6, 4, 1, 1, 1, 1, 0, 101, 15, 101, 1, 101 };
  Func<double[], double> score = p => {
    var classes = new[] { "police", "doctor", "civilian" };
    return classes.Sum(c => Enumerable.Range(0, n).AsParallel().Select(i => { var r = Run.Play(c, 500000 + i, new Bot(p).Step); return r.phase + (r.clear ? 60 : 0); }).Average()) / 3;
  };
  var best = Bot.Default; double bs = score(best);
  Console.WriteLine($"start {bs:F3}");
  for (int it = 0; it < iters; it++) {
    var c = (double[])best.Clone();
    int k = rnd.Next(c.Length); if (k == 11) continue;
    bool binary = hi[k] == 1 && lo[k] == 0;
    if (binary) c[k] = 1 - c[k];
    else c[k] = Math.Max(lo[k], Math.Min(hi[k], c[k] + (rnd.NextDouble() - 0.5) * (hi[k] - lo[k]) * 0.5));
    if (k == 5 || k == 6 || k == 13) c[k] = Math.Round(c[k]);
    double s = score(c);
    if (s > bs) { bs = s; best = c; Console.WriteLine($"it{it} {Bot.Names[k]}={c[k]:F1} -> {bs:F3}"); }
  }
  Console.WriteLine("best " + string.Join(", ", best.Select(x => x.ToString("F1"))));
}}
