using System; using System.Linq; using ZombieSurvival.Core;
class T { static void Main(){
  var data = GameData.FromJson(System.IO.File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var g = new GameEngine(data, 1); g.StartGame(data.Classes[0].Id);
  var S=g.S; S.Bag.Clear(); S.Cols=5; S.Rows=3;
  // 2x1 item at right edge (3,0) -> rotate needs kick
  var a=new InvItem{InstanceId=1,Id="handgun",X=3,Y=2,W=2,H=1}; S.Bag.Add(a);
  bool ok=g.RotateItem(a); Console.WriteLine($"edge rotate {ok} -> {a.X},{a.Y} {a.W}x{a.H}");
  // blocked: fill all but a 1x2 vertical gap
  S.Bag.Clear(); var b=new InvItem{InstanceId=2,Id="handgun",X=0,Y=0,W=2,H=1}; S.Bag.Add(b);
  b.X=1;b.Y=1; for(int x=0;x<5;x++)for(int y=0;y<3;y++){ if((y==1&&(x==1||x==2))||(x==2&&y==0)) continue; S.Bag.Add(new InvItem{InstanceId=100+x*10+y,Id="ammo",X=x,Y=y,W=1,H=1}); }
  ok=g.RotateItem(b); Console.WriteLine($"tspin {ok} -> {b.X},{b.Y} {b.W}x{b.H} (expect 2,0 1x2)");
  // storage transfer
  S.Status=Status.Shelter; var c=S.Bag.First(i=>i.Id=="ammo");
  Console.WriteLine($"store {g.TransferItem(c)} bag={S.Bag.Count} st={S.Storage.Count} canUse={g.CanUse(c)}");
  Console.WriteLine($"retrieve {g.TransferItemTo(c,0,0)} (occupied-> false expected? ) ");
  Console.WriteLine($"place rotated in storage {g.PlaceItem(S.Storage.Count>0?S.Storage[0]:c,7,3,false)}");
}}
