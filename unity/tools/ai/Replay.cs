using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Replay { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var k = new Dictionary<string,double>(ClearBot.Defaults);
  int N=int.Parse(a[0]); var cls=new[]{"police","doctor","civilian"}; var sw=System.Diagnostics.Stopwatch.StartNew();
  // クリアするまで遊び続ける（並列）
  var res = Learn2.Batch(k, N, 70000000);
  var wins = Enumerable.Range(0,res.Count).Where(i=>res[i].Clear).ToList();
  Console.WriteLine($"{res.Count}回遊んで、クリア {wins.Count}回（{wins.Count*100.0/res.Count:F3}%）、平均フェーズ {res.Average(x=>x.Phase):F1}（{sw.Elapsed.TotalSeconds:F0}秒）");
  Console.WriteLine("職業別クリア：" + string.Join(" / ", Enumerable.Range(0,3).Select(c=>$"{cls[c]} {wins.Count(i=>i%3==c)}")));
  Console.WriteLine("最初のクリア：" + (wins.Count>0 ? $"{wins[0]+1}回目" : "なし"));
  if (wins.Count==0) return;
  // 1つ目のクリアを、ログ全部つきで再生して保存
  int w=wins[0]; int seed=70000000+w/3; string c0=cls[w%3];
  var g=new GameEngine(Run.Data,seed); var r=new Random(seed ^ 0x5bd1e995); g.StartGame(c0); var b=new ClearBot(k); var all=new List<string>(); int n=0; int seen=0;
  while(g.S.Status!=Status.GameOver&&g.S.Status!=Status.Clear&&n++<6000){
    int ph=g.S.Phase; var st=g.S.Status; int before=g.S.Log.Count;
    b.Step(g,r);
    foreach(var e in g.S.Log.Skip(before)) all.Add($"[フェーズ{Math.Min(ph,100),3}] {e.Text}");
    if(g.S.Log.Count>300) g.S.Log.RemoveRange(0,200);
  }
  File.WriteAllLines(a[1], new[]{$"AIのクリア記録  職業:{g.S.Class.Name}  種:{seed}  結果:{g.S.Status}  HP{g.S.Hp} 空腹{g.S.Hunger} 汚染{g.S.Infection} 所持金{g.S.Gold}G", ""}.Concat(all));
  Console.WriteLine($"記録：{c0} 種{seed} → {g.S.Status}（{all.Count}行）");
  // 勝った回の共通点
  Console.WriteLine("クリアした回の死に方以外の比較は省略");
}}
