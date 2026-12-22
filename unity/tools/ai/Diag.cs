using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Diag { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  int N=int.Parse(a[1]); string[] st={"農場","住宅街","学校","警察署","病院","モール","空港","館","刑務所","脱出"};
  var death=new int[10,4]; var reach=new int[11]; int bossWin=0, bossTry=0; var kitAtBoss=new List<string>();
  var lock81=new List<int>();
  for(int i=0;i<N;i++){ var cls=new[]{"police","doctor","civilian"}[i%3];
    var g=new GameEngine(Run.Data,8000000+i); var r=new Random(i); g.StartGame(cls);
    Bot b = a[0]=="smart" ? new SmartBot() : new Bot(); int n=0; bool sawBoss=false; int lockedTurns=0;
    while(g.S.Status!=Status.GameOver&&g.S.Status!=Status.Clear&&n++<6000){
      if(g.S.Status==Status.Boss&&!sawBoss){sawBoss=true;bossTry++; kitAtBoss.Add($"R{g.S.Bag.Count(x=>x.Id=="rocket_launcher")} S{(g.S.Has("shotgun")?1:0)} A{g.S.AmmoCount} F{g.S.Bag.Count(x=>x.Id=="flare")} hp{g.S.Hp} inf{g.S.Infection} hun{g.S.Hunger}");}
      if(g.IsLockedDown) lockedTurns++;
      b.Step(g,r); }
    if (lockedTurns>0) lock81.Add(lockedTurns);
    int stg=Math.Min(9,(Math.Min(g.S.Phase,100)-1)/10); for(int k=0;k<=stg;k++) reach[k]++;
    if(g.S.Status==Status.Clear){bossWin++; continue;}
    int c= g.S.Death==DeathCause.Hp?0:g.S.Death==DeathCause.Hunger?1:g.S.Death==DeathCause.Infection?2:3; death[stg,c]++; }
  Console.WriteLine("stage  reach  die(HP/Hun/Inf)  passRate");
  for(int k=0;k<10;k++){ int d=death[k,0]+death[k,1]+death[k,2]+death[k,3]; Console.WriteLine($"{st[k],-4} {reach[k]*100.0/N,5:F1}%  {death[k,0]*100.0/N:F1}/{death[k,1]*100.0/N:F1}/{death[k,2]*100.0/N:F1}  pass {(reach[k]>0?(reach[k]-d)*100.0/reach[k]:0):F0}%"); }
  Console.WriteLine($"boss {bossWin}/{bossTry}"); foreach(var k in kitAtBoss.Take(12)) Console.WriteLine("  "+k);
  if(lock81.Count>0) Console.WriteLine($"prison locked turns avg {lock81.Average():F1} (n={lock81.Count})");
}}
