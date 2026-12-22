using System; using System.Linq; using ZombieSurvival.Core;
class T { static void Main(){
  var data = GameData.FromJson(System.IO.File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  var g = new GameEngine(data, 1); g.StartGame("police");
  var S=g.S; S.Bag.Clear();
  var a=new InvItem{InstanceId=1,Id="ammo",X=0,Y=0,W=1,H=1,Count=5}; var b=new InvItem{InstanceId=2,Id="ammo",X=2,Y=0,W=1,H=1,Count=5}; S.Bag.Add(a); S.Bag.Add(b);
  Console.WriteLine($"drag b onto a: {g.PlaceItem(b,0,0,false)} a={a.Count} bagCount={S.Bag.Count} ammo={S.AmmoCount} (expect True 10 1 10)");
  var c=new InvItem{InstanceId=3,Id="ammo",X=3,Y=0,W=1,H=1,Count=5}; S.Bag.Add(c);
  Console.WriteLine($"overflow: {g.PlaceItem(c,0,0,false)} a={a.Count} c={c.Count} bag={S.Bag.Count} (expect True 12 3 2)");
  Console.WriteLine($"outside shelter transfer: {g.TransferItemTo(c,0,0)} (expect False)");
  S.Status=Status.Shelter;
  Console.WriteLine($"store c: {g.TransferItem(c)} st={S.Storage.Count}");
  var d=new InvItem{InstanceId=4,Id="ammo",X=3,Y=0,W=1,H=1,Count=4}; S.Bag.Add(d);
  Console.WriteLine($"drag d onto stored c: {g.TransferItemTo(d,S.Storage[0].X,S.Storage[0].Y)} storedCount={S.Storage[0].Count} bag={S.Bag.Count} (expect True 7 1)");
  var gold=S.Gold; Console.WriteLine($"sell stored: {g.Sell(S.Storage[0])} st={S.Storage.Count} gold+{S.Gold-gold}");
  Console.WriteLine($"storage size {S.StorageCols}x{S.StorageRows}");
}}
