// 失敗から学ぶ：同じ死に方を繰り返さないように、考え方の数値を直していく
//  1) 決まった種で何百回も遊ばせ、死に方を「原因（体力/空腹/汚染）×場所（ステージ）×相手（敵・ボス・ハプニング）」で数える
//  2) 一番多い死に方に効く直し方だけを試し、点数（平均フェーズ＋クリア）が上がった時だけ採用する（教訓として記録）
//  3) 効く直し方がなくなった死に方は「試し済み」にして、次に多い死に方へ
//  4) 最後に、見たことのない新しい種で確かめる（たまたま当たった直し方ではないか）
using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;

public class GameResult { public bool Clear; public int Phase; public string Bucket; }

public static class Learn2 {
  static readonly string[] St = { "農場", "住宅街", "学校", "警察署", "病院", "モール", "空港", "館", "刑務所", "脱出地点" };
  static readonly Dictionary<string, string> EnemyJa = new Dictionary<string, string> { {"normal","ゾンビ"},{"runner","ランナー"},{"spreader","スプレッダー"},{"brute","ブルート"},{"horde","大群"},{"mutant","ミュータント"},{"riot","機動隊"},{"titan","タイタン"} };

  public static GameResult PlayOne(string cls, int seed, Func<Action<GameEngine, Random>> mk) {
    var g = new GameEngine(Run.Data, seed); var r = new Random(seed ^ 0x5bd1e995); g.StartGame(cls); int n = 0;
    var step = mk(); string lastCtx = "event";
    while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && n++ < 6000) {
      if (g.S.Status == Status.Encounter) lastCtx = "enemy:" + g.S.CurrentEnemy.Type + (new[] { "handgun", "shotgun", "rocket_launcher", "crowbar" }.Any(g.CanUseWeapon) ? "" : "|丸腰");
      else if (g.S.Status == Status.Boss) lastCtx = "boss";
      else if (g.S.Status == Status.Choice) lastCtx = "event";
      else if (g.S.Status == Status.Explore) lastCtx = "event";
      step(g, r);
      if (g.S.Log.Count > 200) g.S.Log.RemoveRange(0, 150);
    }
    int stg = Math.Min(9, (Math.Min(g.S.Phase, 100) - 1) / 10);
    string b = g.S.Status == Status.Clear ? "clear" : g.S.Death == DeathCause.Hp ? $"HP|{stg}|{lastCtx}" : g.S.Death == DeathCause.Hunger ? $"空腹|{stg}" : $"汚染|{stg}";
    return new GameResult { Clear = g.S.Status == Status.Clear, Phase = Math.Min(g.S.Phase, 100), Bucket = b };
  }

  public static List<GameResult> Batch(Dictionary<string, double> k, int n, int seed0, bool plan = false, int K = 0, int H = 0) {
    var cls = new[] { "police", "doctor", "civilian" };
    return Enumerable.Range(0, n * 3).AsParallel().AsOrdered().Select(i => PlayOne(cls[i % 3], seed0 + i / 3,
      () => plan ? (Action<GameEngine, Random>)new Planner(new ClearBot(k), K, H).Step : new ClearBot(k).Step)).ToList();
  }
  public static double Score(List<GameResult> r) => r.Average(x => x.Phase) + 300.0 * r.Count(x => x.Clear) / r.Count;

  public static string Describe(string bucket) {
    var p = bucket.Split('|'); if (p[0] == "clear") return "クリア";
    string where = St[int.Parse(p[1])];
    if (p[0] != "HP") return $"{where}で{(p[0] == "空腹" ? "餓死" : "汚染で死亡")}";
    string who = p[2] == "boss" ? "ボス" : p[2] == "event" ? "ハプニング" : EnemyJa.TryGetValue(p[2].Substring(6), out var j) ? j : p[2];
    return $"{where}で{who}にやられた" + (p.Length > 3 ? "（戦える武器なし）" : "");
  }

  // 死に方 → 試す直し方（数値の名前と、足す量）
  static List<Tuple<string, Dictionary<string, double>>> Fixes(string bucket) {
    var p = bucket.Split('|'); int stg = int.Parse(p[1]);
    var L = new List<Tuple<string, Dictionary<string, double>>>();
    Action<string, string, double> add = (d, key, v) => L.Add(Tuple.Create(d, new Dictionary<string, double> { { key, v } }));
    string foodKey = stg >= 8 ? "food8" : stg >= 7 ? "food7" : stg >= 4 ? "food4" : "food0";
    string ammoKey = stg >= 8 ? "ammo8" : stg >= 6 ? "ammo6" : "ammo4";
    if (p[0] == "空腹") {
      add("食料を多めに持つ", foodKey, +1); add("食料をもっと多めに持つ", foodKey, +2);
      add("逃げる回数（空腹）をもっと嫌う", "costHunger", +0.3); add("食料の持ちすぎをやめる", foodKey, -1);
    } else if (p[0] == "汚染") {
      if (stg == 4) { add("病院の前に抗生剤を多めに", "anti_nomask", +1); }
      add("抗生剤を早めに使う", "antiAt", -6); add("汚染をもっと嫌って戦う相手を選ぶ", "costInf", +0.4);
      add("抗生剤を常に多めに", "anti_mask", +1);
    } else if (p[2] == "boss") {
      add("ボス戦で早めに回復", "bossHeal", +10); add("ボス前に弾を多めに", "ammo8", +4); add("ボス前に体力を満タン近くに", "preBossHp", +12);
      add("後半に救急箱を多めに", "medkit6", +1); add("後半に発煙筒を多めに", "flare6", +1);
    } else if (p.Length > 3) {   // 戦える武器がない状態で死んだ
      add("銃を優先して買う", "wGun", +0.6); add("銃をもっと優先して買う", "wGun", +1.5);
      add("バールを優先して買う", "wCrowbar", +6); add("弾を多めに買っておく", ammoKey, +5);
      add("弾を惜しまず使う…の逆（弾を節約）", "costAmmo", +2); add("食料の買いすぎを控えてお金を武器へ", "wFood", -0.3);
      add("回復の買いすぎを控えてお金を武器へ", "wHeal", -0.3); add("逃げる回数（空腹）をもっと嫌う", "costHunger", +0.3);
    } else {
      add("体力が減るのをもっと嫌う", "costHp", +0.3); add("体力が低い時はもっと慎重に", "lowHpFear", +20);
      add("包帯を早めに使う", "healBandage", +8); add("救急箱を早めに使う", "healMedkit", +8);
      add("死ぬかもしれない戦いを強く避ける", "deathPenalty", +200); add("弾を惜しまず使う", "costAmmo", -1);
      add("弾を多めに買っておく", ammoKey, +4); add("ロケランを惜しまず使う", "costRocket", -15);
      add("バール・素手で殴るのを控える", "meleeBias", +8); add("バール・素手でも積極的に戦う", "meleeBias", -6);
      add("体力の心配を減らす（攻めて稼ぐ）", "costHp", -0.25);
      if (stg >= 6) add("後半に救急箱を多めに", "medkit6", +1);
    }
    return L;
  }

  public static void Main(string[] a) {
    Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
    int N = int.Parse(a[0]); int iters = int.Parse(a[1]); string outDir = a[2];
    int trainSeed = 3100000;
    var k = new Dictionary<string, double>(ClearBot.Defaults);
    var log = new StreamWriter(Path.Combine(outDir, "lessons.txt")) { AutoFlush = true };
    var cur = Batch(k, N, trainSeed); double curS = Score(cur);
    log.WriteLine($"はじめ：点数 {curS:F2}（平均フェーズ {cur.Average(x => x.Phase):F1}、クリア {cur.Count(x => x.Clear)}/{cur.Count}）");
    var tried = new HashSet<string>();
    for (int it = 0; it < iters; it++) {
      // 一番多い死に方（まだ直し方が残っているもの）
      var buckets = cur.Where(x => !x.Clear).GroupBy(x => x.Bucket).OrderByDescending(gp => gp.Count()).ToList();
      var top = buckets.FirstOrDefault(gp => !tried.Contains(gp.Key));
      if (top == null) { log.WriteLine("すべての死に方を試し終えた"); break; }
      double share = top.Count() * 100.0 / cur.Count;
      var fixes = Fixes(top.Key);
      double bestS = curS; Dictionary<string, double> bestK = null; string bestDesc = null; List<GameResult> bestR = null;
      foreach (var fx in fixes) { var desc = fx.Item1; var delta = fx.Item2;
        var k2 = new Dictionary<string, double>(k);
        foreach (var kv in delta) k2[kv.Key] = Math.Max(0, k2[kv.Key] + kv.Value);
        var r = Batch(k2, N, trainSeed); double s = Score(r);
        if (s > bestS + 0.05) { bestS = s; bestK = k2; bestDesc = desc; bestR = r; }
      }
      if (bestK == null) { tried.Add(top.Key); log.WriteLine($"[{it + 1}] 「{Describe(top.Key)}」({share:F1}%)：効く直し方が見つからなかった（試し済みに）"); continue; }
      int before = top.Count(), after = bestR.Count(x => x.Bucket == top.Key);
      log.WriteLine($"[{it + 1}] 「{Describe(top.Key)}」({share:F1}%) → 教訓「{bestDesc}」：その死に方 {before}→{after} 回、点数 {curS:F2}→{bestS:F2}");
      k = bestK; cur = bestR; curS = bestS;
      tried.Clear();   // 数値が変わったので、前に効かなかった直し方もまた効くかもしれない
    }
    File.WriteAllLines(Path.Combine(outDir, "learned.tsv"), k.Select(kv => $"{kv.Key}\t{kv.Value}"));
    log.WriteLine("学んだ数値：" + string.Join(", ", k.Where(kv => kv.Value != ClearBot.Defaults[kv.Key]).Select(kv => $"{kv.Key} {ClearBot.Defaults[kv.Key]}→{kv.Value}")));
    // 新しい種で確かめる
    var test0 = Batch(new Dictionary<string, double>(ClearBot.Defaults), N, 7700000); var test1 = Batch(k, N, 7700000);
    log.WriteLine($"新しい種で確認：学ぶ前 {Score(test0):F2}（平均{test0.Average(x => x.Phase):F1}）→ 学んだ後 {Score(test1):F2}（平均{test1.Average(x => x.Phase):F1}、クリア {test1.Count(x => x.Clear)}/{test1.Count}）");
    log.WriteLine("新しい種での死に方（学んだ後）：");
    foreach (var gp in test1.GroupBy(x => x.Bucket).OrderByDescending(gp => gp.Count()).Take(12)) log.WriteLine($"  {Describe(gp.Key)} {gp.Count() * 100.0 / test1.Count:F1}%");
    log.Close();
  }
}
