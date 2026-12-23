using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Hunt { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText(a.Length>1?a[1]:"/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  int N=int.Parse(a[0]); var k=new Dictionary<string,double>(ClearBot.Defaults);
  var sw=System.Diagnostics.Stopwatch.StartNew();
  var r=Learn2.Batch(k,N,20000000);
  var cls=new[]{"police","doctor","civilian"};
  Console.WriteLine($"{r.Count}プレイ：クリア {r.Count(x=>x.Clear)}回（{r.Count(x=>x.Clear)*100.0/r.Count:F3}%） 平均フェーズ {r.Average(x=>x.Phase):F1}  ({sw.Elapsed.TotalSeconds:F0}s)");
  foreach(var p in new[]{41,51,61,71,81,91,100}) Console.Write($"{p}:{r.Count(x=>x.Phase>=p)*100.0/r.Count:F2}% "); Console.WriteLine();
  for(int c=0;c<3;c++) Console.WriteLine($"  {cls[c]} クリア {Enumerable.Range(0,r.Count).Count(i=>i%3==c&&r[i].Clear)}");
  foreach(var i in Enumerable.Range(0,r.Count).Where(i=>r[i].Clear).Take(20)) Console.WriteLine($"  クリアした種: {cls[i%3]} {20000000+i/3}");
  foreach (var gp in r.Where(x=>x.Phase>=81&&!x.Clear).GroupBy(x => x.Bucket).OrderByDescending(gp => gp.Count()).Take(6)) Console.WriteLine($"  81以降の死に方: {Learn2.Describe(gp.Key)} {gp.Count()}");
}}
