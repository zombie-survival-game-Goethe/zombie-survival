using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Dmg { static void Main() {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var cls = new[] { "police", "doctor", "civilian" };
  var taken=new double[10]; var healed=new double[10]; var enc=new double[10]; var reach=new int[10]; var src=new Dictionary<string,double>();
  int N=900;
  for (int i = 0; i < N; i++) {
    var g = new GameEngine(Run.Data, 3100000 + i/3); var r = new Random(i); g.StartGame(cls[i%3]); var b=new ClearBot(); int n=0; int lastStage=-1;
    while (g.S.Status != Status.GameOver && g.S.Status != Status.Clear && n++ < 6000) {
      int st=Math.Min(9,(Math.Min(g.S.Phase,100)-1)/10); if(st!=lastStage){reach[st]++;lastStage=st;}
      int hp0=g.S.Hp; var stat=g.S.Status; string key = stat==Status.Encounter? "敵:"+g.S.CurrentEnemy.Def.Name : stat==Status.Choice? "ハプニング" : stat==Status.Boss?"ボス":stat==Status.Shelter?"セーフルーム":"探索/アイテム";
      bool wasEnc = stat==Status.Encounter; int ph0=g.S.Phase;
      b.Step(g,r);
      int d=g.S.Hp-hp0; if(d<0){taken[st]+=-d; src[key]=src.GetValueOrDefault(key)+(-d);} else healed[st]+=d;
      if(stat==Status.Explore && g.S.Status==Status.Encounter) enc[st]++;
    }
  }
  Console.WriteLine("stage  到達  受けたダメージ/人  回復/人  遭遇回数/人");
  string[] stn={"農場","住宅街","学校","警察署","病院","モール","空港","館","刑務所","脱出"};
  for(int s=0;s<10;s++) if(reach[s]>0) Console.WriteLine($"{stn[s],-4} {reach[s]*100.0/N,5:F0}%  {taken[s]/reach[s],6:F0}  {healed[s]/reach[s],6:F0}  {enc[s]/reach[s],5:F1}");
  double tot=src.Values.Sum(); foreach(var kv in src.OrderByDescending(x=>x.Value).Take(10)) Console.WriteLine($"  {kv.Key} {kv.Value*100/tot:F1}%");
}}
