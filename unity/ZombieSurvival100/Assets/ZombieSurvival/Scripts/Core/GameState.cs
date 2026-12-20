// 1回のプレイの状態（体力・フェーズ・カバンの中身など）
using System.Collections.Generic;
using System.Linq;

namespace ZombieSurvival.Core
{
    public enum Status { Title, Explore, Encounter, ItemFound, Choice, Shelter, Boss, GameOver, Clear }
    public enum LogKind { Normal, Success, Warning, Danger }
    public enum DeathCause { None, Hp, Infection, Hunger }
    public enum AimZone { Crit, Head, Body, Miss }

    public class InvItem
    {
        public int InstanceId;
        public string Id;
        public int X, Y, W, H;
        public int Count = 1;   // 弾薬の発数
        public int Uses;        // 消火器の残り回数
    }

    public class Enemy
    {
        public ZombieDef Def;
        public int Hp;
        public string Type => Def.Id;
    }

    public class BossFight
    {
        public int Hp, MaxHp, Turn = 1;
        public BossAttackDef NextAttack;
    }

    public class FoundItem { public string Id; public int Count = -1; }  // Count: 弾薬の発数など（-1 = いつもの数）

    // ハプニングの選択肢（「バールでこじ開ける」「立ち去る」など）
    public class ChoiceOption
    {
        public string Label;
        public bool Disabled;
        public System.Action Run;
    }

    public class ForcedEncounter { public string Type; public int StageIdx = -1; public string Reason; }

    public class LogEntry { public string Text; public LogKind Kind; }

    public class GameState
    {
        public Status Status = Status.Title;
        public ClassDef Class;
        public int Phase = 1;
        public int Hp = 100, MaxHp = 100;
        public int Hunger = 100, MaxHunger = 100;
        public int Infection;
        public int Gold;
        public int Cols = 5, Rows = 3;
        public bool BoughtBackpack;
        public List<InvItem> Bag = new List<InvItem>();
        public List<InvItem> Storage = new List<InvItem>();   // セーフルームのストレージ（そのプレイの間ずっと残る）
        public int StorageCols = 8, StorageRows = 4;
        public Enemy CurrentEnemy;
        public List<FoundItem> FoundItems = new List<FoundItem>();
        public List<ChoiceOption> Choice = new List<ChoiceOption>();
        // ステージイベント
        public int StageEventsIdx = -1;
        public List<string> ActiveEvents = new List<string>();
        public HashSet<string> OnceEvents = new HashSet<string>();
        public int StallPhases;
        public bool PrisonLocked;
        public ForcedEncounter Forced;
        public double NextEncounterBonus;
        public BossFight Boss;
        public int TrapArmedStage = -1;
        public DeathCause Death = DeathCause.None;
        public string KillerType;
        public List<LogEntry> Log = new List<LogEntry>();
        public int NextInstanceId = 1;

        public int StageIndex => System.Math.Min((Phase - 1) / 10, 9);
        public bool Has(string id) => Bag.Any(i => i.Id == id);
        public int AmmoCount => Bag.Where(i => i.Id == "ammo").Sum(i => i.Count);
    }
}
