// 攻略の知識を持ったAI：先のステージで必要な物を前もって集め、ボス・病院・刑務所で正しく使う
//  ・病院（41〜50）：毎フェーズ汚染+15 → ガスマスク（無ければ抗生剤4つ）を41までに
//  ・刑務所（81〜90）：入ると必ずロックダウン。看守の死体を「調べる」と鍵 → 鍵が出るまで空腹が減り続けるので食料を多めに
//  ・ボス（100）：HP50。ロケラン25・ショットガン約12・ハンドガン約6。アイテムは手番を使わない
//    → 予告された攻撃をアイテムで先に打ち消してから撃つ。ロケランはストレージに預けておき、最後のセーフルーム（91）で取り出す
//  ・大群・タイタンはロケラン（無ければ発煙筒・消火器）。ロケランは雑魚に使わない
using System; using System.Collections.Generic; using System.Linq; using ZombieSurvival.Core;

public class SmartBot : Bot {
  public SmartBot(double[] p = null) : base(p) { }
  static readonly string[] Food = { "canned_food", "cooked_meat", "dog_food", "raw_meat" };
  int Count(GameEngine g, string id) => g.S.Bag.Concat(g.S.Storage).Where(i => i.Id == id).Sum(i => id == "ammo" ? i.Count : 1);
  int FoodCount(GameEngine g) => g.S.Bag.Count(i => Food.Contains(i.Id));
  int Stage(GameEngine g) => g.S.StageIndex;

  // 今の段階で、何をいくつ持っていたいか
  public virtual Dictionary<string, int> Needs(GameEngine g) {
    var S = g.S; int st = Stage(g); var n = new Dictionary<string, int>();
    bool gun = S.Has("handgun") || S.Has("shotgun");
    // 刑務所のロックダウンは平均16ターン（空腹-80）、ボスの叫びは空腹-30 → 後半ほど食料を多めに
    n["food"] = st >= 8 ? 6 : st >= 7 ? 6 : st >= 4 ? 3 : 2;
    if (!S.Has("gas_mask")) n["gas_mask"] = st <= 8 ? 1 : 0;     // 病院・刑務所
    n["antibiotics"] = S.Has("gas_mask") ? (st >= 8 ? 2 : 1) : (st <= 4 ? 4 : 2);
    n["medkit"] = st >= 6 ? 2 : 1;
    n["bandage"] = 1;
    // ボスはHP50：ハンドガンなら約8発、ショットガンなら約4発。外れも見込んで多めに
    n["ammo"] = gun ? (st >= 8 ? (S.Has("shotgun") ? 10 : 18) : st >= 6 ? 15 : 10) : 0;
    if (st >= 8) { n["medkit"] = 2; n["antibiotics"] = Math.Max(n["antibiotics"], 3); }
    n["rocket_launcher"] = st >= 5 ? 2 : 1;                      // ボス用に2本（ストレージ込み）
    n["flare"] = st >= 6 ? 2 : 1;
    n["shotgun"] = 1;
    if (!S.Has("shotgun")) n["handgun"] = 1;
    n["flashlight"] = 1; n["running_shoes"] = 1;
    return n;
  }
  int Have(GameEngine g, string key) => key == "food" ? FoodCount(g) : Count(g, key);
  int Deficit(GameEngine g, string id) {
    var n = Needs(g); string key = Food.Contains(id) ? "food" : id;
    return n.TryGetValue(key, out var want) ? Math.Max(0, want - Have(g, key)) : 0;
  }

  public override double Val(GameEngine g, string id) {
    double baseV = base.Val(g, id);
    int d = Deficit(g, id);
    if (id == "guard_key") return 30;
    if (id == "rocket_launcher") return d > 0 ? 15 : 6;
    bool consumable = Food.Contains(id) || id == "ammo" || id == "medkit" || id == "bandage" || id == "antibiotics" || id == "flare" || id == "extinguisher";
    if (d > 0) return Math.Max(baseV, 12 + d);
    return consumable ? Math.Max(baseV, Food.Contains(id) ? 9 : 7) : Math.Min(baseV, 6);   // 食料・回復・弾は余っていても捨てない
  }

  // ボス戦の前後でもアイテムを賢く使う
  public override void UseItems(GameEngine g) {
    var S = g.S;
    if (S.Status == Status.Boss) {
      var a = S.Boss.NextAttack;
      // 予告された攻撃で死なないよう、先に打ち消す（手番は使わない）
      if (a.Id == "rush") while (S.Hp <= 30 && Heal(g, 100 - S.Hp)) { }
      if (a.Id == "explode") while (S.Infection >= 70 && UseOne(g, "antibiotics")) { }
      if (a.Id == "scream") while (S.Hunger <= 30 && Eat(g)) { }
      return;
    }
    // 病院でガスマスクが無い：汚染が溜まる前にこまめに抗生剤
    if (Stage(g) == 4 && !S.Has("gas_mask") && S.Infection >= 60) UseOne(g, "antibiotics");
    // ボス直前（フェーズ100に入る前）は万全に
    if (S.Phase >= 99 && S.Status == Status.Explore) { while (S.Hp <= 70 && Heal(g, 100 - S.Hp)) { } while (S.Infection >= 40 && UseOne(g, "antibiotics")) { } }
    base.UseItems(g);
  }
  bool UseOne(GameEngine g, string id) { var it = g.S.Bag.FirstOrDefault(i => i.Id == id); if (it == null || !g.CanUse(it)) return false; g.UseItem(it); return true; }
  bool Heal(GameEngine g, int need) => need >= 60 ? (UseOne(g, "medkit") || UseOne(g, "bandage")) : (UseOne(g, "bandage") || UseOne(g, "medkit"));
  bool Eat(GameEngine g) => UseOne(g, "canned_food") || UseOne(g, "cooked_meat") || UseOne(g, "dog_food") || (g.S.Hp > 40 && UseOne(g, "raw_meat"));

  // 戦闘：ロケランは大群・タイタン・（ピンチの）ミュータント用に温存
  protected override void Encounter(GameEngine g, Random r) {
    var S = g.S; string t = S.CurrentEnemy.Type;
    bool hasR = g.CanUseWeapon("rocket_launcher"), hasS = g.CanUseWeapon("shotgun"), hasH = g.CanUseWeapon("handgun");
    if (t == "horde" || t == "titan") {
      if (S.Has("flare") && Count(g, "rocket_launcher") <= 1 && Stage(g) >= 5) { g.UseFlare(); return; }   // ボス用ロケランを守る
      if (hasR) { g.Fight("rocket_launcher"); return; }
      Escape(g, true); return;
    }
    if (t == "spreader" && S.Has("gas_mask")) { if (hasS) g.Fight("shotgun", Aim(r)); else if (hasH) g.Fight("handgun", Aim(r)); else Escape(g); return; }
    if (t == "mutant") {
      if (hasS) { g.Fight("shotgun", Aim(r)); return; }
      if (S.Hp <= 45 && hasR && Count(g, "rocket_launcher") >= 2) { g.Fight("rocket_launcher"); return; }
      if (S.Hp <= 45) { Escape(g, true); return; }
      if (hasH) { g.Fight("handgun", Aim(r)); return; }
      Escape(g, true); return;
    }
    base.Encounter(g, r);
  }

  // 買い物：足りない物を、大事な順・安い順に。ロケランなどボス用はストレージに預け、91で取り出す
  public override void Shop(GameEngine g, int plan) {
    var S = g.S; int st = Stage(g);
    // 最後のセーフルーム（91）：預けた物を全部取り出す（入らない物は価値の低い物と入れ替え）
    if (S.Phase >= 91) {
      foreach (var it in S.Storage.OrderByDescending(i => Val(g, i.Id)).ToList()) {
        if (g.TransferItem(it)) continue;
        var junk = S.Bag.Where(i => Val(g, i.Id) < Val(g, it.Id)).OrderBy(i => Val(g, i.Id)).FirstOrDefault();
        if (junk != null) { if (!g.Sell(junk)) g.DiscardItem(junk); g.TransferItem(it); }
      }
    }
    foreach (var junk in S.Bag.Where(i => IsJunk(g, i)).ToList()) g.Sell(junk);
    if (plan == 3) { Stash(g); return; }
    // 買う候補を「足りなさ×大事さ」で並べる
    var weight = new Dictionary<string, double> { {"gas_mask", st <= 4 || st == 7 ? 10 : 3}, {"canned_food", 7}, {"dog_food", 5}, {"raw_meat", 4},
      {"antibiotics", st == 4 ? 9 : 5}, {"medkit", 6}, {"bandage", 4}, {"shotgun", 8}, {"handgun", 7}, {"rocket_launcher", st >= 5 ? 9 : 4},
      {"flare", st >= 6 ? 6 : 3}, {"flashlight", 3}, {"running_shoes", 3} };
    AdjustWeights(g, weight);
    if (plan == 1) { weight["shotgun"] += 4; weight["rocket_launcher"] += 4; }
    if (plan == 2) { weight["medkit"] += 4; weight["antibiotics"] += 4; weight["gas_mask"] += 4; }
    var order = g.ShopStock.Where(id => weight.ContainsKey(id) && Deficit(g, id) > 0).OrderByDescending(id => weight[id] * Deficit(g, id) / Math.Sqrt(g.BuyPrice(id) + 1)).ToList();
    foreach (var id in order) {
      if (g.Buy(id)) continue;
      if (S.Gold < g.BuyPrice(id)) continue;
      var junk = S.Bag.Where(i => Val(g, i.Id) < Val(g, id) - 2).OrderBy(i => Val(g, i.Id)).FirstOrDefault();
      if (junk != null && g.Sell(junk)) g.Buy(id);
    }
    bool gun = S.Has("handgun") || S.Has("shotgun");
    if (gun) while (S.AmmoCount < Needs(g)["ammo"] && g.BuyAmmo()) { }
    g.BuyBackpack();
    if (plan == 1 && gun) while (g.BuyAmmo()) { }
    Stash(g);
  }
  protected virtual bool IsJunk(GameEngine g, InvItem i) => i.Id == "car_battery" || i.Id == "stethoscope" || i.Id == "camera" || i.Id == "crowbar" || i.Id == "bear_trap";
  protected virtual void AdjustWeights(GameEngine g, Dictionary<string, double> w) { }
  // ボス用の予備（2本目以降のロケラン、余った発煙筒）はストレージへ。91より前だけ
  void Stash(GameEngine g) {
    var S = g.S;
    if (S.Phase >= 91) return;
    var rockets = S.Bag.Where(i => i.Id == "rocket_launcher").ToList();
    // 大群・タイタン用に1本はカバンに残す（館=71〜80の前は2本目も預ける）
    foreach (var it in rockets.Skip(1)) g.TransferItem(it);
    var flares = S.Bag.Where(i => i.Id == "flare").ToList();
    foreach (var it in flares.Skip(2)) g.TransferItem(it);
  }

  protected override void Boss(GameEngine g, Random r) {
    var S = g.S; var a = S.Boss.NextAttack;
    UseItems(g);
    bool deadly = (a.Id == "rush" && S.Hp <= 30) || (a.Id == "explode" && S.Infection >= 70) || (a.Id == "scream" && S.Hunger <= 30);
    // とどめを刺せるなら回避より攻撃
    int finish = g.CanBossWeapon("rocket_launcher") ? 25 : g.CanBossWeapon("shotgun") ? 10 : g.CanBossWeapon("handgun") ? 5 : 0;
    if (deadly && finish < S.Boss.Hp) {
      if (S.Has("flare")) { g.BossEvade("flare"); return; }
      if (S.Has("extinguisher")) { g.BossEvade("extinguisher"); return; }
    }
    var w = new[] { "rocket_launcher", "shotgun", "handgun" }.FirstOrDefault(g.CanBossWeapon);
    g.BossAttack(w ?? "fist", w == "rocket_launcher" ? AimZone.Body : Aim(r));
  }

  // ハプニング：刑務所の看守の死体は必ず調べる（鍵）
  public override int PickChoice(GameEngine g, Random r) {
    var S = g.S;
    var ok = Enumerable.Range(0, S.Choice.Count).Where(i => !S.Choice[i].Disabled).ToList();
    if (Stage(g) == 8 && !S.Has("guard_key")) foreach (var i in ok) if (S.Choice[i].Label.Contains("調べる")) return i;
    return base.PickChoice(g, r);
  }
}
