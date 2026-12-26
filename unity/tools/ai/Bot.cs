// ゾンビサバイバル100 を遊ぶAI
//  Bot     ：数値で調整できる「考え方」（すばやく判断する）
//  Planner ：迷う場面だけ、ゲームの状態をコピーして各選択肢の先を何回も試し、一番生き残る方を選ぶ
// 照準ミニゲームの腕前は人間並みに固定（頭40%・ど真ん中15%・体35%・外す10%）。AIが強くなるのは判断だけ
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using ZombieSurvival.Core;

public class Bot {
  public double[] P;   // 調整する数値
  public static readonly string[] Names = {
    "hpBandage", "hpMedkit", "infAnti", "infAntiHospital", "spreaderFleeInf", "ammoReserve",
    "foodTarget", "fleeNoAmmoMutant", "keepRocketForBig", "boxGasMask", "rocketOnBrute", "minHpFight",
    "doorMinHp", "helpMinAmmo", "investigateMaxInf", "useStethoscope", "checkMinHp" };
  public static double[] Default => new double[] { 60.7, 43.8, 31.0, 31.8, 0, 4, 2, 1, 0, 1, 1, 0, 63.7, 1, 101, 0, 40.3 };
  public Bot(double[] p = null) { P = p ?? Default; }

  static readonly string[] Food = { "canned_food", "cooked_meat", "dog_food", "raw_meat" };
  // 持っておく価値（カバンがいっぱいの時に何を捨てるか・何を買うか）
  public static readonly Dictionary<string, double> Value = new Dictionary<string, double> {
    {"rocket_launcher",16},{"shotgun",14},{"handgun",11},{"ammo",8},{"gas_mask",9},{"canned_food",9},{"medkit",9},{"antibiotics",9},
    {"raw_meat",6},{"dog_food",6},{"bandage",7},{"extinguisher",8},{"flare",7},{"running_shoes",6},{"flashlight",6},{"guard_key",15},
    {"bear_trap",4},{"crowbar",4},{"camera",3},{"stethoscope",2},{"car_battery",1},
    {"molotov",10},{"stun_gun",10},{"armor",11},{"cooked_meat",9},{"bottle",3},{"lighter",3},{"scrap",3},{"cloth",3} };
  public static double V(string id) => Value.TryGetValue(id, out var v) ? v : 3;
  // その時の状況での価値：食料は残りが少ないほど大事、銃がなければ弾は要らない、など
  public virtual double Val(GameEngine g, string id) {
    var S = g.S;
    if (Food.Contains(id)) {
      int food = S.Bag.Count(i => Food.Contains(i.Id));
      double b = id == "canned_food" ? 1 : id == "raw_meat" ? 0.5 : 0;
      return (food <= P[6] ? 14 : 8) + b;
    }
    if (id == "ammo") return S.Has("handgun") || S.Has("shotgun") ? (S.AmmoCount < 10 ? 12 : 7) : 2;
    if (id == "gas_mask") return S.StageIndex <= 4 ? 13 : 4;
    if (id == "handgun") return S.Has("shotgun") ? 3 : 13;
    if (id == "antibiotics") return S.StageIndex <= 4 ? 11 : 9;
    return V(id);
  }

  public static AimZone Aim(Random r) { double x = r.NextDouble(); return x < 0.15 ? AimZone.Crit : x < 0.55 ? AimZone.Head : x < 0.9 ? AimZone.Body : AimZone.Miss; }

  // 回復・解毒などを使う（どの場面でも、行動の前に）
  public virtual void UseItems(GameEngine g) {
    var S = g.S;
    bool hospital = S.StageIndex == 4;
    foreach (var it in S.Bag.ToList()) {
      if (!S.Bag.Contains(it) || !g.CanUse(it)) continue;
      if (it.Id == "bandage" && S.Hp <= P[0]) g.UseItem(it);
      else if (it.Id == "medkit" && S.Hp <= P[1]) g.UseItem(it);
      else if (it.Id == "antibiotics" && S.Infection >= (hospital && !S.Has("gas_mask") ? P[3] : P[2])) g.UseItem(it);
      else if (it.Id == "guard_key" && g.IsLockedDown) g.UseItem(it);
      else if (it.Id == "bear_trap" && S.Status == Status.Explore) g.UseItem(it);
    }
    // HPがかなり減っていて包帯がないなら救急箱でも
    if (S.Hp <= 30) { var m = S.Bag.FirstOrDefault(i => i.Id == "medkit" || i.Id == "bandage"); if (m != null && g.CanUse(m)) g.UseItem(m); }
  }

  // ===== 選べる行動の一覧（先読みで比べる） =====
  public List<Action<GameEngine, Random>> Options(GameEngine g) {
    var S = g.S; var list = new List<Action<GameEngine, Random>>();
    switch (S.Status) {
      case Status.Encounter:
        foreach (var w in new[] { "rocket_launcher", "shotgun", "handgun", "crowbar", "fist" })
          if (g.CanUseWeapon(w)) { var ww = w; list.Add((e, r) => e.Fight(ww, e.NeedsAim(ww) ? Aim(r) : AimZone.Body)); }
        if (S.Has("flare")) list.Add((e, r) => e.UseFlare());
        if (S.Has("extinguisher")) list.Add((e, r) => e.UseExtinguisher());
        list.Add((e, r) => e.Flee());
        break;
      case Status.Choice:
        for (int i = 0; i < S.Choice.Count; i++) if (!S.Choice[i].Disabled) { int ii = i; list.Add((e, r) => e.ChooseOption(ii)); }
        break;
      case Status.ItemFound:
        list.Add((e, r) => TakeOrMakeRoom(e, true));
        list.Add((e, r) => e.DiscardFoundItem());
        break;
      case Status.Boss:
        foreach (var w in new[] { "rocket_launcher", "shotgun", "handgun", "crowbar" })
          if (g.CanBossWeapon(w)) { var ww = w; list.Add((e, r) => e.BossAttack(ww, e.NeedsAim(ww) ? Aim(r) : AimZone.Body)); }
        if (S.Has("flare")) list.Add((e, r) => e.BossEvade("flare"));
        if (S.Has("extinguisher")) list.Add((e, r) => e.BossEvade("extinguisher"));
        if (list.Count == 0) list.Add((e, r) => e.BossAttack("fist", Aim(r)));
        break;
      case Status.Shelter:
        foreach (var plan in ShopPlans(g)) { var pl = plan; list.Add((e, r) => { Shop(e, pl); e.LeaveShelter(); }); }
        break;
    }
    return list;
  }

  // ===== すばやい判断（先読みの中でも使う） =====
  public void Step(GameEngine g, Random r) {
    var S = g.S;
    UseItems(g);
    if (S.Status == Status.GameOver || S.Status == Status.Clear) return;
    switch (S.Status) {
      case Status.Explore: g.NextPhase(); break;
      case Status.Encounter: Encounter(g, r); break;
      case Status.ItemFound: TakeOrMakeRoom(g, false); break;
      case Status.Choice: g.ChooseOption(PickChoice(g, r)); break;
      case Status.Shelter: Shop(g, 0); g.LeaveShelter(); break;
      case Status.Boss: Boss(g, r); break;
    }
  }

  // ハプニングの選択肢：文言で判断（数値は調整できる）
  public virtual int PickChoice(GameEngine g, Random r) {
    var S = g.S;
    var ok = Enumerable.Range(0, S.Choice.Count).Where(i => !S.Choice[i].Disabled).ToList();
    Func<string, int> find = key => { foreach (var i in ok) if (S.Choice[i].Label.Contains(key)) return i; return -1; };
    int pry = find("バール"); if (pry >= 0) return pry;
    int steth = find("聴診器"); if (steth >= 0 && P[15] > 0.5) return steth;
    int open = find("開ける"), pass = find("素通り");
    if (open >= 0 && pass >= 0) return S.Hp >= P[12] ? open : pass;
    int gunHelp = find("銃で助ける"), noHelp = find("助けない");
    if (gunHelp >= 0 && noHelp >= 0) return S.AmmoCount >= P[13] ? gunHelp : noHelp;
    int check = find("確認する"), noCheck = find("確認しない");
    if (check >= 0 && noCheck >= 0) return S.Hp >= P[16] ? check : noCheck;
    int inv = find("🔍");
    if (inv >= 0 && S.Infection <= P[14]) return inv;
    int leave = find("🚶");
    if (leave >= 0) return leave;
    return ok[r.Next(ok.Count)];
  }

  protected virtual void Encounter(GameEngine g, Random r) {
    var S = g.S; var e = S.CurrentEnemy; string t = e.Type;
    bool big = t == "horde" || t == "titan";
    bool hasR = g.CanUseWeapon("rocket_launcher"), hasS = g.CanUseWeapon("shotgun"), hasH = g.CanUseWeapon("handgun");
    // 汚染をまく敵：倒すと汚染+40（ガスマスクなし）。汚染が高い時は逃げる
    if (t == "spreader" && !S.Has("gas_mask") && S.Infection >= P[4]) { Escape(g); return; }
    if (big) { if (hasR) g.Fight("rocket_launcher"); else Escape(g, true); return; }
    if (t == "mutant" || t == "brute" || t == "riot") {
      if (hasS) { g.Fight("shotgun", Aim(r)); return; }
      if (hasR && (t == "mutant" || P[10] > 0.5) && !(P[8] > 0.5 && t == "brute")) { g.Fight("rocket_launcher"); return; }
      if (t == "mutant" && P[7] > 0.5) { Escape(g, true); return; }
      if (hasH) { g.Fight("handgun", Aim(r)); return; }
      Escape(g, t == "mutant"); return;
    }
    if (hasS) g.Fight("shotgun", Aim(r));
    else if (hasH) g.Fight("handgun", Aim(r));
    else if (hasR && P[8] < 0.5) g.Fight("rocket_launcher");
    else Escape(g);
  }
  protected void Escape(GameEngine g, bool dangerous = false) {
    var S = g.S;
    if (dangerous && S.Has("flare")) g.UseFlare();
    else if (dangerous && S.Has("extinguisher")) g.UseExtinguisher();
    else if (S.Hp <= 25 && S.Has("flare")) g.UseFlare();
    else if (S.Hp <= 25 && S.Has("extinguisher")) g.UseExtinguisher();
    else g.Flee();
  }

  // 拾う。入らなければ、価値の低い物を捨てて入れる（makeRoom=false の時は価値で判断）
  public void TakeOrMakeRoom(GameEngine g, bool force) {
    var S = g.S;
    if (S.FoundItems.Count == 0) return;
    string id = S.FoundItems[0].Id;
    if (id == "car_battery" && !force) { g.DiscardFoundItem(); return; }   // 重くて逃げにくくなるだけ
    if (g.TakeFoundItem()) return;
    double v = Val(g, id);
    foreach (var junk in S.Bag.OrderBy(i => Val(g, i.Id)).ToList()) {
      if (Val(g, junk.Id) >= v || junk.Id == id) break;
      g.DiscardItem(junk);
      if (g.TakeFoundItem()) return;
    }
    if (S.Status == Status.ItemFound && S.FoundItems.Count > 0 && S.FoundItems[0].Id == id) g.DiscardFoundItem();
  }

  // ===== 買い物 =====
  // plan 0：ふだんの買い方 / 1：武器・弾優先 / 2：回復・解毒優先 / 3：何も買わない（お金をためる）
  public List<int> ShopPlans(GameEngine g) => new List<int> { 0, 1, 2, 3 };
  public virtual void Shop(GameEngine g, int plan) {
    var S = g.S;
    foreach (var junk in S.Bag.Where(i => i.Id == "car_battery" || i.Id == "stethoscope" || i.Id == "camera" || i.Id == "crowbar").ToList()) g.Sell(junk);
    if (plan == 3) return;
    int food = S.Bag.Where(i => Food.Contains(i.Id)).Count();
    bool hospitalNext = S.StageIndex == 4;   // フェーズ41に着いた時＝これから病院
    var want = new List<string>();
    if (!S.Has("handgun") && !S.Has("shotgun")) { want.Add("shotgun"); want.Add("handgun"); }
    if (hospitalNext && !S.Has("gas_mask") && P[9] > 0.5) want.Add("gas_mask");
    if (plan == 1) { want.Add("shotgun"); want.Add("rocket_launcher"); }
    if (food < P[6]) { want.Add("canned_food"); want.Add("raw_meat"); want.Add("dog_food"); }
    if (plan == 2 || hospitalNext) want.Add("antibiotics");
    want.Add("medkit"); want.Add("bandage");
    if (plan != 2) { want.Add("shotgun"); want.Add("rocket_launcher"); }
    want.Add("antibiotics"); want.Add("gas_mask"); want.Add("running_shoes"); want.Add("flashlight"); want.Add("flare");
    foreach (var id in want.Distinct()) {
      if (!g.ShopStock.Contains(id)) continue;
      if (id == "shotgun" && S.Has("shotgun")) continue;
      if (id == "handgun" && (S.Has("handgun") || S.Has("shotgun"))) continue;
      if (!g.Buy(id)) {
        // 入らなければ価値の低い物を売って場所を作る
        var junk = S.Bag.Where(i => Val(g, i.Id) < Val(g, id) - 2).OrderBy(i => Val(g, i.Id)).FirstOrDefault();
        if (junk != null && g.Sell(junk)) g.Buy(id);
      }
    }
    if (S.Has("handgun") || S.Has("shotgun")) while (S.AmmoCount < P[5] * 5 + 5 && g.BuyAmmo()) { }
    g.BuyBackpack();
    if (plan == 1) while (g.BuyAmmo()) { }
  }

  protected virtual void Boss(GameEngine g, Random r) {
    var S = g.S; var a = S.Boss.NextAttack;
    bool deadly = (a.Id == "rush" && S.Hp <= 30) || (a.Id == "explode" && S.Infection >= 70) || (a.Id == "scream" && S.Hunger <= 30 && !Food.Any(S.Has));
    if (deadly && S.Has("flare")) { g.BossEvade("flare"); return; }
    if (deadly && S.Has("extinguisher")) { g.BossEvade("extinguisher"); return; }
    var w = new[] { "rocket_launcher", "shotgun", "handgun" }.FirstOrDefault(g.CanBossWeapon);
    g.BossAttack(w ?? "fist", Aim(r));
  }
}

// 先読み：状態をコピーし、選択肢ごとに K 回ずつ「その後」を試す（本当の未来はのぞかない：コピーの乱数は新しく振り直す）
public class Planner {
  public Bot B; public int K; public int Horizon;
  static readonly FieldInfo RngField = typeof(GameEngine).GetField("rng", BindingFlags.Instance | BindingFlags.NonPublic);
  static readonly List<LogEntry> Empty = new List<LogEntry>();
  public Planner(Bot b, int k, int horizon) { B = b; K = k; Horizon = horizon; }

  public bool PlanItems = false;   // 試したが短い先読みだと逆効果だった
  public void Step(GameEngine g, Random r) {
    var S = g.S;
    // 探索中：回復・解毒を「今使う／まだ使わない」も先読みで決める（減っている時だけ）
    if (PlanItems && S.Status == Status.Explore && (S.Hp < 85 || S.Infection > 15)) {
      var heal = new List<Action<GameEngine, Random>> { (e, rr) => { B.UseItems(e); e.NextPhase(); } };
      foreach (var id in new[] { "bandage", "medkit", "antibiotics" })
        if (S.Has(id)) { var ii = id; heal.Add((e, rr) => { var it = e.S.Bag.FirstOrDefault(x => x.Id == ii); if (it != null) e.UseItem(it); e.NextPhase(); }); }
      heal.Add((e, rr) => e.NextPhase());   // 何も使わずに進む
      if (heal.Count > 2) { Choose(g, r, heal); return; }
    }
    B.UseItems(g);
    if (S.Status == Status.GameOver || S.Status == Status.Clear) return;
    if (S.Status == Status.Explore) { g.NextPhase(); return; }
    var opts = B.Options(g);
    if (opts.Count <= 1) { if (opts.Count == 1) opts[0](g, r); else B.Step(g, r); return; }
    // ItemFound はカバンに空きがある時は迷わず拾う
    if (S.Status == Status.ItemFound && g.TakeFoundItem()) return;
    Choose(g, r, opts);
  }

  void Choose(GameEngine g, Random r, List<Action<GameEngine, Random>> opts) {
    var S = g.S;
    int best = 0; double bestV = double.MinValue;
    int baseSeed = r.Next();
    for (int o = 0; o < opts.Count; o++) {
      double sum = 0;
      for (int k = 0; k < K; k++) {
        var log = g.S.Log; g.S.Log = Empty;           // ログはコピーしない（重いので）
        var c = DeepClone.Copy(g);
        g.S.Log = log; c.S.Log = new List<LogEntry>();
        RngField.SetValue(c, new Random(baseSeed + k * 7919));   // 同じ k は同じ乱数（比べやすい）
        var rr = new Random(baseSeed + k * 104729);
        opts[o](c, rr);
        sum += Rollout(c, rr, S.Phase + Horizon);
      }
      double v = sum / K;
      if (v > bestV) { bestV = v; best = o; }
    }
    if (S.Status == Status.Choice && Record != null) {
      var labels = S.Choice.Where(c => !c.Disabled).Select(c => c.Label).ToList();
      lock (Record) Record.Add(new ChoiceRec { Labels = labels, Pick = best });
    }
    opts[best](g, r);
  }
  public static List<ChoiceRec> Record;

  // 先まで遊んでみて点数をつける：生き残ったフェーズ＋クリア＋余力
  double Rollout(GameEngine c, Random r, int until) {
    int steps = 0;
    while (c.S.Status != Status.GameOver && c.S.Status != Status.Clear && c.S.Phase < until && steps++ < 600) B.Step(c, r);
    var S = c.S;
    if (S.Status == Status.Clear) return 200;
    if (S.Status == Status.GameOver) return S.Phase;
    // 生きて先に着いた：体力・汚染・空腹・弾の余力も少し評価する
    return S.Phase + 6 + S.Hp * 0.06 + (100 - S.Infection) * 0.05 + Math.Min(S.Hunger, 100) * 0.03 + Math.Min(S.AmmoCount, 15) * 0.15;
  }
}

public class ChoiceRec { public List<string> Labels; public int Pick; }
