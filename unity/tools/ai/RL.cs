// 強化学習AI（スレスパ2の「AlphaDefect」と同じ考え方：PPO＋先読み）
//  ・画面なしの高速シミュレーターで何百万回も判断させる
//  ・報酬：進んだフェーズ（/100）＋クリアで大きなボーナス
//  ・ニューラルネット（方策と価値）が「戦闘・ボス・ハプニング・アイテム」の判断を担当
//    （買い物・作業台・カバン整理は、今いちばん強いAI＝ClearBot のやり方を使う）
//  ・最初は ClearBot のまねで土台を作り（行動クローニング）、そこから PPO で自分で強くなる
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Threading.Tasks; using ZombieSurvival.Core;

public class Net {
  public int I, H, A; public float[] W1, B1, W2, B2, W3, B3;   // 出力 = A個の行動 + 価値1
  float[][] m, v; int t;
  public Net(int i, int h, int a, int seed) {
    I = i; H = h; A = a; var r = new Random(seed);
    Func<int, int, float[]> init = (n, fan) => Enumerable.Range(0, n).Select(_ => (float)((r.NextDouble() * 2 - 1) * Math.Sqrt(6.0 / fan))).ToArray();
    W1 = init(I * H, I + H); B1 = new float[H]; W2 = init(H * H, H + H); B2 = new float[H]; W3 = init(H * (A + 1), H + A); B3 = new float[A + 1];
    for (int k = 0; k < H * A; k++) W3[k] *= 0.1f;
    var ps = Params(); m = ps.Select(p => new float[p.Length]).ToArray(); v = ps.Select(p => new float[p.Length]).ToArray();
  }
  public float[][] Params() => new[] { W1, B1, W2, B2, W3, B3 };
  public Net Clone() { var n = (Net)MemberwiseClone(); n.W1 = (float[])W1.Clone(); n.B1 = (float[])B1.Clone(); n.W2 = (float[])W2.Clone(); n.B2 = (float[])B2.Clone(); n.W3 = (float[])W3.Clone(); n.B3 = (float[])B3.Clone(); return n; }
  public void Forward(float[] x, float[] h1, float[] h2, float[] o) {
    for (int j = 0; j < H; j++) { float s = B1[j]; for (int i = 0; i < I; i++) s += x[i] * W1[i * H + j]; h1[j] = (float)Math.Tanh(s); }
    for (int j = 0; j < H; j++) { float s = B2[j]; for (int i = 0; i < H; i++) s += h1[i] * W2[i * H + j]; h2[j] = (float)Math.Tanh(s); }
    for (int k = 0; k <= A; k++) { float s = B3[k]; for (int i = 0; i < H; i++) s += h2[i] * W3[i * (A + 1) + k]; o[k] = s; }
  }
  // 出力の勾配 go を受けて、パラメータの勾配 g に足す
  public void Backward(float[] x, float[] h1, float[] h2, float[] go, float[][] g) {
    var gh2 = new float[H]; var gh1 = new float[H];
    for (int i = 0; i < H; i++) { float s = 0; for (int k = 0; k <= A; k++) { g[4][i * (A + 1) + k] += h2[i] * go[k]; s += W3[i * (A + 1) + k] * go[k]; } gh2[i] = s * (1 - h2[i] * h2[i]); }
    for (int k = 0; k <= A; k++) g[5][k] += go[k];
    for (int i = 0; i < H; i++) { float s = 0; for (int j = 0; j < H; j++) { g[2][i * H + j] += h1[i] * gh2[j]; s += W2[i * H + j] * gh2[j]; } gh1[i] = s * (1 - h1[i] * h1[i]); }
    for (int j = 0; j < H; j++) g[3][j] += gh2[j];
    for (int i = 0; i < I; i++) { if (x[i] == 0) continue; for (int j = 0; j < H; j++) g[0][i * H + j] += x[i] * gh1[j]; }
    for (int j = 0; j < H; j++) g[1][j] += gh1[j];
  }
  public void Adam(float[][] g, float lr, float scale) {
    t++; float b1 = 0.9f, b2 = 0.999f; float c1 = 1 - (float)Math.Pow(b1, t), c2 = 1 - (float)Math.Pow(b2, t);
    var ps = Params();
    // 勾配のクリップ
    double norm = 0; foreach (var gg in g) foreach (var x in gg) norm += (double)x * x * scale * scale; norm = Math.Sqrt(norm); float clip = norm > 1.0 ? (float)(1.0 / norm) : 1f;
    for (int p = 0; p < ps.Length; p++) for (int i = 0; i < ps[p].Length; i++) {
      float gr = g[p][i] * scale * clip; m[p][i] = b1 * m[p][i] + (1 - b1) * gr; v[p][i] = b2 * v[p][i] + (1 - b2) * gr * gr;
      ps[p][i] -= lr * (m[p][i] / c1) / ((float)Math.Sqrt(v[p][i] / c2) + 1e-8f);
    }
  }
  public void Save(string path) { using (var w = new BinaryWriter(File.Create(path))) { w.Write(I); w.Write(H); w.Write(A); foreach (var p in Params()) foreach (var x in p) w.Write(x); } }
  public static Net Load(string path) { using (var r = new BinaryReader(File.OpenRead(path))) { var n = new Net(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), 0); foreach (var p in n.Params()) for (int i = 0; i < p.Length; i++) p[i] = r.ReadSingle(); return n; } }
}

public class Sample { public float[] X; public bool[] Mask; public int Act; public float LogP, V, Ret, Adv; public int Phase; }

public static class Feat {
  public const int A = 17;   // 0-10 戦闘／ボス、11-13 選択肢、14 拾う、15 捨てる、16 すぐ使う
  public static readonly string[] EncW = { "rocket_launcher", "shotgun", "handgun", "crowbar", "fist", "molotov" };
  static readonly string[] Enemies = { "normal", "runner", "spreader", "brute", "horde", "mutant", "riot", "titan", "guard" };
  static readonly string[] Food = { "canned_food", "cooked_meat", "dog_food", "raw_meat" };
  static string[] itemIds;
  public static int N;
  public static void Init() { itemIds = Run.Data.Items.Keys.OrderBy(k => k).ToArray(); N = 4 + 10 + 1 + 5 + 19 + 2 + 9 + 4 + 8 + 4 + 16 + 4 + itemIds.Length + 1; }
  static int Hash(string s) { unchecked { int h = 17; foreach (var c in s) h = h * 31 + c; return (h & 0x7fffffff) % 16; } }
  public static float[] Make(GameEngine g) {
    var S = g.S; var x = new float[N]; int k = 0;
    x[k + (S.Status == Status.Encounter ? 0 : S.Status == Status.Boss ? 1 : S.Status == Status.Choice ? 2 : 3)] = 1; k += 4;
    x[k + Math.Min(9, Math.Max(0, S.StageIndex))] = 1; k += 10;
    x[k++] = ((S.Phase - 1) % 10) / 10f;
    x[k++] = S.Hp / 100f; x[k++] = S.Hunger / 100f; x[k++] = S.Infection / 100f; x[k++] = Math.Min(S.Gold, 60) / 30f; x[k++] = Math.Min(S.AmmoCount, 30) / 15f;
    Func<string, int> c = id => S.Bag.Count(i => i.Id == id);
    foreach (var id in new[] { "handgun", "shotgun", "rocket_launcher", "crowbar", "molotov", "flare", "extinguisher", "bottle", "medkit", "bandage", "antibiotics", "gas_mask", "lighter" }) x[k++] = Math.Min(3, c(id)) / 2f;
    x[k++] = S.Bag.Where(i => i.Id == "stun_gun").Sum(i => i.Uses) / 3f;
    x[k++] = S.Bag.Count(i => Food.Contains(i.Id)) / 5f;
    x[k++] = g.LevelOf("armor") / 3f;
    x[k++] = S.Bag.Where(i => i.Id == "flashlight").Select(i => i.Charge).DefaultIfEmpty(0).Max() / 100f;
    int used = S.Bag.Sum(i => i.W * i.H); x[k++] = (S.Cols * S.Rows - used) / 15f;
    x[k++] = g.LevelOf("handgun") / 3f + g.LevelOf("shotgun") / 3f;
    x[k++] = (float)g.Evasion; x[k++] = S.CurrentEnemy != null ? (float)g.FleeChance : 0;
    var e = S.CurrentEnemy;
    if (e != null) { int ei = Array.IndexOf(Enemies, e.Type); if (ei >= 0) x[k + ei] = 1; } k += 9;
    if (e != null) { x[k] = e.Hp / 120f; x[k + 1] = g.DamageTaken(e.Def.Dmg) / 40f; x[k + 2] = e.Def.InfPenalty / 20f; x[k + 3] = e.Def.DeathGas / 40f; } k += 4;
    foreach (var w in new[] { "handgun", "shotgun", "crowbar", "fist" }) {
      if (e != null && g.CanUseWeapon(w)) { x[k] = 1; x[k + 1] = Math.Min(10, g.ShotsLeft(w)) / 10f; }
      k += 2;
    }
    if (S.Status == Status.Boss && S.Boss != null) { x[k] = S.Boss.Hp / 50f; var id = S.Boss.NextAttack.Id; x[k + (id == "rush" ? 1 : id == "explode" ? 2 : 3)] = 1; } k += 4;
    if (S.Status == Status.Choice && S.Choice.Count > 0) { x[k + Hash(S.Choice[0].Label)] = 1; } k += 16;
    if (S.Status == Status.Choice) { x[k] = S.Choice.Count / 3f; for (int i = 0; i < 3; i++) x[k + 1 + i] = i < S.Choice.Count && !S.Choice[i].Disabled ? 1 : 0; } k += 4;
    if (S.Status == Status.ItemFound && S.FoundItems.Count > 0) { int ii = Array.IndexOf(itemIds, S.FoundItems[0].Id); if (ii >= 0) x[k + ii] = 1; } k += itemIds.Length;
    x[k++] = S.Status == Status.ItemFound && g.CanUseFoundNow ? 1 : 0;
    return x;
  }
  public static bool[] Mask(GameEngine g) {
    var S = g.S; var m = new bool[A];
    if (S.Status == Status.Encounter) {
      for (int i = 0; i < 6; i++) m[i] = g.CanUseWeapon(EncW[i]);
      m[6] = S.Has("flare"); m[7] = S.Has("extinguisher"); m[8] = g.HasStunCharge; m[9] = true; m[10] = g.CanThrowBottle;
    } else if (S.Status == Status.Boss) {
      for (int i = 0; i < 6; i++) m[i] = g.CanBossWeapon(EncW[i]);
      m[6] = S.Has("flare"); m[7] = S.Has("extinguisher"); m[8] = g.HasStunCharge;
      if (!m.Take(9).Any(b => b)) m[4] = true;   // 何もなければ素手
    } else if (S.Status == Status.Choice) {
      for (int i = 0; i < 3; i++) m[11 + i] = i < S.Choice.Count && !S.Choice[i].Disabled;
    } else if (S.Status == Status.ItemFound && S.FoundItems.Count > 0) {
      m[14] = true; m[15] = true; m[16] = g.CanUseFoundNow && !g.IsDeadlyToUseFound;
    }
    return m;
  }
}

// ネットで判断するAI（判断以外は ClearBot と同じ）
public class RLBot : ClearBot {
  public Net Pol; public bool Greedy; public List<Sample> Log; public Func<GameEngine, int> Teacher;   // Teacher があれば「お手本」の行動も記録（まね学習用）
  public List<int> TeacherActs;
  float[] h1, h2, o;
  public RLBot(Net n, bool greedy) : base() { Pol = n; Greedy = greedy; h1 = new float[n.H]; h2 = new float[n.H]; o = new float[n.A + 1]; }
  public static bool IsDecision(GameEngine g) { var st = g.S.Status; return st == Status.Encounter || st == Status.Boss || st == Status.Choice || (st == Status.ItemFound && g.S.FoundItems.Count > 0); }
  public int Decide(GameEngine g, Random r, out float logp, out float val, out float[] x, out bool[] mask) {
    x = Feat.Make(g); mask = Feat.Mask(g); Pol.Forward(x, h1, h2, o); val = o[Pol.A];
    double mx = double.MinValue; for (int i = 0; i < Pol.A; i++) if (mask[i]) mx = Math.Max(mx, o[i]);
    var p = new double[Pol.A]; double sum = 0; for (int i = 0; i < Pol.A; i++) if (mask[i]) { p[i] = Math.Exp(o[i] - mx); sum += p[i]; }
    int a = -1;
    if (Greedy) { double best = -1; for (int i = 0; i < Pol.A; i++) if (mask[i] && p[i] > best) { best = p[i]; a = i; } }
    else { double u = r.NextDouble() * sum; for (int i = 0; i < Pol.A; i++) if (mask[i]) { u -= p[i]; if (u <= 0) { a = i; break; } } if (a < 0) a = Array.FindLastIndex(mask, b => b); }
    logp = (float)Math.Log(p[a] / sum);
    return a;
  }
  public void Apply(GameEngine g, Random r, int a) {
    var S = g.S;
    if (S.Status == Status.Encounter) {
      if (a < 6) g.Fight(Feat.EncW[a], g.NeedsAim(Feat.EncW[a]) ? Aim(r) : AimZone.Body);
      else if (a == 6) g.UseFlare(); else if (a == 7) g.UseExtinguisher(); else if (a == 8) g.UseStunGun();
      else if (a == 9) g.Flee(); else { g.ThrowBottle(); g.Flee(); }
    } else if (S.Status == Status.Boss) {
      if (a < 6) g.BossAttack(Feat.EncW[a], g.NeedsAim(Feat.EncW[a]) ? Aim(r) : AimZone.Body);
      else g.BossEvade(a == 6 ? "flare" : a == 7 ? "extinguisher" : "stun_gun");
    } else if (S.Status == Status.Choice) g.ChooseOption(a - 11);
    else if (S.Status == Status.ItemFound) { if (a == 14) TakeOrMakeRoom(g, true); else if (a == 15) g.DiscardFoundItem(); else g.UseFoundItem(); }
  }
  public void Act(GameEngine g, Random r) {
    var S = g.S;
    if (S.Status == Status.Encounter) { var fl = S.Bag.FirstOrDefault(i => i.Id == "flashlight" && i.Charge > 0); if (fl != null && !fl.Held) g.ToggleFlashlight(fl); }
    UseItems(g);
    if (S.Status == Status.GameOver || S.Status == Status.Clear) return;
    if (IsDecision(g)) {
      int teach = Teacher != null ? Teacher(g) : -1;
      int a = Decide(g, r, out float lp, out float v, out float[] x, out bool[] mask);
      if (Log != null) Log.Add(new Sample { X = x, Mask = mask, Act = teach >= 0 && mask[teach] ? teach : a, LogP = lp, V = v, Phase = Math.Min(S.Phase, 100) });
      if (teach >= 0 && mask[teach] && Teacher != null && TeacherActs != null) { Apply(g, r, teach); return; }   // まね学習のデータ集めではお手本どおりに動く
      Apply(g, r, a); return;
    }
    if (S.Status == Status.Explore) g.NextPhase();
    else if (S.Status == Status.Shelter) { Shop(g, 0); g.LeaveShelter(); }
  }
  // お手本（ClearBot がこの場面で選ぶ行動）
  public int TeacherAction(GameEngine g, Random r) {
    var S = g.S;
    if (S.Status == Status.Encounter) {
      string t = S.CurrentEnemy.Type;
      if ((t == "horde" || t == "titan") && S.Has("flare") && S.Bag.Concat(S.Storage).Count(i => i.Id == "rocket_launcher") <= 1 && S.StageIndex >= 5) return 6;
      var best = EncounterOpts(g).OrderBy(o => OptionCost(g, o)).First();
      int wi = Array.IndexOf(Feat.EncW, best); if (wi >= 0) return wi;
      return best == "flare" ? 6 : best == "extinguisher" ? 7 : best == "stun" ? 8 : g.CanThrowBottle ? 10 : 9;
    }
    if (S.Status == Status.Boss) {
      var a = S.Boss.NextAttack;
      bool deadly = (a.Id == "rush" && S.Hp <= K["bossHeal"]) || (a.Id == "explode" && S.Infection >= 70) || (a.Id == "scream" && S.Hunger <= 30);
      var w = new[] { "rocket_launcher", "shotgun", "handgun", "crowbar", "fist" }.FirstOrDefault(g.CanBossWeapon);
      int finish = w == null ? 0 : Run.Data.Boss.WeaponDamage[w];
      if (deadly && finish < S.Boss.Hp) { if (S.Has("flare")) return 6; if (S.Has("extinguisher")) return 7; }
      return Array.IndexOf(Feat.EncW, w ?? "fist");
    }
    if (S.Status == Status.Choice) return 11 + PickChoice(g, r);
    if (S.Status == Status.ItemFound) { var id = S.FoundItems[0].Id; if (id == "car_battery") return 15; return Val(g, id) >= 3 ? 14 : 15; }
    return -1;
  }
}

public static class RL {
  static readonly string[] Cls = { "police", "doctor", "civilian" };
  public static float Reward(GameEngine g) => Math.Min(g.S.Phase, 100) / 100f + (g.S.Status == Status.Clear ? 2f : 0f);

  public class Ep { public List<Sample> S = new List<Sample>(); public float R; public int Phase; public bool Clear; }
  public static Ep Play(Net net, int seed, int cls, bool greedy, bool teacher) {
    var g = new GameEngine(Run.Data, seed); var r = new Random(seed * 7 + cls); g.StartGame(Cls[cls]);
    var b = new RLBot(net, greedy) { Log = new List<Sample>() };
    if (teacher) { b.Teacher = gg => b.TeacherAction(gg, r); b.TeacherActs = new List<int>(); }
    int n = 0;
    while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && n++ < 6000) { b.Act(g, r); if (g.S.Log.Count > 200) g.S.Log.RemoveRange(0, 150); }
    var ep = new Ep { S = b.Log, R = Reward(g), Phase = Math.Min(g.S.Phase, 100), Clear = g.S.Status == Status.Clear };
    // GAE（γ=1, λ=0.95）：毎回の報酬＝次の判断までに進んだフェーズ/100、最後にクリアのボーナス
    float lam = 0.95f, gae = 0; int n2 = ep.S.Count;
    for (int i = n2 - 1; i >= 0; i--) {
      var s = ep.S[i];
      float nextV = i + 1 < n2 ? ep.S[i + 1].V : 0f;
      int nextPh = i + 1 < n2 ? ep.S[i + 1].Phase : ep.Phase;
      float rew = (nextPh - s.Phase) / 100f + (i + 1 == n2 && ep.Clear ? 2f : 0f);
      float delta = rew + nextV - s.V;
      gae = delta + lam * gae;
      s.Adv = gae; s.Ret = gae + s.V;   // 価値の目標＝この先にもらえる報酬
    }
    if (teacher) foreach (var s in ep.S) s.Ret = (ep.Phase - s.Phase) / 100f + (ep.Clear ? 2f : 0f);   // まね学習では「この先進めたフェーズ」を価値の目標に
    return ep;
  }
  public static List<Ep> Collect(Net net, int n, int seed0, bool greedy, bool teacher) =>
    Enumerable.Range(0, n).AsParallel().WithDegreeOfParallelism(Environment.ProcessorCount).Select(i => Play(net, seed0 + i, i % 3, greedy, teacher)).ToList();

  // 1回分の学習（mode: 0=まね学習, 1=PPO）
  public static void Train(Net net, List<Sample> data, int epochs, int mb, float lr, int mode, Random rnd, out float lossOut) {
    lossOut = 0; int T = Environment.ProcessorCount;
    float meanAdv = 0, stdAdv = 1;
    if (mode == 1) { var adv = data.Select(s => s.Adv).ToArray(); meanAdv = adv.Average(); stdAdv = (float)Math.Sqrt(adv.Select(a => (a - meanAdv) * (a - meanAdv)).Average()) + 1e-6f; }
    for (int ep = 0; ep < epochs; ep++) {
      var idx = Enumerable.Range(0, data.Count).OrderBy(_ => rnd.Next()).ToArray();
      for (int st = 0; st + mb <= idx.Length; st += mb) {
        var grads = Enumerable.Range(0, T).Select(_ => net.Params().Select(p => new float[p.Length]).ToArray()).ToArray();
        var losses = new float[T];
        Parallel.For(0, T, th => {
          var h1 = new float[net.H]; var h2 = new float[net.H]; var o = new float[net.A + 1]; var go = new float[net.A + 1];
          for (int q = st + th; q < st + mb; q += T) {
            var s = data[idx[q]]; net.Forward(s.X, h1, h2, o);
            double mx = double.MinValue; for (int i = 0; i < net.A; i++) if (s.Mask[i]) mx = Math.Max(mx, o[i]);
            var p = new double[net.A]; double sum = 0; for (int i = 0; i < net.A; i++) if (s.Mask[i]) { p[i] = Math.Exp(o[i] - mx); sum += p[i]; }
            for (int i = 0; i < net.A; i++) p[i] /= sum;
            Array.Clear(go, 0, go.Length);
            double lpA = Math.Log(Math.Max(1e-12, p[s.Act]));
            float coef;
            if (mode == 0) coef = 1f;   // まね：お手本の行動の確率を上げる
            else {
              float adv = (s.Adv - meanAdv) / stdAdv; double ratio = Math.Exp(lpA - s.LogP);
              bool clipped = (adv > 0 && ratio > 1.2) || (adv < 0 && ratio < 0.8);
              coef = clipped ? 0f : (float)(adv * ratio);
            }
            // 方策の勾配（-coef * dlogp）＋ エントロピー
            double ent = 0; for (int i = 0; i < net.A; i++) if (s.Mask[i] && p[i] > 0) ent -= p[i] * Math.Log(p[i]);
            for (int i = 0; i < net.A; i++) if (s.Mask[i]) {
              double dlogp = (i == s.Act ? 1 : 0) - p[i];
              double dent = -p[i] * (Math.Log(Math.Max(1e-12, p[i])) + ent);
              go[i] = (float)(-coef * dlogp - 0.01 * dent);
            }
            float verr = o[net.A] - s.Ret; go[net.A] = 0.5f * verr;
            losses[th] += (float)(-lpA) + verr * verr;
            net.Backward(s.X, h1, h2, go, grads[th]);
          }
        });
        var gsum = grads[0]; for (int t2 = 1; t2 < T; t2++) for (int p = 0; p < gsum.Length; p++) for (int i = 0; i < gsum[p].Length; i++) gsum[p][i] += grads[t2][p][i];
        net.Adam(gsum, lr, 1f / mb);
        lossOut = losses.Sum() / mb;
      }
    }
  }

  public static string Eval(Net net, int n, int seed0, out double avg, out int clears) {
    var eps = Collect(net, n, seed0, true, false);
    avg = eps.Average(e => e.Phase); clears = eps.Count(e => e.Clear);
    return $"平均フェーズ {avg:F2}・81以上 {eps.Count(e => e.Phase >= 81) * 100.0 / n:F2}%・クリア {clears}/{n}";
  }

  public static void Main(string[] a) {
    Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
    Feat.Init();
    string mode = a[0]; var rnd = new Random(1);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    Action<string> say = s => { Console.WriteLine($"[{sw.Elapsed.TotalMinutes:F1}分] {s}"); Console.Out.Flush(); };
    if (mode == "bc") {   // まね学習で土台づくり
      var net = new Net(Feat.N, 128, Feat.A, 7);
      int eps = int.Parse(a[1]);
      var data = Collect(net, eps, 1000000, false, true).SelectMany(e => e.S).ToList();
      say($"お手本の判断 {data.Count} 件（{eps}ゲーム）");
      for (int ep = 0; ep < int.Parse(a[2]); ep++) { Train(net, data, 1, 256, 1e-3f, 0, rnd, out float l); say($"まね学習 {ep + 1}周目 loss {l:F3}"); }
      net.Save(a[3]);
      say("まね学習後：" + Eval(net, 3000, 9000000, out _, out _));
    }
    if (mode == "ppo") {   // 強化学習（PPO）
      var net = Net.Load(a[1]); int iters = int.Parse(a[2]); int eps = int.Parse(a[3]);
      double bestAvg = -1; int seed = 2000000;
      say("開始：" + Eval(net, 3000, 9000000, out bestAvg, out _));
      net.Save(a[4]);
      for (int it = 1; it <= iters; it++) {
        var col = Collect(net, eps, seed, false, false); seed += eps;
        var data = col.SelectMany(e => e.S).ToList();
        Train(net, data, 3, 512, 3e-4f, 1, rnd, out float l);
        string m = $"第{it}回：学習データ {data.Count}件・その回の平均 {col.Average(e => e.Phase):F2}・クリア {col.Count(e => e.Clear)}";
        if (it % 4 == 0) {
          m += "｜確認：" + Eval(net, 3000, 9000000, out double avg, out _);
          if (avg > bestAvg) { bestAvg = avg; net.Save(a[4]); m += "（最高を更新・保存）"; }
        }
        say(m);
      }
    }
    if (mode == "eval") { var net = Net.Load(a[1]); say(Eval(net, int.Parse(a[2]), int.Parse(a[3]), out _, out _)); }
  }
}
