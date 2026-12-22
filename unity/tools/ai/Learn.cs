using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Learn { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  Planner.Record = new List<ChoiceRec>();
  int n=int.Parse(a[0]);
  var bp = new double[]{65,43.8,45.1,31.8,0,4,2,1,0,0,0,0};
  foreach (var cls in new[]{"police","doctor","civilian"})
    Enumerable.Range(0,n).AsParallel().ForAll(i => Run.Play(cls, 900000+i, new Planner(new Bot(bp), 12, 15).Step));
  // 選択肢の文言（数字や名前を除いた形）ごとに、選ばれた割合
  Func<string,string> norm = l => System.Text.RegularExpressions.Regex.Replace(l, @"[0-9]+", "#");
  var seen = new Dictionary<string,int>(); var picked = new Dictionary<string,int>();
  foreach (var rec in Planner.Record) for (int i=0;i<rec.Labels.Count;i++){ var k=norm(rec.Labels[i]); int pick=rec.Pick; seen[k]=seen.TryGetValue(k,out var c)?c+1:1; if(i==pick) picked[k]=picked.TryGetValue(k,out var d)?d+1:1; }
  using (var w = new StreamWriter("choice_prefs.tsv"))
    foreach (var k in seen.Keys.OrderByDescending(k=>seen[k])) { int p = picked.TryGetValue(k,out var x)?x:0; w.WriteLine($"{(double)p/seen[k]:F3}\t{seen[k]}\t{k}"); }
  Console.WriteLine("choices recorded: "+Planner.Record.Count);
}}
