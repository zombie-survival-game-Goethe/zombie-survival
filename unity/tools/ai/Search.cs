// テスト時の探索（AlphaDefect の「先読み」）：判断のたびに、選べる行動それぞれをゲームのコピーで K 回ずつ試す。
// 試した先は学習済みネットで続きを遊び、H 回判断したところで「進んだフェーズ＋ネットの価値（この先の見込み）」で採点。
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Reflection; using ZombieSurvival.Core;
public class SearchBot {
  static readonly FieldInfo RngField = typeof(GameEngine).GetField("rng", BindingFlags.Instance | BindingFlags.NonPublic);
  public RLBot B; int K, H; float[] h1, h2, o;
  public SearchBot(Net n, int k, int h) { B = new RLBot(n, true); K = k; H = h; h1 = new float[n.H]; h2 = new float[n.H]; o = new float[n.A + 1]; }
  float Value(GameEngine g) { if (!RLBot.IsDecision(g)) return 0; var x = Feat.Make(g); B.Pol.Forward(x, h1, h2, o); return o[B.Pol.A]; }
  double Rollout(GameEngine c, Random rr, int ph0) {
    int dec = 0, n = 0;
    while (c.S.Status != Status.GameOver && c.S.Status != Status.Clear && n++ < 400) {
      if (RLBot.IsDecision(c)) { if (dec++ >= H) break; }
      B.Act(c, rr); if (c.S.Log.Count > 50) c.S.Log.Clear();
    }
    double prog = (Math.Min(c.S.Phase, 100) - ph0) / 100.0;
    if (c.S.Status == Status.Clear) return prog + 2;
    if (c.S.Status == Status.GameOver) return prog;
    return prog + Value(c);
  }
  public void Act(GameEngine g, Random r) {
    var S = g.S;
    if (!RLBot.IsDecision(g)) { B.Act(g, r); return; }
    // 戦闘の前処理（懐中電灯・アイテム使用）は B と同じ
    if (S.Status == Status.Encounter) { var fl = S.Bag.FirstOrDefault(i => i.Id == "flashlight" && i.Charge > 0); if (fl != null && !fl.Held) g.ToggleFlashlight(fl); }
    B.UseItems(g);
    if (!RLBot.IsDecision(g)) { B.Act(g, r); return; }
    var mask = Feat.Mask(g); var acts = Enumerable.Range(0, Feat.A).Where(i => mask[i]).ToList();
    if (acts.Count == 1) { B.Apply(g, r, acts[0]); return; }
    int baseSeed = r.Next(); int ph0 = Math.Min(S.Phase, 100);
    int best = acts[0]; double bestV = double.MinValue;
    foreach (var a in acts) {
      double sum = 0;
      for (int k = 0; k < K; k++) {
        var log = g.S.Log; g.S.Log = new List<LogEntry>(); var c = DeepClone.Copy(g); g.S.Log = log;
        RngField.SetValue(c, new Random(baseSeed + k * 7919)); var rr = new Random(baseSeed + k * 104729);
        B.Apply(c, rr, a);
        sum += Rollout(c, rr, ph0);
      }
      if (sum / K > bestV) { bestV = sum / K; best = a; }
    }
    B.Apply(g, r, best);
  }
}
public static class SearchMain {
  public static void Main(string[] a) {
    Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
    Feat.Init(); var net = Net.Load(a[0]); int n = int.Parse(a[1]), K = int.Parse(a[2]), H = int.Parse(a[3]), seed0 = int.Parse(a[4]);
    var cls = new[] { "police", "doctor", "civilian" }; var sw = System.Diagnostics.Stopwatch.StartNew();
    var res = Enumerable.Range(0, n).AsParallel().WithDegreeOfParallelism(Environment.ProcessorCount).Select(i => {
      var g = new GameEngine(Run.Data, seed0 + i); var r = new Random((seed0 + i) * 7 + i % 3); g.StartGame(cls[i % 3]);
      var sb = new SearchBot(net, K, H); int s = 0;
      while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && s++ < 6000) { sb.Act(g, r); if (g.S.Log.Count > 200) g.S.Log.RemoveRange(0, 150); }
      return new { Ph = Math.Min(g.S.Phase, 100), Clear = g.S.Status == Status.Clear };
    }).ToList();
    Console.WriteLine($"先読みあり K={K} H={H}：{n}ゲーム 平均フェーズ {res.Average(x => x.Ph):F2}・81以上 {res.Count(x => x.Ph >= 81) * 100.0 / n:F2}%・クリア {res.Count(x => x.Clear)}（{sw.Elapsed.TotalSeconds:F0}秒）");
  }
}
