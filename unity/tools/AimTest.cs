using System; using System.IO; using ZombieSurvival.Core;
class AimTest { static int Main(string[] a){
  var data=GameData.FromJson(File.ReadAllText(a[0])); var rng=new Random(1);
  var pb=new PixelBounds{X0=8,Y0=2,X1=24,Y1=31};
  foreach (var type in new[]{"normal","runner","brute","boss"}) {
    double sum=0; int n=200;
    for(int i=0;i<n;i++){ var am=new Aimer("handgun",type=="boss",rng); double t=0;
      while(t<20){ double cx,foot,h; Aim.EnemyLayout(data.EnemyView[type],t,t,out cx,out foot,out h); Box body; Aim.PlaceSprite(32,32,pb,cx,foot,h,out body);
        am.Update(1/60.0,body,data.AimSpeed["base"]+(data.AimSpeed.ContainsKey(type)?data.AimSpeed[type]:0),data.AimNearHead); t+=1/60.0;
        var z=Aim.Zone(am.X,am.Y,body,type=="boss"); if(t>0.6&&(z==AimZone.Head||z==AimZone.Crit)) break; }
      sum+=t; }
    Console.WriteLine(type+" avg seconds until crosshair on head: "+(sum/n).ToString("0.00"));
  }
  var b=new Box(200,100,80,200); Console.WriteLine(Aim.Zone(240,122,b,false)+" "+Aim.Zone(250,122,b,false)+" "+Aim.Zone(240,250,b,false)+" "+Aim.Zone(10,10,b,false));
  return 0; } }
