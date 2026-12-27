// 全部の数値をまとめて少しずつ動かし、良くなった時だけ採用（失敗の多い所に効く数値を優先して動かす）
using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Tune2 { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText(a.Length>2?a[2]:"/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  int iters=int.Parse(a[0]); string outp=a[1];
  var k=new Dictionary<string,double>(ClearBot.Defaults); var keys=k.Keys.ToList(); var rnd=new Random(7);
  int N=600; var cur=Learn2.Batch(k,N,3100000); double cs=Learn2.Score(cur);
  Console.WriteLine($"start {cs:F2}");
  for(int it=0;it<iters;it++){
    var k2=new Dictionary<string,double>(k);
    int m=1+rnd.Next(3);
    for(int j=0;j<m;j++){ var key=keys[rnd.Next(keys.Count)]; double v=k2[key]; double step=Math.Max(0.3, Math.Abs(v)*0.35); k2[key]=Math.Max(0, v+(rnd.NextDouble()*2-1)*step); }
    var r=Learn2.Batch(k2,N,3100000); double s=Learn2.Score(r);
    if(s>cs+0.08){ cs=s; k=k2; Console.WriteLine($"[{it}] {s:F2}  "+string.Join(", ",k.Where(kv=>Math.Abs(kv.Value-ClearBot.Defaults[kv.Key])>1e-9).Select(kv=>$"{kv.Key}={kv.Value:0.##}"))); }
  }
  File.WriteAllLines(outp,k.Select(kv=>$"{kv.Key}\t{kv.Value}"));
  var t0=Learn2.Batch(new Dictionary<string,double>(ClearBot.Defaults),N,7700000); var t1=Learn2.Batch(k,N,7700000);
  Console.WriteLine($"新しい種：前 {Learn2.Score(t0):F2}（平均{t0.Average(x=>x.Phase):F1}）→ 後 {Learn2.Score(t1):F2}（平均{t1.Average(x=>x.Phase):F1} クリア{t1.Count(x=>x.Clear)}/{t1.Count}）");
}}
