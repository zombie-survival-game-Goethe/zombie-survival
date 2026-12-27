// クリアを目指すAI（新ルール版：敵ごとの必要発数・バール・素手）
//  ・戦闘：選べる行動（各武器・バール・素手・逃げる・発煙筒・消火器）ごとに
//          「何ターンかかるか → 何回反撃されるか → 体力・汚染・弾・空腹をどれだけ失うか・死ぬ確率」を計算し、一番損が少ない行動を選ぶ
//  ・知識：ステージごとに必要な物（SmartBot）＋ バールは近接武器として持ち歩く
//  ・学習：K（Learner）が失敗の原因を集計し、その原因に効く数値だけを動かして、良くなった時だけ採用する
using System; using System.Collections.Generic; using System.Linq; using ZombieSurvival.Core;

public class ClearBot : SmartBot {
  // 学習で動かす数値（名前つき）
  public Dictionary<string, double> K = new Dictionary<string, double>(Defaults);
  public static readonly Dictionary<string, double> Defaults = new Dictionary<string, double> {
    {"costHp", 1.0}, {"lowHpFear", 40}, {"costAmmo", 3.0}, {"costRocket", 45}, {"costInf", 0.9}, {"costHunger", 0.35}, {"costFlare", 25},
    {"deathPenalty", 400}, {"gold", 1.0}, {"meleeBias", -6},
    {"food0", 2}, {"food4", 5}, {"food7", 6}, {"food8", 7},
    {"ammo4", 10}, {"ammo6", 15}, {"ammo8", 18},
    {"anti_mask", 1}, {"anti_nomask", 4}, {"medkit6", 2}, {"flare6", 2},
    {"healBandage", 75}, {"healMedkit", 44}, {"antiAt", 31},
    {"bossHeal", 30}, {"preBossHp", 70}, {"wGun", 1.0}, {"wHeal", 1.0}, {"wFood", 1.0}, {"wCrowbar", 6}, {"meatKeep", 2}, {"costMolotov", 18}, {"costStun", 14}, {"wNew", 6}, {"scrapVal", 5}, {"fleeBias", 8}, {"maskAfter", 1}, {"crowVal", 0}, {"healKeep", 0}, {"armorBuy", 3}, {"breakForScrap", 1}, {"scrapBuy", 0},
  };
  public ClearBot(Dictionary<string, double> k = null) : base() { if (k != null) K = new Dictionary<string, double>(k); SyncP(); }
  void SyncP() { P = (double[])P.Clone(); P[0] = K["healBandage"]; P[1] = K["healMedkit"]; P[2] = K["antiAt"]; }

  static readonly AimZone[] Zones = { AimZone.Crit, AimZone.Head, AimZone.Body, AimZone.Miss };
  static readonly double[] ZoneP = { 0.15, 0.40, 0.35, 0.10 };

  // ===== 必要な物（学習した数値を使う） =====
  public override Dictionary<string, int> Needs(GameEngine g) {
    var n = base.Needs(g); var S = g.S; int st = S.StageIndex;
    n["food"] = (int)Math.Round(st >= 8 ? K["food8"] : st >= 7 ? K["food7"] : st >= 4 ? K["food4"] : K["food0"]);
    bool gun = S.Has("handgun") || S.Has("shotgun");
    n["ammo"] = gun ? (int)Math.Round(st >= 8 ? K["ammo8"] : st >= 6 ? K["ammo6"] : K["ammo4"]) : 0;
    n["antibiotics"] = (int)Math.Round(S.Has("gas_mask") ? K["anti_mask"] + (st >= 8 ? 1 : 0) : (st <= 4 ? K["anti_nomask"] : 2));
    if (st >= 6) { n["medkit"] = (int)Math.Round(K["medkit6"]); n["flare"] = (int)Math.Round(K["flare6"]); }
    n["crowbar"] = 1;   // 弾がいらない近接武器
    // 新しいアイテム
    n["armor"] = 1;
    n["molotov"] = st >= 7 ? 2 : st >= 3 ? 1 : 0;
    n["stun_gun"] = st >= 2 ? 1 : 0;
    n["bottle"] = 1;
    n["lighter"] = st >= 1 && st <= 5 ? 1 : 0;
    int alv = S.Bag.Concat(S.Storage).Where(i => i.Id == "armor").Select(i => i.Level).DefaultIfEmpty(0).Max();
    n["scrap"] = alv == 0 ? 5 : alv == 1 ? 3 : alv == 2 ? 5 : 0;
    return n;
  }

  public override double Val(GameEngine g, string id) {
    var S = g.S; bool gun = S.Has("handgun") || S.Has("shotgun");
    if (id == "crowbar") return S.Bag.Count(i => i.Id == "crowbar") > 1 ? 1 : (gun ? 8 : 13) + K["crowVal"];
    if (id == "gas_mask" && K["maskAfter"] > 0 && S.StageIndex >= 5) return 2;   // 病院を過ぎたらガスマスクは手放す
    if ((id == "medkit" || id == "bandage") && K["healKeep"] > 0) return base.Val(g, id) + K["healKeep"];
    // 同じ銃を2つ持っても意味がない（売ってお金にする）
    if (id == "handgun" && (S.Has("shotgun") || S.Bag.Count(i => i.Id == "handgun") > 1)) return 1;
    if (id == "shotgun" && S.Bag.Count(i => i.Id == "shotgun") > 1) return 1;
    if (id == "ammo" && !gun) return 4;
    // 防弾装備を最優先：LV3まで鉄屑を集める
    int armorLv = S.Bag.Concat(S.Storage).Where(i => i.Id == "armor").Select(i => i.Level).DefaultIfEmpty(0).Max();
    if (id == "armor") return S.Bag.Count(i => i.Id == "armor") > 1 ? 2 : 22;
    if (id == "scrap") return armorLv >= 3 && (S.Bag.Concat(S.Storage).Where(i => i.Id == "handgun" || i.Id == "shotgun").All(i => i.Level >= 3)) ? 2 : K["scrapVal"];
    // 生肉は食べるとHP-30。ほかの食料がある時は価値を下げる（売る・捨てる候補）
    if (id == "raw_meat") { int other = S.Bag.Count(i => i.Id == "canned_food" || i.Id == "dog_food"); return other >= K["meatKeep"] ? 3 : base.Val(g, id) - 2; }
    return base.Val(g, id);
  }
  protected override bool IsJunk(GameEngine g, InvItem i) => base.IsJunk(g, i) && i.Id != "crowbar" && !(i.Id == "car_battery" && g.S.Bag.Concat(g.S.Storage).Any(x => x.Id == "stun_gun" || x.Id == "flashlight"));
  protected override void AdjustWeights(GameEngine g, Dictionary<string, double> w) {
    double nw = K["wNew"];
    w["armor"] = nw * 1.4 * K["armorBuy"]; w["scrap"] = nw * 0.8 * K["scrapBuy"]; w["molotov"] = nw * (g.S.StageIndex >= 4 ? 1.3 : 0.7); w["stun_gun"] = nw * 1.1; w["bottle"] = nw * 0.4; w["lighter"] = nw * 0.5;
    foreach (var id in new[] { "shotgun", "handgun" }) if (w.ContainsKey(id)) w[id] *= K["wGun"];
    foreach (var id in new[] { "medkit", "bandage", "antibiotics" }) if (w.ContainsKey(id)) w[id] *= K["wHeal"];
    foreach (var id in new[] { "canned_food", "dog_food", "raw_meat" }) if (w.ContainsKey(id)) w[id] *= K["wFood"];
    w["crowbar"] = K["wCrowbar"];
  }

  // ===== 戦闘：行動ごとの損を計算 =====
  double HpCost(GameEngine g) => K["costHp"] * (1 + K["lowHpFear"] / Math.Max(10, g.S.Hp));

  // 武器 w で戦った時：期待ターン数（DP）と、反撃で死ぬ確率（ざっくり：運が悪い時のターン数で判断）
  void FightStats(GameEngine g, string w, out double turns, out int worst) {
    var e = g.S.CurrentEnemy; int hp = e.Hp;
    var def = Run.Data.Weapons[w];
    if (w == "rocket_launcher") { turns = 1; worst = 1; return; }
    if (def.Melee) { int d = g.HitDamage(e.Def, w, AimZone.Body); turns = worst = (hp + d - 1) / d; return; }
    var dmg = Zones.Select(z => g.HitDamage(e.Def, w, z)).ToArray();
    var f = new double[hp + 1];
    for (int h = 1; h <= hp; h++) {
      double s = 1;
      for (int i = 0; i < 3; i++) s += ZoneP[i] * f[Math.Max(0, h - dmg[i])];
      f[h] = s / (1 - ZoneP[3]);
    }
    turns = f[hp];
    worst = (hp + dmg[2] - 1) / dmg[2] + 1;   // 体ばかり＋1回外す
  }

  double DeathProbFlee(GameEngine g) {
    var S = g.S; int dmg = S.CurrentEnemy.Def.Dmg; double p = g.FleeChance;
    int k = (S.Hp + dmg - 1) / dmg;   // k回失敗で死ぬ
    return Math.Pow(1 - p, k);
  }

  public double OptionCost(GameEngine g, string opt) {
    var S = g.S; var e = S.CurrentEnemy; var d = e.Def; double hpc = HpCost(g);
    double inf = d.InfPenalty, gas = (d.DeathGas > 0 && !S.Has("gas_mask")) ? d.DeathGas : 0;
    if (opt == "flare") return K["costFlare"];
    if (opt == "stun") return K["costStun"];
    if (opt == "molotov" && d.Id != "titan") return K["costMolotov"] + gas * K["costInf"] - d.Reward * K["gold"];
    if (opt == "extinguisher") return K["costFlare"] * 0.8;
    if (opt == "flee") {
      double p = Math.Max(0.01, Math.Min(1, g.FleeChance + (g.CanThrowBottle ? 0.2 : 0))); double fails = (1 - p) / p;
      return fails * (g.DamageTaken(d.Dmg) * hpc + inf * K["costInf"]) + (1 / p) * 5 * K["costHunger"] + DeathProbFlee(g) * K["deathPenalty"] + d.Reward * K["gold"] * 0.5 + K["fleeBias"];
    }
    FightStats(g, opt, out double turns, out int worst);
    double counters = turns - 1;
    double c = counters * (d.Dmg * hpc + inf * K["costInf"]) + gas * K["costInf"] - d.Reward * K["gold"];
    var wd = Run.Data.Weapons[opt];
    if (wd.UsesAmmo) { c += turns * K["costAmmo"]; if (S.AmmoCount < worst) c += (worst - S.AmmoCount) * 8; }
    if (opt == "rocket_launcher") c += K["costRocket"];
    if (opt == "molotov") c += K["costMolotov"];
    if (wd.Melee) c += K["meleeBias"];
    // 反撃で死ぬか
    if ((worst - 1) * g.DamageTaken(d.Dmg) >= S.Hp) c += K["deathPenalty"] * (wd.Melee ? 1 : 0.35);
    // 感染で死ぬか
    if (S.Infection + counters * inf + gas >= 100) c += K["deathPenalty"];
    return c;
  }

  public List<string> EncounterOpts(GameEngine g) {
    var S = g.S; var l = new List<string>();
    foreach (var w in new[] { "rocket_launcher", "shotgun", "handgun", "crowbar", "fist" }) if (g.CanUseWeapon(w)) l.Add(w);
    if (S.Has("flare")) l.Add("flare");
    if (S.Has("extinguisher")) l.Add("extinguisher");
    if (g.CanUseWeapon("molotov")) l.Add("molotov");
    if (g.HasStunCharge) l.Add("stun");
    l.Add("flee");
    return l;
  }
  public static void DoOpt(GameEngine g, string o, Random r) {
    if (o == "flee") { if (g.CanThrowBottle) g.ThrowBottle(); g.Flee(); } else if (o == "flare") g.UseFlare(); else if (o == "extinguisher") g.UseExtinguisher(); else if (o == "stun") g.UseStunGun();
    else g.Fight(o, g.NeedsAim(o) ? Aim(r) : AimZone.Body);
  }

  protected override void Encounter(GameEngine g, Random r) {
    var S = g.S; string t = S.CurrentEnemy.Type;
    // 懐中電灯は戦う時だけ点ける（バッテリーの節約）
    var fl = S.Bag.FirstOrDefault(i => i.Id == "flashlight" && i.Charge > 0);
    if (fl != null && !fl.Held) g.ToggleFlashlight(fl);
    // 大群・タイタン：ボス用のロケランは守る（知識）
    if ((t == "horde" || t == "titan") && S.Has("flare") && S.Bag.Concat(S.Storage).Count(i => i.Id == "rocket_launcher") <= 1 && S.StageIndex >= 5) { g.UseFlare(); return; }
    var best = EncounterOpts(g).OrderBy(o => OptionCost(g, o)).First();
    DoOpt(g, best, r);
  }

  // 買い物：バールは売らない、足りない物は学習した Needs で
  // 作業台と依頼（買い物の前に）
  void Workbench(GameEngine g) {
    var S = g.S;
    if (S.Quest != null && S.Quest.Done) g.ClaimQuest();
    if (g.CanDeliver) { g.Deliver(); g.ClaimQuest(); }
    if (S.Quest == null) { var q = S.QuestOffers.FirstOrDefault(o => o.Kind == "kill" && o.Target == null) ?? S.QuestOffers.FirstOrDefault(o => o.Kind == "hp") ?? S.QuestOffers.FirstOrDefault(o => o.Kind == "deliver" && g.Have(o.Target) >= o.Need); if (q != null) g.AcceptQuest(q); if (g.CanDeliver) { g.Deliver(); g.ClaimQuest(); } }
    var R = GameEngine.Recipes.ToDictionary(r => r.Id);
    bool hasArmor = S.Bag.Concat(S.Storage).Any(i => i.Id == "armor");
    // 鉄屑が足りない時は、いらない物を分解（トラバサミ・小型カメラ・電池切れの懐中電灯、銃が2つ以上ならハンドガンも）
    if (K["breakForScrap"] > 0)
      foreach (var it in S.Bag.Concat(S.Storage).Where(i => i.Id == "bear_trap" || i.Id == "camera" || (i.Id == "flashlight" && i.Charge <= 0 && g.CarBattery == null)).ToList())
        if (!hasArmor || g.Have("scrap") < 5) g.DismantleItem(it);
    if (!hasArmor && g.CanCraft(R["armor"])) g.Craft(R["armor"]);
    // 防弾装備はカバンに入れておく（ストレージにあったら出す）
    var stArmor = S.Storage.FirstOrDefault(i => i.Id == "armor");
    if (stArmor != null && !g.TransferItem(stArmor)) { var junk = S.Bag.Where(i => Val(g, i.Id) < 15).OrderBy(i => Val(g, i.Id)).FirstOrDefault(); if (junk != null && g.TransferItem(junk)) g.TransferItem(stArmor); }
    foreach (var it in S.Bag.Where(i => i.Id == "armor" || i.Id == "handgun" || i.Id == "shotgun").OrderBy(i => i.Id == "armor" ? 0 : 1).ToList()) while (g.CanUpgrade(it)) g.UpgradeItem(it);
    while (g.CanCraft(R["molotov"]) && S.StageIndex >= 3) g.Craft(R["molotov"]);
    while (g.CanCraft(R["cooked_meat"])) g.Craft(R["cooked_meat"]);
    while (g.CanCraft(R["bandage"])) g.Craft(R["bandage"]);
    foreach (var it in S.Bag.Where(i => i.Id == "stun_gun").ToList()) while (g.CanRepair(it)) g.Repair(it);
    // 2つ目以降の銃は分解して鉄屑に
    foreach (var it in S.Bag.Concat(S.Storage).Where(i => (i.Id == "handgun" && (S.Has("shotgun") || S.Bag.Count(x => x.Id == "handgun") > 1))).ToList()) if (S.Bag.Count(x => x.Id == "handgun") > 1 || S.Has("shotgun")) g.DismantleItem(it);
  }
  public override void Shop(GameEngine g, int plan) {
    var S = g.S;
    Workbench(g);
    // 親の Shop はバールを売るので、いったんストレージに避難させる
    var crow = S.Bag.FirstOrDefault(i => i.Id == "crowbar");
    bool moved = crow != null && g.TransferItem(crow);
    base.Shop(g, plan);
    if (moved) { var c = S.Storage.FirstOrDefault(i => i.Id == "crowbar"); if (c != null && !g.TransferItem(c)) { } }
    // 2つ目の銃・バールは売る
    foreach (var it in S.Bag.Where(i => (i.Id == "handgun" || i.Id == "shotgun" || i.Id == "crowbar") && Val(g, i.Id) <= 1).ToList()) { if (Val(g, it.Id) <= 1) g.Sell(it); }
  }
  int DeficitK(GameEngine g, string key) { var n = Needs(g); int have = key == "food" ? g.S.Bag.Count(i => new[] { "canned_food", "dog_food", "raw_meat" }.Contains(i.Id)) : g.S.Bag.Concat(g.S.Storage).Where(i => i.Id == key).Sum(i => key == "ammo" ? i.Count : 1); return n.TryGetValue(key, out var w) ? Math.Max(0, w - have) : 0; }

  public override void UseItems(GameEngine g) {
    var S = g.S;
    var lit = S.Bag.FirstOrDefault(i => i.Id == "flashlight" && i.Held);
    if (lit != null && S.Status != Status.Encounter) g.ToggleFlashlight(lit);
    if (S.Phase >= 99 && S.Status == Status.Explore) {
      while (S.Hp <= K["preBossHp"]) { var it = S.Bag.FirstOrDefault(i => (i.Id == "medkit" || i.Id == "bandage") && g.CanUse(i)); if (it == null) break; g.UseItem(it); }
    }
    base.UseItems(g);
  }

  protected override void Boss(GameEngine g, Random r) {
    var S = g.S; var a = S.Boss.NextAttack;
    UseItems(g);
    bool deadly = (a.Id == "rush" && S.Hp <= K["bossHeal"]) || (a.Id == "explode" && S.Infection >= 70) || (a.Id == "scream" && S.Hunger <= 30);
    var w = new[] { "rocket_launcher", "shotgun", "handgun", "crowbar", "fist" }.FirstOrDefault(g.CanBossWeapon);
    int finish = w == null ? 0 : Run.Data.Boss.WeaponDamage[w];
    if (deadly && finish < S.Boss.Hp) {
      if (S.Has("flare")) { g.BossEvade("flare"); return; }
      if (S.Has("extinguisher")) { g.BossEvade("extinguisher"); return; }
    }
    g.BossAttack(w ?? "fist", w != null && g.NeedsAim(w) ? Aim(r) : AimZone.Body);
  }
}
