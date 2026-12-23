using System; using System.IO; using System.Linq; using ZombieSurvival.Core;
class MainC { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  string mode = a[0]; int n = int.Parse(a[1]); int seed0 = a.Length > 2 ? int.Parse(a[2]) : 1000000;
  var sw = System.Diagnostics.Stopwatch.StartNew();
  if (mode == "smart") Console.WriteLine(Run.Eval("smart(前回の知識AI)", s => new SmartBot().Step, n, seed0));
  if (mode == "clear") Console.WriteLine(Run.Eval("clear(損の計算AI)", s => new ClearBot().Step, n, seed0));
  if (mode == "splan") { int k = int.Parse(a[3]), h = int.Parse(a[4]); Console.WriteLine(Run.Eval($"知識あり先読み K={k} H={h}", s => new Planner(new SmartBot(), k, h).Step, n, seed0)); }
  if (mode == "cplan") { int k = int.Parse(a[3]), h = int.Parse(a[4]); Console.WriteLine(Run.Eval($"clear先読み K={k} H={h}", s => new Planner(new ClearBot(), k, h).Step, n, seed0)); }
  Console.WriteLine($"({sw.Elapsed.TotalSeconds:F0}s)");
}}
