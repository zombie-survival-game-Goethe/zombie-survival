using System; using System.IO; using System.Linq; using System.Collections.Generic; using ZombieSurvival.Core;
class Stat { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText(a.Length>0?a[0]:"/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var cnt=new Dictionary<string,int>(); var cls=new[]{"police","doctor","civilian"}; int N=1500; long goldAtShelter=0; int shelters=0;
  for(int i=0;i<N;i++){ var g=new GameEngine(Run.Data,40000000+i); var r=new Random(i); g.StartGame(cls[i%3]); var b=new ClearBot(); int n=0;
    while(g.S.Status!=Status.GameOver&&g.S.Status!=Status.Clear&&n++<6000){ int before=g.S.Log.Count; bool sh=g.S.Status==Status.Shelter; if(sh){goldAtShelter+=g.S.Gold;shelters++;}
      b.Step(g,r);
      foreach(var e in g.S.Log.Skip(before)){ var t=e.Text;
        foreach(var key in new[]{"作業台で","分解して","充電した","強化した","依頼「","報酬","を受けた"}) if(t.Contains(key)){ string k=key; if(key=="作業台で"){var m=t.IndexOf("「"); var e2=t.IndexOf("」",m+1); if(m>=0&&e2>m) k="作る:"+t.Substring(m+1,e2-m-1);} cnt[k]=cnt.GetValueOrDefault(k)+1;}
        if(t.Contains("購入した")){var m=t.IndexOf("「"); var e3=m>=0?t.IndexOf("」",m+1):-1; if(e3>m&&m>=0){var k="買う:"+t.Substring(m+1,e3-m-1); cnt[k]=cnt.GetValueOrDefault(k)+1;} else cnt["買う:弾"]=cnt.GetValueOrDefault("買う:弾")+1;}
        foreach(var nm in new[]{"火炎瓶","スタンガン","瓶を遠く","防弾装備を身につけ"}) if(t.Contains(nm)&&!t.Contains("購入")&&!t.Contains("作業台")&&!t.Contains("報酬")) cnt["使う/拾う:"+nm]=cnt.GetValueOrDefault("使う/拾う:"+nm)+1;
      }
      if(g.S.Log.Count>200) g.S.Log.RemoveRange(0,150);
    }}
  Console.WriteLine($"セーフルームでの所持金 平均 {goldAtShelter/(double)shelters:F1}G");
  foreach(var kv in cnt.OrderByDescending(x=>x.Value)) Console.WriteLine($"  {kv.Key} {kv.Value/(double)N:F2}回/プレイ");
}}
