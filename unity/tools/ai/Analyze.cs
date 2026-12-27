// クリアした回・深くまで行った回と、それ以外を比べる
using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
public class Snap { public int Stage, Hp, Hunger, Inf, Gold, Ammo, Food, Heal, Anti, Flare, Armor; public bool Shotgun, Handgun, Rocket, Mask, Crowbar; }
public class Rec { public bool Clear; public int Phase; public string Cls; public List<Snap> Snaps=new List<Snap>(); public int Enc, Fight, Flee, FleeFail, Dmg, HpLost, Melee, Shot; public Dictionary<string,int> W=new Dictionary<string,int>(); }
class Analyze {
  static readonly string[] Food={"canned_food","cooked_meat","dog_food","raw_meat"};
  static Snap Take(GameEngine g){ var S=g.S; var all=S.Bag; Func<string,int> c=id=>all.Count(i=>i.Id==id);
    return new Snap{Stage=S.StageIndex,Hp=S.Hp,Hunger=S.Hunger,Inf=S.Infection,Gold=S.Gold,Ammo=S.AmmoCount,Food=all.Count(i=>Food.Contains(i.Id)),Heal=c("medkit")*2+c("bandage"),Anti=c("antibiotics"),Flare=c("flare"),Armor=g.LevelOf("armor"),Shotgun=S.Has("shotgun"),Handgun=S.Has("handgun"),Rocket=S.Has("rocket_launcher"),Mask=S.Has("gas_mask"),Crowbar=S.Has("crowbar")}; }
  public static Rec Play(string cls,int seed,Dictionary<string,double> k){
    var g=new GameEngine(Run.Data,seed); var r=new Random(seed ^ 0x5bd1e995); g.StartGame(cls); var b=new ClearBot(k); var R=new Rec{Cls=cls}; int n=0; int lastPh=-1; Enemy lastE=null;
    while(g.S.Status!=Status.GameOver&&g.S.Status!=Status.Clear&&n++<6000){
      var S=g.S;
      if(S.Status==Status.Shelter && S.Phase!=lastPh){ R.Snaps.Add(Take(g)); lastPh=S.Phase; }
      int hp0=S.Hp; var st=S.Status; var e=S.CurrentEnemy; int before=S.Log.Count;
      if(st==Status.Encounter && e!=lastE){ R.Enc++; lastE=e; }
      b.Step(g,r);
      if(st==Status.Encounter){ R.HpLost+=Math.Max(0,hp0-S.Hp);
        foreach(var le in S.Log.Skip(before)){ var t=le.Text; if(t.Contains("逃走に成功")||t.Contains("逃げ切った")||t.Contains("安全に逃走")) R.Flee++; if(t.Contains("逃走失敗")) R.FleeFail++; if(t.Contains("撃破")||t.Contains("殴り倒した")) R.Fight++; } }
      if(S.Log.Count>300) S.Log.RemoveRange(0,200);
    }
    R.Clear=g.S.Status==Status.Clear; R.Phase=Math.Min(g.S.Phase,100); return R; }
  static void Main(string[] a){
    Run.Data=GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
    int N=int.Parse(a[0]); var cls=new[]{"police","doctor","civilian"}; var k=new Dictionary<string,double>(ClearBot.Defaults);
    var recs=Enumerable.Range(0,N*3).AsParallel().Select(i=>Play(cls[i%3],60000000+i/3,k)).ToList();
    var good=recs.Where(x=>x.Phase>=81).ToList(); Console.WriteLine($"{recs.Count}回：クリア{recs.Count(x=>x.Clear)}　81以上{good.Count}");
    // ステージの入り口（セーフルーム）ごとに、その先で「81以上まで行った回」と「そのステージで死んだ回」を比べる
    string[] stn={"","住宅街","学校","警察署","病院","モール","空港","館","刑務所","脱出地点"};
    Console.WriteLine("入口 | 群 | 人数 | HP 空腹 汚染 所持金 | 弾 食料 回復 抗生 発煙 | ショットガン ハンドガン ロケラン マスク バール 防弾");
    for(int s=1;s<=9;s++){
      var at=recs.Where(x=>x.Snaps.Count>=s).Select(x=>new{x, sn=x.Snaps[s-1]}).ToList();
      var g1=at.Where(t=>t.x.Phase>=81).ToList(); var g2=at.Where(t=>t.x.Phase<=s*10+10 && !t.x.Clear).ToList();
      var groups=new[]{g1,g2}; var names=new[]{"行けた","ここで死"};
      for(int gi=0;gi<2;gi++){ var gr=groups[gi]; var nm=names[gi]; if(gr.Count==0) continue;
        Func<Func<Snap,double>,string> m=f=>gr.Average(t=>f(t.sn)).ToString("F1");
        Func<Func<Snap,bool>,string> p=f=>(gr.Count(t=>f(t.sn))*100.0/gr.Count).ToString("F0")+"%";
        Console.WriteLine($"{stn[s],-4}|{nm}|{gr.Count,6}| {m(x=>x.Hp)} {m(x=>x.Hunger)} {m(x=>x.Inf)} {m(x=>x.Gold)} | {m(x=>x.Ammo)} {m(x=>x.Food)} {m(x=>x.Heal)} {m(x=>x.Anti)} {m(x=>x.Flare)} | {p(x=>x.Shotgun)} {p(x=>x.Handgun)} {p(x=>x.Rocket)} {p(x=>x.Mask)} {p(x=>x.Crowbar)} {p(x=>x.Armor>0)}");
      }
    }
    var gs=new[]{good,recs.Where(x=>x.Phase<81).ToList()}; var ns=new[]{"81以上","それ以外"};
    for(int gi=0;gi<2;gi++){ var gr=gs[gi]; var nm=ns[gi];
      double ph=gr.Average(x=>x.Phase);
      Console.WriteLine($"{nm}: 遭遇{gr.Average(x=>x.Enc/(double)x.Phase*10):F2}/10フェーズ 倒した割合{gr.Sum(x=>x.Fight)*100.0/Math.Max(1,gr.Sum(x=>x.Fight+x.Flee)):F0}% 逃走失敗率{gr.Sum(x=>x.FleeFail)*100.0/Math.Max(1,gr.Sum(x=>x.Flee+x.FleeFail)):F0}% 戦闘で失うHP/遭遇 {gr.Sum(x=>x.HpLost)/(double)Math.Max(1,gr.Sum(x=>x.Enc)):F1}");
    }
    Console.WriteLine("職業：81以上の内訳 "+string.Join(" ",cls.Select(c=>$"{c} {good.Count(x=>x.Cls==c)*100.0/recs.Count(x=>x.Cls==c):F2}%")));
  }
}
