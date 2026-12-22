using System; using System.Linq; using ZombieSurvival.Core;
// 前回（餓死の計算）で使った自動プレイヤー
public static class Baseline {
  static string[] food={"canned_food","dog_food","raw_meat"};
  static string[] keep={"handgun","shotgun","rocket_launcher","ammo","canned_food","dog_food","raw_meat","bandage","medkit","antibiotics","gas_mask","flare","guard_key","extinguisher"};
  public static void Step(GameEngine g, Random rng) {
    var S=g.S;
    foreach (var it in S.Bag.ToList()) if ((it.Id=="bandage"&&S.Hp<=60)||(it.Id=="medkit"&&S.Hp<=40)||(it.Id=="antibiotics"&&S.Infection>=60)||(it.Id=="guard_key"&&g.IsLockedDown)||(it.Id=="bear_trap"&&g.CanUse(it))) g.UseItem(it);
    switch (S.Status) {
      case Status.Explore: g.NextPhase(); break;
      case Status.Encounter:
        var w=new[]{"shotgun","handgun","rocket_launcher"}.FirstOrDefault(g.CanUseWeapon);
        if (w=="rocket_launcher" && S.CurrentEnemy.Def.ImmuneTo.Count==0 && S.CurrentEnemy.Def.Hp<=1) w=null;
        if (w!=null) g.Fight(w,Bot.Aim(rng)); else if (S.Has("flare")) g.UseFlare(); else if (S.Has("extinguisher")) g.UseExtinguisher(); else g.Flee(); break;
      case Status.ItemFound: { string id=S.FoundItems[0].Id;
        if (!g.TakeFoundItem()) { if (keep.Contains(id)) foreach (var junk in S.Bag.Where(x=>!keep.Contains(x.Id)).ToList()) { g.DiscardItem(junk); if (g.TakeFoundItem()) break; }
          if (S.Status==Status.ItemFound && S.FoundItems.Count>0 && S.FoundItems[0].Id==id) g.DiscardFoundItem(); } break; }
      case Status.Choice: { var ok=Enumerable.Range(0,S.Choice.Count).Where(i=>!S.Choice[i].Disabled).ToList(); g.ChooseOption(ok[rng.Next(ok.Count)]); break; }
      case Status.Shelter:
        foreach (var junk in S.Bag.Where(x=>!keep.Contains(x.Id)).ToList()) g.Sell(junk);
        foreach(var id in g.ShopStock.Where(food.Contains).ToList()) g.Buy(id);
        if (!S.Has("handgun") && !S.Has("shotgun") && g.ShopStock.Contains("handgun")) g.Buy("handgun");
        g.BuyAmmo(); g.BuyBackpack(); foreach(var id in g.ShopStock.ToList()) g.Buy(id); g.LeaveShelter(); break;
      case Status.Boss: var bw=new[]{"rocket_launcher","shotgun","handgun"}.FirstOrDefault(g.CanBossWeapon); g.BossAttack(bw??"fist",Bot.Aim(rng)); break;
    }
  }
}
