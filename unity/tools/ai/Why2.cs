using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Why2 { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var cls = new[] { "police", "doctor", "civilian" }; var lines = new List<string>(); var hpAtStart=new List<int>(); var acts=new Dictionary<string,int>();
  for (int i = 0; i < 600; i++) {
    var g = new GameEngine(Run.Data, 3100000 + i/3); var r = new Random((3100000+i/3) ^ 0x5bd1e995); g.StartGame(cls[i%3]);
    var b = new ClearBot(); int n = 0; string enc = ""; var trail = new List<string>(); int startHp=0;
    while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && n++ < 6000) {
      var S = g.S;
      if (S.Status == Status.Encounter) {
        if (enc == "") { startHp = S.Hp; trail.Clear(); }
        enc = S.CurrentEnemy.Type;
        var opts = b.EncounterOpts(g).Select(o => $"{o}:{b.OptionCost(g,o):F0}");
        trail.Add($"hp{S.Hp} ehp{S.CurrentEnemy.Hp} ammo{S.AmmoCount} flee{g.FleeChance:F2} [{string.Join(" ",opts)}]");
      } else enc = "";
      b.Step(g, r);
    }
    if (g.S.Status == Status.GameOver && g.S.Death == DeathCause.Hp && enc == "normal") {
      hpAtStart.Add(startHp);
      if (lines.Count < 14) lines.Add($"[{cls[i%3]} p{g.S.Phase}] bag:{string.Join(",", g.S.Bag.Select(x=>x.Id))}\n   " + string.Join("\n   ", trail.TakeLast(4)));
    }
  }
  Console.WriteLine($"ゾンビで死亡 {hpAtStart.Count}件、遭遇開始時のHP平均 {hpAtStart.Average():F0} 分布 " + string.Join(" ", hpAtStart.GroupBy(h=>h/15*15).OrderBy(x=>x.Key).Select(x=>$"{x.Key}:{x.Count()}")));
  foreach (var l in lines) Console.WriteLine(l);
}}
