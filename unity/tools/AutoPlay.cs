using System; using System.IO; using System.Linq; using ZombieSurvival.Core;
class AutoPlay {
  static int Main(string[] a) {
    var data = GameData.FromJson(File.ReadAllText(a[0]));
    var res = new System.Collections.Generic.Dictionary<string,int>(); int maxPhase=0;
    for (int seed=0; seed<300; seed++) {
      var g = new GameEngine(data, seed); var rng=new Random(seed);
      g.StartGame(data.Classes[seed%3].Id); int steps=0;
      while (g.S.Status!=Status.GameOver && g.S.Status!=Status.Clear && steps++<3000) {
        var S=g.S;
        foreach (var it in S.Bag.ToList()) if ((it.Id=="bandage"&&S.Hp<=60)||(it.Id=="medkit"&&S.Hp<=40)||(it.Id=="antibiotics"&&S.Infection>=60)||(it.Id=="guard_key"&&g.IsLockedDown)||(it.Id=="bear_trap"&&g.CanUse(it))) g.UseItem(it);
        Func<AimZone> Z=()=>{ double r=rng.NextDouble(); return r<0.15?AimZone.Crit:r<0.5?AimZone.Head:r<0.85?AimZone.Body:AimZone.Miss; };
        switch (S.Status) {
          case Status.Explore: g.NextPhase(); break;
          case Status.Encounter:
            var w=new[]{"rocket_launcher","shotgun","handgun"}.FirstOrDefault(g.CanUseWeapon);
            if (w!=null && (w!="rocket_launcher"||S.CurrentEnemy.Def.ImmuneTo.Count>0)) g.Fight(w,Z());
            else if (S.Has("flare")) g.UseFlare(); else if (S.Has("extinguisher")) g.UseExtinguisher(); else g.Flee(); break;
          case Status.ItemFound: if(!g.TakeFoundItem()) g.SkipFoundItems(); break;
          case Status.Choice: { var ok=Enumerable.Range(0,S.Choice.Count).Where(i=>!S.Choice[i].Disabled).ToList(); g.ChooseOption(ok[rng.Next(ok.Count)]); break; }
          case Status.Shelter: g.BuyAmmo(); g.BuyBackpack(); foreach(var id in g.ShopStock.ToList()) g.Buy(id); g.LeaveShelter(); break;
          case Status.Boss: var bw=new[]{"rocket_launcher","shotgun","handgun"}.FirstOrDefault(g.CanBossWeapon); g.BossAttack(bw??"fist",Z()); break;
        }
        // 整合性チェック
        foreach (var x in S.Bag) if(!g.CanPlace(x.W,x.H,x.X,x.Y,x)) throw new Exception("overlap seed "+seed);
        if (S.Bag.Any(x=>x.Id=="ammo"&&(x.Count<=0||x.Count>12))) throw new Exception("ammo stack seed "+seed);
      }
      string k = g.S.Status==Status.Clear?"CLEAR":g.S.Status==Status.GameOver?"OVER-"+g.S.Death:"STUCK";
      res[k]=res.TryGetValue(k,out var c)?c+1:1; maxPhase=Math.Max(maxPhase,g.S.Phase);
      if (seed==1) foreach(var l in g.S.Log.Take(12)) Console.WriteLine(l.Text);
    }
    foreach(var kv in res) Console.WriteLine(kv.Key+": "+kv.Value);
    Console.WriteLine("max phase "+maxPhase); return 0;
  }
}
