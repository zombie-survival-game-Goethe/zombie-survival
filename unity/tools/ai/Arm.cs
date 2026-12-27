using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Arm { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var cls=new[]{"police","doctor","civilian"};
  foreach(int lv in new[]{0,1,2,3}){
    var res=Enumerable.Range(0,3000).AsParallel().Select(i=>{ var g=new GameEngine(Run.Data,50000000+i/3); var r=new Random(i); g.StartGame(cls[i%3]);
      if(lv>0){ g.S.Cols+=2; g.AddItem("armor"); var it=g.S.Bag.First(x=>x.Id=="armor"); it.Level=lv; }
      var b=new ClearBot(); int n=0; while(g.S.Status!=Status.GameOver&&g.S.Status!=Status.Clear&&n++<6000){ b.Step(g,r); if(g.S.Log.Count>200) g.S.Log.RemoveRange(0,150);} return (Math.Min(g.S.Phase,100), g.S.Status==Status.Clear); }).ToList();
    Console.WriteLine($"防弾装備LV{lv}（最初から）：平均フェーズ {res.Average(x=>x.Item1):F1}  クリア {res.Count(x=>x.Item2)}/3000");
  }
}}
