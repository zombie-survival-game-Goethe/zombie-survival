// ゲームのデータ（職業・ステージ・敵・武器・アイテム）。Resources/Data/gamedata.json から読み込む
// 値を変える時は gamedata.json を直す（ブラウザ版から書き出したもの）
using System.Collections.Generic;
using System.Linq;

namespace ZombieSurvival.Core
{
    public class ClassDef { public string Id, Name, Desc; public int Cols, Rows; public List<string> Items = new List<string>(); }
    public class StageDef { public int Index; public string Name, Desc; public double Encounter, Item, Happening, Event, FoodRate, InfectPerTurn; }
    public class ZombieDef { public string Id, Name; public int Dmg, Hp, Reward, InfPenalty, DeathGas; public double EvaPenalty; public List<string> ImmuneTo = new List<string>(); public bool EventOnly, Big;
        // 倒すのに必要な発数：武器 → [頭, 体]（書いていない武器は1発。体力は24を発数で割った分ずつ減る）
        public Dictionary<string, int[]> Kills = new Dictionary<string, int[]>(); }
    public class WeaponDef { public string Id, Name; public int Power; public bool UsesAmmo, SingleUse, Melee, Innate; }   // Melee=殴る（狙わない）、Innate=持っていなくても使える（素手）
    public class ItemDef { public string Id, Name, Type, Desc; public int W, H, Count, MaxCount, Uses, Charge; public bool Metal, Stackable, NoRandomDrop, EventOnly; public double Weight = 1; }
    public class BossAttackDef { public string Id, Name, Desc; }
    public class BossDef { public string Name; public int Hp; public Dictionary<string, int> WeaponDamage = new Dictionary<string, int>(); public List<BossAttackDef> Attacks = new List<BossAttackDef>(); }
    public class EnemyViewDef { public double H, Sway, Speed; }

    public class GameData
    {
        public List<ClassDef> Classes = new List<ClassDef>();
        public List<StageDef> Stages = new List<StageDef>();
        public Dictionary<string, ZombieDef> Zombies = new Dictionary<string, ZombieDef>();
        public Dictionary<string, WeaponDef> Weapons = new Dictionary<string, WeaponDef>();
        public Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
        public List<string> ItemOrder = new List<string>();
        public BossDef Boss = new BossDef();
        public Dictionary<string, int> SellBase = new Dictionary<string, int>();
        public Dictionary<string, int> SellOverride = new Dictionary<string, int>();
        public Dictionary<string, EnemyViewDef> EnemyView = new Dictionary<string, EnemyViewDef>();
        public Dictionary<string, double> AimMult = new Dictionary<string, double>();
        public Dictionary<string, double> BossAimMult = new Dictionary<string, double>();
        public Dictionary<string, double> AimSpeed = new Dictionary<string, double>();
        public double AimNearHead = 0.4;
        public double GuardArmorDrop = 0.35;   // 警備員ゾンビが防弾装備を落とす確率
        public Dictionary<string, string> EndingClassLine = new Dictionary<string, string>();

        public int AmmoPerPickup = 5, KillReward = 3, BackpackPrice = 30, ShopSlots = 3, ShelterHpHeal = 20;
        public double SellRate = 0.75;
        public List<string> AutoEatOrder = new List<string>();
        public static readonly string[] FoodIds = { "canned_food", "dog_food", "raw_meat" };

        public ClassDef Class(string id) => Classes.First(c => c.Id == id);

        public static GameData FromJson(string json)
        {
            var root = (Dictionary<string, object>)MiniJson.Parse(json);
            var g = new GameData();
            foreach (Dictionary<string, object> c in root.Arr("classes"))
                g.Classes.Add(new ClassDef { Id = c.Str("id"), Name = c.Str("name"), Desc = c.Str("desc"), Cols = (int)c.Num("cols"), Rows = (int)c.Num("rows"), Items = c.Arr("items").Cast<string>().ToList() });
            foreach (Dictionary<string, object> s in root.Arr("stages"))
                g.Stages.Add(new StageDef { Index = (int)s.Num("index"), Name = s.Str("name"), Desc = s.Str("desc"), Encounter = s.Num("encounter"), Item = s.Num("item"), Happening = s.Num("happening"), Event = s.Num("event"), FoodRate = s.Num("foodRate"), InfectPerTurn = s.Num("infectPerTurn") });
            foreach (Dictionary<string, object> z in root.Arr("zombies"))
            {
                g.Zombies[z.Str("id")] = new ZombieDef { Id = z.Str("id"), Name = z.Str("name"), Dmg = (int)z.Num("dmg"), Hp = (int)z.Num("hp", 1), Reward = (int)z.Num("reward", 3), InfPenalty = (int)z.Num("infPenalty"), DeathGas = (int)z.Num("deathGas"), EvaPenalty = z.Num("evaPenalty"), ImmuneTo = z.Arr("immuneTo").Cast<string>().ToList(), EventOnly = z.Bool("eventOnly"), Big = z.Bool("big") };
                var zd = g.Zombies[z.Str("id")];
                if (z.TryGetValue("kills", out var ko) && ko is Dictionary<string, object> kd)
                    foreach (var kv in kd) zd.Kills[kv.Key] = ((List<object>)kv.Value).Select(v => (int)(double)v).ToArray();
            }
            foreach (Dictionary<string, object> w in root.Arr("weapons"))
                g.Weapons[w.Str("id")] = new WeaponDef { Id = w.Str("id"), Name = w.Str("name"), Power = (int)w.Num("power"), UsesAmmo = w.Bool("usesAmmo"), SingleUse = w.Bool("singleUse"), Melee = w.Bool("melee"), Innate = w.Bool("innate") };
            foreach (Dictionary<string, object> it in root.Arr("items"))
            {
                var d = new ItemDef { Id = it.Str("id"), Name = it.Str("name"), Type = it.Str("type"), Desc = it.Str("desc"), W = (int)it.Num("w", 1), H = (int)it.Num("h", 1), Count = (int)it.Num("count", 1), MaxCount = (int)it.Num("maxCount", 1), Uses = (int)it.Num("uses"), Charge = (int)it.Num("charge"), Metal = it.Bool("metal"), Stackable = it.Bool("stackable"), NoRandomDrop = it.Bool("noRandomDrop"), EventOnly = it.Bool("eventOnly"), Weight = it.Num("weight", 1) };
                g.Items[d.Id] = d; g.ItemOrder.Add(d.Id);
            }
            var b = root.Obj("boss");
            g.Boss.Name = b.Str("name"); g.Boss.Hp = (int)b.Num("hp");
            foreach (var kv in b.Obj("weaponDamage")) g.Boss.WeaponDamage[kv.Key] = (int)(double)kv.Value;
            foreach (Dictionary<string, object> a in b.Arr("attacks")) g.Boss.Attacks.Add(new BossAttackDef { Id = a.Str("id"), Name = a.Str("name"), Desc = a.Str("desc") });
            foreach (var kv in root.Obj("prices")) g.SellBase[kv.Key] = (int)(double)kv.Value;
            foreach (var kv in root.Obj("sellOverride")) g.SellOverride[kv.Key] = (int)(double)kv.Value;
            var k = root.Obj("constants");
            g.AmmoPerPickup = (int)k.Num("AMMO_PER_PICKUP", 5); g.KillReward = (int)k.Num("KILL_REWARD", 3);
            g.BackpackPrice = (int)k.Num("BACKPACK_PRICE", 30); g.ShopSlots = (int)k.Num("SHOP_SLOTS", 3);
            g.ShelterHpHeal = (int)k.Num("SHELTER_HP_HEAL", 20); g.SellRate = k.Num("SELL_RATE", 0.75);
            g.AutoEatOrder = k.Arr("AUTO_EAT_ORDER").Cast<string>().ToList();
            var f = root.Obj("fps");
            foreach (var kv in f.Obj("FPS_ENEMY")) { var e = (Dictionary<string, object>)kv.Value; g.EnemyView[kv.Key] = new EnemyViewDef { H = e.Num("h"), Sway = e.Num("sway"), Speed = e.Num("speed") }; }
            foreach (var kv in f.Obj("FPS_MULT")) g.AimMult[kv.Key] = (double)kv.Value;
            foreach (var kv in f.Obj("FPS_BOSS_MULT")) g.BossAimMult[kv.Key] = (double)kv.Value;
            foreach (var kv in f.Obj("FPS_AIM_SPEED")) g.AimSpeed[kv.Key] = (double)kv.Value;
            g.AimNearHead = f.Num("FPS_AIM_NEAR_HEAD", 0.4);
            var end = root.Obj("endingClassLine");
            if (end != null) foreach (var kv in end) g.EndingClassLine[kv.Key] = kv.Value as string;
            return g;
        }
    }
}
