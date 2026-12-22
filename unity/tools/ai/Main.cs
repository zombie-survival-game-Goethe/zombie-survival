using System; using System.IO; using System.Linq; using ZombieSurvival.Core;
class MainC { static void Main(string[] a) {
  Run.Data = GameData.FromJson(File.ReadAllText("/home/claude/unity/ZombieSurvival100/Assets/ZombieSurvival/Resources/Data/gamedata.json"));
  string mode = a[0]; int n = int.Parse(a[1]); int seed0 = a.Length > 2 ? int.Parse(a[2]) : 1000000;
  if (mode == "base") Console.WriteLine(Run.Eval("baseline(前回)", s => Baseline.Step, n, seed0));
  if (mode == "bot") Console.WriteLine(Run.Eval("bot(default)", s => new Bot().Step, n, seed0));
  if (mode == "plan0") { int k = int.Parse(a[3]), h = int.Parse(a[4]); Console.WriteLine(Run.Eval($"planner(no item plan) K={k} H={h}", s => new Planner(new Bot(), k, h) { PlanItems = false }.Step, n, seed0)); }
  if (mode == "smart") Console.WriteLine(Run.Eval("smart(知識あり)", s => new SmartBot().Step, n, seed0));
  if (mode == "splan") { int k = int.Parse(a[3]), h = int.Parse(a[4]); Console.WriteLine(Run.Eval($"知識あり先読み K={k} H={h}", s => new Planner(new SmartBot(), k, h).Step, n, seed0)); }
  if (mode == "plan") { int k = int.Parse(a[3]), h = int.Parse(a[4]); Console.WriteLine(Run.Eval($"planner K={k} H={h}", s => new Planner(new Bot(), k, h).Step, n, seed0)); }
}}
