// うまくいった回の特徴に近づける直し方を1つずつ試し、効いたものだけ残す
using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Imitate { static void Main(string[] a){
  Run.Data=GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  int N=int.Parse(a[0]);
  var k=new Dictionary<string,double>(ClearBot.Defaults);
  Func<Dictionary<string,double>,List<GameResult>> run=kk=>Learn2.Batch(kk,N,3100000);
  Func<List<GameResult>,double> sc=r=>r.Average(x=>x.Phase)+5.0*r.Count(x=>x.Phase>=81)*100.0/r.Count+300.0*r.Count(x=>x.Clear)/r.Count;   // 81まで行く割合も重く見る
  var cur=run(k); double cs=sc(cur);
  Console.WriteLine($"はじめ：点数{cs:F2}（平均{cur.Average(x=>x.Phase):F2}・81以上{cur.Count(x=>x.Phase>=81)*100.0/cur.Count:F2}%）");
  var cands=new List<Tuple<string,string,double>>{
    Tuple.Create("HPを高く保つ：包帯を早めに","healBandage",15.0), Tuple.Create("HPを高く保つ：救急箱を早めに","healMedkit",15.0),
    Tuple.Create("HPを高く保つ：回復アイテムを手放さない","healKeep",4.0), Tuple.Create("体力が減るのをもっと嫌う","costHp",0.3),
    Tuple.Create("逃げるより戦う（逃げるのを少し嫌う）","fleeBias",8.0), Tuple.Create("逃げるより戦う（逃げるのをもっと嫌う）","fleeBias",16.0),
    Tuple.Create("バールを大事にする","crowVal",5.0), Tuple.Create("病院の後はガスマスクを手放す","maskAfter",1.0),
    Tuple.Create("序盤の食料を多めに","food0",1.0), Tuple.Create("中盤の食料を多めに","food4",1.0),
    Tuple.Create("弾を多めに","ammo4",4.0), Tuple.Create("バール・素手で戦うのをためらわない","meleeBias",-6.0)};
  bool improved=true; int round=0;
  while(improved && round++<4){ improved=false;
    foreach(var c in cands){
      var k2=new Dictionary<string,double>(k); k2[c.Item2]=Math.Max(0,k2[c.Item2]+c.Item3) + (c.Item2=="meleeBias"? c.Item3 - Math.Max(0,k[c.Item2]+c.Item3) + k[c.Item2] - k[c.Item2] : 0);
      if(c.Item2=="meleeBias") k2[c.Item2]=k[c.Item2]+c.Item3;
      var r=run(k2); double s=sc(r);
      bool ok=s>cs+0.15;
      Console.WriteLine($"  {(ok?"採用":"　　")} {c.Item1}：点数{s:F2}（平均{r.Average(x=>x.Phase):F2}・81以上{r.Count(x=>x.Phase>=81)*100.0/r.Count:F2}%）");
      if(ok){ k=k2; cs=s; improved=true; }
    }
  }
  File.WriteAllLines(a[1],k.Select(kv=>$"{kv.Key}\t{kv.Value}"));
  // 新しい種で確かめる（たくさん）
  int M=int.Parse(a[2]);
  var t0=Learn2.Batch(new Dictionary<string,double>(ClearBot.Defaults),M,70000000); var t1=Learn2.Batch(k,M,70000000);
  Console.WriteLine($"新しい種で確認（{t0.Count}回ずつ）：前 平均{t0.Average(x=>x.Phase):F2}・81以上{t0.Count(x=>x.Phase>=81)*100.0/t0.Count:F2}%・クリア{t0.Count(x=>x.Clear)}回 → 後 平均{t1.Average(x=>x.Phase):F2}・81以上{t1.Count(x=>x.Phase>=81)*100.0/t1.Count:F2}%・クリア{t1.Count(x=>x.Clear)}回");
}}
