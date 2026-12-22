using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
public static class Run {
  public static GameData Data;
  // 1プレイ遊ばせる。結果：(クリアしたか, 最後のフェーズ, 死因)
  public static (bool clear, int phase, string death) Play(string cls, int seed, Action<GameEngine, Random> step) {
    var g = new GameEngine(Data, seed); var r = new Random(seed ^ 0x5bd1e995); g.StartGame(cls); int n = 0;
    while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && n++ < 5000) { step(g, r); if (g.S.Log.Count > 200) g.S.Log.RemoveRange(0, 150); }
    return (g.S.Status == Status.Clear, Math.Min(g.S.Phase, 100), g.S.Status == Status.GameOver ? g.S.Death.ToString() : g.S.Status == Status.Clear ? "Clear" : "Stuck");
  }
  public static string Eval(string label, Func<int, Action<GameEngine, Random>> mk, int n, int seed0, string[] classes = null) {
    classes = classes ?? new[] { "police", "doctor", "civilian" };
    var lines = new List<string>(); double allPhase = 0; int allClear = 0, total = 0;
    foreach (var cls in classes) {
      var res = Enumerable.Range(0, n).AsParallel().Select(i => Play(cls, seed0 + i, mk(seed0 + i))).ToList();
      int clear = res.Count(x => x.clear); double ph = res.Average(x => x.phase);
      var d = res.GroupBy(x => x.death).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count() * 100.0 / n:F1}%");
      var reach = new[] { 21, 41, 51, 61, 81, 100 }.Select(p => $"{p}:{res.Count(x => x.phase >= p) * 100.0 / n:F0}%");
      lines.Add($"  {cls,-9} clear {clear * 100.0 / n:F2}%  avgPhase {ph:F1}  reach[{string.Join(" ", reach)}]  {string.Join(" / ", d)}");
      allPhase += res.Sum(x => x.phase); allClear += clear; total += n;
    }
    return $"{label}: clear {allClear * 100.0 / total:F2}% avgPhase {allPhase / total:F2}\n" + string.Join("\n", lines);
  }
}
