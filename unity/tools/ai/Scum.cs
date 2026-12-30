// 戦闘だけやり直し版（bilibili の「勝率99.8%」AIと同じやり方）：戦闘が始まったら状態を保存し、
// 学習済みネットで戦闘を N 回やり直して、いちばん良い結果（HP・汚染・弾が多く残った）を採用する。戦闘以外はやり直さない。
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Reflection; using ZombieSurvival.Core;
public static class Scum {
  static readonly FieldInfo RngField = typeof(GameEngine).GetField("rng", BindingFlags.Instance | BindingFlags.NonPublic);
  static readonly PropertyInfo SProp = typeof(GameEngine).GetProperty("S");
  static double Score(GameEngine c) {
    if (c.S.Status == Status.GameOver) return -1000 + c.S.Phase;
    if (c.S.Status == Status.Clear) return 10000;
    return c.S.Hp - c.S.Infection * 0.7 + c.S.AmmoCount * 2 + c.S.Hunger * 0.2 + c.S.Bag.Count(i => i.Id == "flare" || i.Id == "medkit" || i.Id == "stun_gun" || i.Id == "molotov") * 8;
  }
  public static void Main(string[] a) {
    Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
    Feat.Init(); var net = Net.Load(a[0]); int n = int.Parse(a[1]), N = int.Parse(a[2]), seed0 = int.Parse(a[3]);
    var cls = new[] { "police", "doctor", "civilian" }; var sw = System.Diagnostics.Stopwatch.StartNew();
    var res = Enumerable.Range(0, n).AsParallel().WithDegreeOfParallelism(Environment.ProcessorCount).Select(i => {
      var g = new GameEngine(Run.Data, seed0 + i); var r = new Random((seed0 + i) * 7 + i % 3); g.StartGame(cls[i % 3]);
      var b = new RLBot(net, true); int s = 0;
      while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && s++ < 6000) {
        if (g.S.Status == Status.Encounter || g.S.Status == Status.Boss) {
          GameEngine best = null; double bv = double.MinValue;
          for (int k = 0; k < N; k++) {
            var log = g.S.Log; g.S.Log = new List<LogEntry>(); var c = DeepClone.Copy(g); g.S.Log = log;
            RngField.SetValue(c, new Random(r.Next())); var rr = new Random(r.Next()); int t = 0;
            while ((c.S.Status == Status.Encounter || c.S.Status == Status.Boss) && t++ < 200) b.Act(c, rr);
            double v = Score(c); if (v > bv) { bv = v; best = c; }
          }
          best.S.Log = g.S.Log; SProp.SetValue(g, best.S); RngField.SetValue(g, RngField.GetValue(best));
          continue;
        }
        b.Act(g, r); if (g.S.Log.Count > 200) g.S.Log.RemoveRange(0, 150);
      }
      return new { Ph = Math.Min(g.S.Phase, 100), Clear = g.S.Status == Status.Clear };
    }).ToList();
    Console.WriteLine($"戦闘だけやり直し（最大{N}回）：{n}ゲーム 平均フェーズ {res.Average(x => x.Ph):F2}・81以上 {res.Count(x => x.Ph >= 81) * 100.0 / n:F2}%・クリア {res.Count(x => x.Clear)}（{res.Count(x => x.Clear) * 100.0 / n:F1}%）（{sw.Elapsed.TotalSeconds:F0}秒）");
  }
}
