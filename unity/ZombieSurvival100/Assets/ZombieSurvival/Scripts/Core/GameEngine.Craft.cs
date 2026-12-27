// 作業台（合成・分解・修理・強化）、依頼、新しいアイテム（火炎瓶・瓶・スタンガン・防弾装備・懐中電灯のバッテリー）
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieSurvival.Core
{
    public class Recipe { public string Id, Result; public Dictionary<string, int> Inputs; public string Tool; public string Note; }
    public class Upgrade { public string Item; public int ToLevel, Scrap; public string Effect; }

    public class Quest
    {
        public string Id, Title, Kind, Target; public int Need, Progress;
        public string RewardItem; public int RewardGold;
        public int StartHp;
        public bool Done => Progress >= Need;
        public string RewardText(GameData d) => RewardItem != null ? $"「{d.Items[RewardItem].Name}」" + (RewardGold > 0 ? $"＋{RewardGold}G" : "") : $"{RewardGold}G";
    }

    public partial class GameEngine
    {
        // ===== 作業台のレシピ（道具：ライターは使っても無くならない） =====
        public static readonly List<Recipe> Recipes = new List<Recipe>
        {
            new Recipe { Id = "molotov", Result = "molotov", Inputs = new Dictionary<string, int> { { "bottle", 1 }, { "cloth", 1 } }, Tool = "lighter" },
            new Recipe { Id = "cooked_meat", Result = "cooked_meat", Inputs = new Dictionary<string, int> { { "raw_meat", 1 } }, Tool = "lighter" },
            new Recipe { Id = "bandage", Result = "bandage", Inputs = new Dictionary<string, int> { { "cloth", 2 } } },
            new Recipe { Id = "medkit", Result = "medkit", Inputs = new Dictionary<string, int> { { "bandage", 1 }, { "antibiotics", 2 } } },
            new Recipe { Id = "armor", Result = "armor", Inputs = new Dictionary<string, int> { { "scrap", 5 } } },
            new Recipe { Id = "bear_trap", Result = "bear_trap", Inputs = new Dictionary<string, int> { { "scrap", 3 } } },
        };
        // 分解でもらえる物
        public static readonly Dictionary<string, KeyValuePair<string, int>> Dismantle = new Dictionary<string, KeyValuePair<string, int>>
        {
            { "handgun", new KeyValuePair<string, int>("scrap", 3) }, { "shotgun", new KeyValuePair<string, int>("scrap", 5) },
            { "bear_trap", new KeyValuePair<string, int>("scrap", 2) }, { "flashlight", new KeyValuePair<string, int>("scrap", 2) },
            { "lighter", new KeyValuePair<string, int>("scrap", 1) }, { "camera", new KeyValuePair<string, int>("scrap", 2) },
            { "bandage", new KeyValuePair<string, int>("cloth", 2) },
        };
        public static readonly List<Upgrade> Upgrades = new List<Upgrade>
        {
            new Upgrade { Item = "handgun", ToLevel = 2, Scrap = 3, Effect = "手ぶれが小さく・照準がゆっくりに" },
            new Upgrade { Item = "handgun", ToLevel = 3, Scrap = 5, Effect = "手ぶれがさらに小さく・照準がもっとゆっくりに" },
            new Upgrade { Item = "shotgun", ToLevel = 2, Scrap = 5, Effect = "手ぶれが小さく・照準がゆっくりに" },
            new Upgrade { Item = "shotgun", ToLevel = 3, Scrap = 7, Effect = "手ぶれがさらに小さく・照準がもっとゆっくりに" },
            new Upgrade { Item = "armor", ToLevel = 2, Scrap = 3, Effect = "受けるダメージ -10" },
            new Upgrade { Item = "armor", ToLevel = 3, Scrap = 5, Effect = "受けるダメージ -15" },
        };
        public const int BatteryPerRepair = 10;   // 修理1回で車のバッテリーを10%使う

        // カバンとストレージにある数（作業台ではどちらの物も使える）
        IEnumerable<InvItem> AllItems => S.Bag.Concat(S.Storage);
        public int Have(string id) => AllItems.Where(i => i.Id == id).Sum(i => Data.Items[id].Stackable ? i.Count : 1);
        bool Take(string id, int n)
        {
            if (Have(id) < n) return false;
            foreach (var list in new[] { S.Bag, S.Storage })
                foreach (var it in list.Where(i => i.Id == id).OrderBy(i => i.Count).ToList())
                {
                    if (n <= 0) break;
                    if (Data.Items[id].Stackable) { int t = Math.Min(n, it.Count); it.Count -= t; n -= t; if (it.Count <= 0) list.Remove(it); }
                    else { list.Remove(it); n--; }
                }
            return true;
        }
        // 作った物はカバンへ。入らなければストレージへ
        bool Give(string id, int count = -1)
        {
            if (AddItem(id, count)) return true;
            var d = Data.Items[id];
            if (count < 0) count = d.Count;
            if (d.Stackable)
            {
                foreach (var st in S.Storage.Where(i => i.Id == id)) { int m = Math.Min(d.MaxCount - st.Count, count); st.Count += m; count -= m; }
                while (count > 0)
                {
                    if (!FindSpotIn(true, d.W, d.H, out int x, out int y, out int w, out int h)) return false;
                    int put = Math.Min(d.MaxCount, count);
                    S.Storage.Add(NewItem(id, x, y, w, h, put)); count -= put;
                }
                return true;
            }
            if (!FindSpotIn(true, d.W, d.H, out int fx, out int fy, out int fw, out int fh)) return false;
            S.Storage.Add(NewItem(id, fx, fy, fw, fh, 1));
            Log($"カバンに空きがないので「{d.Name}」はストレージに入れた。" + (id == "armor" || id == "lighter" ? "（カバンに入れないと効果がない）" : ""), LogKind.Warning);
            return true;
        }
        InvItem NewItem(string id, int x, int y, int w, int h, int count)
        {
            var d = Data.Items[id];
            return new InvItem { InstanceId = S.NextInstanceId++, Id = id, X = x, Y = y, W = w, H = h, Count = count, Uses = d.Uses, Charge = d.Charge };
        }
        bool RoomFor(string id) => FindSpotIn(false, Data.Items[id].W, Data.Items[id].H, out _, out _, out _, out _) || FindSpotIn(true, Data.Items[id].W, Data.Items[id].H, out _, out _, out _, out _) || (Data.Items[id].Stackable && AllItems.Any(i => i.Id == id && i.Count < Data.Items[id].MaxCount));

        // ----- 合成 -----
        public bool CanCraft(Recipe r) => S.Status == Status.Shelter && r.Inputs.All(kv => Have(kv.Key) >= kv.Value) && (r.Tool == null || Have(r.Tool) > 0);
        public bool Craft(Recipe r)
        {
            if (!CanCraft(r)) return false;
            foreach (var kv in r.Inputs) Take(kv.Key, kv.Value);
            if (!Give(r.Result)) { foreach (var kv in r.Inputs) Give(kv.Key, kv.Value); Log("カバンにもストレージにも空きがない！", LogKind.Danger); return false; }
            Log($"🔨 作業台で「{Data.Items[r.Result].Name}」を作った！", LogKind.Success);
            return true;
        }
        // ----- 分解 -----
        public bool CanDismantle(InvItem it) => S.Status == Status.Shelter && it != null && Dismantle.ContainsKey(it.Id);
        public bool DismantleItem(InvItem it)
        {
            if (!CanDismantle(it)) return false;
            var got = Dismantle[it.Id];
            int n = got.Value + (it.Level > 1 ? Upgrades.Where(u => u.Item == it.Id && u.ToLevel <= it.Level).Sum(u => u.Scrap) / 2 : 0);   // 強化した分も半分戻る
            if (!(S.Bag.Remove(it) || S.Storage.Remove(it))) return false;
            if (!Give(got.Key, n)) { (S.Bag.Contains(it) ? S.Bag : S.Storage).Add(it); Log("分解した物を置く空きがない！", LogKind.Danger); return false; }
            Log($"🔧 「{Data.Items[it.Id].Name}」を分解して「{Data.Items[got.Key].Name}」×{n} を手に入れた。", LogKind.Success);
            return true;
        }
        // ----- 修理（車のバッテリーを使う） -----
        public InvItem CarBattery => AllItems.Where(i => i.Id == "car_battery" && i.Charge >= BatteryPerRepair).OrderBy(i => i.Charge).FirstOrDefault();
        public bool CanRepair(InvItem it) => S.Status == Status.Shelter && it != null && CarBattery != null &&
            ((it.Id == "stun_gun" && it.Uses < Data.Items["stun_gun"].Uses) || (it.Id == "flashlight" && it.Charge < 100));
        public bool Repair(InvItem it)
        {
            if (!CanRepair(it)) return false;
            var bat = CarBattery; bat.Charge -= BatteryPerRepair;
            if (it.Id == "stun_gun") { it.Uses++; Log($"⚡ 車のバッテリーでスタンガンを充電した（残り{it.Uses}回・バッテリー{bat.Charge}%）。", LogKind.Success); }
            else { it.Charge = Math.Min(100, it.Charge + 10); Log($"🔦 車のバッテリーで懐中電灯を充電した（{it.Charge}%・車のバッテリー{bat.Charge}%）。", LogKind.Success); }
            return true;
        }
        // ----- 強化（鉄屑を使う） -----
        public Upgrade NextUpgrade(InvItem it) => it == null ? null : Upgrades.FirstOrDefault(u => u.Item == it.Id && u.ToLevel == it.Level + 1);
        public bool CanUpgrade(InvItem it) { var u = NextUpgrade(it); return S.Status == Status.Shelter && u != null && Have("scrap") >= u.Scrap; }
        public bool UpgradeItem(InvItem it)
        {
            if (!CanUpgrade(it)) return false;
            var u = NextUpgrade(it); Take("scrap", u.Scrap); it.Level = u.ToLevel;
            Log($"⬆ 「{Data.Items[it.Id].Name}」を LV{u.ToLevel} に強化した！（{u.Effect}）", LogKind.Success);
            return true;
        }

        // ===== 武器のレベル・防弾装備・懐中電灯 =====
        public int LevelOf(string id) => S.Bag.Where(i => i.Id == id).Select(i => i.Level).DefaultIfEmpty(0).Max();
        static readonly double[] LevelSpeed = { 1, 1, 0.8, 0.65 }, LevelSteady = { 1, 1, 0.7, 0.45 };
        // 体の調子が悪いと手がふるえる：HPが低い・空腹・汚染が進んでいるほど、照準がぶれて速くなる
        public double StatusShake => 1 + (S.Hp < 30 ? 0.5 : S.Hp < 50 ? 0.2 : 0) + (S.Hunger <= 20 ? 0.35 : 0) + (S.Infection >= 70 ? 0.35 : 0);
        public string ShakeReason => string.Join("・", new[] { S.Hp < 50 ? "HPが低い" : null, S.Hunger <= 20 ? "空腹" : null, S.Infection >= 70 ? "汚染" : null }.Where(x => x != null));
        public double AimSpeedFor(string weapon) => AimSpeed * LevelSpeed[Math.Max(1, Math.Min(3, LevelOf(weapon)))] * (1 + (StatusShake - 1) * 0.5);
        public double AimSteadyFor(string weapon) => LevelSteady[Math.Max(1, Math.Min(3, LevelOf(weapon)))] * StatusShake;   // 小さいほど手ぶれが小さい
        public double AimNearHeadFor(string weapon) => Math.Max(0.15, 1 - (1 - Data.AimNearHead) * AimSteadyFor(weapon));
        public int ArmorBlock => new[] { 0, 5, 10, 15 }[Math.Min(3, LevelOf("armor"))];
        public int DamageTaken(int dmg) => dmg <= 0 ? 0 : Math.Max(1, dmg - ArmorBlock);
        public InvItem Flashlight => S.Bag.FirstOrDefault(i => i.Id == "flashlight" && i.Held);
        public bool FlashlightOn => Flashlight != null && Flashlight.Charge > 0;
        public bool BlackoutProtected => FlashlightOn || S.Has("lighter");
        public bool ToggleFlashlight(InvItem it)
        {
            if (it == null || it.Id != "flashlight" || !S.Bag.Contains(it)) return false;
            if (!it.Held) { foreach (var f in S.Bag.Where(i => i.Id == "flashlight")) f.Held = false; it.Held = true; }
            else it.Held = false;
            Log(it.Held ? (it.Charge > 0 ? $"🔦 懐中電灯を手に持って点けた（バッテリー{it.Charge}%・1フェーズごとに-10%）。" : "🔦 懐中電灯を持ったが、バッテリーが空だ…") : "🔦 懐中電灯をしまった。");
            return true;
        }
        void DrainFlashlight()
        {
            var f = Flashlight; if (f == null || f.Charge <= 0) return;
            f.Charge = Math.Max(0, f.Charge - 10);
            if (f.Charge == 0) Log("🔦 懐中電灯のバッテリーが切れた！（作業台で車のバッテリーを使って充電できる）", LogKind.Warning);
        }

        // ===== 戦闘で使う新しいアイテム =====
        public bool CanThrowBottle => S.Status == Status.Encounter && S.Has("bottle") && S.FleeBonus <= 0;
        public void ThrowBottle()
        {
            if (!CanThrowBottle) return;
            RemoveOne("bottle"); S.FleeBonus = 0.2;
            Log("🍾 瓶を遠くに投げた！割れる音にゾンビが気を取られた（このターン回避率+20%）。", LogKind.Success);
        }
        public void UseStunGun()
        {
            var st = S.Bag.FirstOrDefault(i => i.Id == "stun_gun" && i.Uses > 0);
            if (st == null) return;
            if (S.Status == Status.Encounter)
            {
                st.Uses--;
                Log($"⚡ スタンガンを押し当てた！ゾンビがしびれている間に100%逃げ切った（残り{st.Uses}回）。", LogKind.Success);
                FleeBonusClear(); AdvancePhase(); CheckGameOver();
            }
            else if (S.Status == Status.Boss) BossEvade("stun_gun");
        }
        public bool HasStunCharge => S.Bag.Any(i => i.Id == "stun_gun" && i.Uses > 0);
        void FleeBonusClear() => S.FleeBonus = 0;

        // ===== 警備員ゾンビ：防弾装備を落とす =====
        void OnEnemyKilled(Enemy e)
        {
            if (S.Quest != null && !S.Quest.Done && S.Quest.Kind == "kill" && (S.Quest.Target == null || S.Quest.Target == e.Type))
            {
                S.Quest.Progress++;
                if (S.Quest.Done) Log($"📌 依頼「{S.Quest.Title}」を達成した！セーフルームの掲示板で報酬を受け取ろう。", LogKind.Success);
            }
            if (e.Type == "guard" && Rand() < Data.GuardArmorDrop)
                S.PendingDrop = "armor";
        }

        // ===== 依頼 =====
        public void RollQuests()
        {
            S.QuestOffers.Clear();
            int next = Math.Min(S.Phase / 10, Data.Stages.Count - 1);
            string nextName = Data.Stages[next].Name;
            var pool = new List<Quest>
            {
                new Quest { Id = "kill", Title = $"ゾンビを{(next < 5 ? 3 : 4)}体倒す", Kind = "kill", Need = next < 5 ? 3 : 4, RewardItem = "molotov" },
                new Quest { Id = "deliver_cloth", Title = "布を3枚届ける", Kind = "deliver", Target = "cloth", Need = 3, RewardItem = "bandage", RewardGold = 10 },
                new Quest { Id = "deliver_scrap", Title = "鉄屑を4個届ける", Kind = "deliver", Target = "scrap", Need = 4, RewardItem = "stun_gun" },
                new Quest { Id = "deliver_food", Title = "缶詰を2個届ける", Kind = "deliver", Target = "canned_food", Need = 2, RewardItem = "molotov", RewardGold = 5 },
                new Quest { Id = "hp", Title = "HP60以上で次のセーフルームに着く", Kind = "hp", Need = 1, RewardItem = "medkit" },
                new Quest { Id = "brute", Title = "ブルートを1体倒す", Kind = "kill", Target = "brute", Need = 1, RewardItem = "stun_gun" },
            };
            if (nextName == "モール" || nextName == "空港") pool.Add(new Quest { Id = "guard", Title = "警備員ゾンビを1体倒す", Kind = "kill", Target = "guard", Need = 1, RewardItem = "stun_gun", RewardGold = 10 });
            if (S.Quest != null) pool.RemoveAll(q => q.Id == S.Quest.Id);
            foreach (var q in pool.OrderBy(_ => rng.Next()).Take(2)) S.QuestOffers.Add(q);
        }
        public bool AcceptQuest(Quest q)
        {
            if (S.Status != Status.Shelter || !S.QuestOffers.Contains(q) || (S.Quest != null && !S.Quest.Done)) return false;
            S.QuestOffers.Remove(q); S.Quest = q; q.Progress = 0;
            Log($"📌 依頼「{q.Title}」を受けた。報酬：{q.RewardText(Data)}", LogKind.Success);
            return true;
        }
        public void AbandonQuest() { if (S.Quest != null) { Log($"📌 依頼「{S.Quest.Title}」をあきらめた。"); S.Quest = null; } }
        // 届ける依頼：今届けられるか
        public bool CanDeliver => S.Status == Status.Shelter && S.Quest != null && S.Quest.Kind == "deliver" && !S.Quest.Done && Have(S.Quest.Target) >= S.Quest.Need;
        public void Deliver()
        {
            if (!CanDeliver) return;
            Take(S.Quest.Target, S.Quest.Need); S.Quest.Progress = S.Quest.Need;
            Log($"📌 「{Data.Items[S.Quest.Target].Name}」×{S.Quest.Need} を届けた！", LogKind.Success);
        }
        public bool ClaimQuest()
        {
            var q = S.Quest;
            if (S.Status != Status.Shelter || q == null || !q.Done) return false;
            if (q.RewardItem != null && !Give(q.RewardItem)) { Log("報酬を入れる空きがない！カバンかストレージを空けよう。", LogKind.Danger); return false; }
            S.Gold += q.RewardGold;
            Log($"🎁 依頼「{q.Title}」の報酬 {q.RewardText(Data)} を受け取った！", LogKind.Success);
            S.Quest = null;
            return true;
        }
        void QuestOnShelter()
        {
            if (S.Quest != null && S.Quest.Kind == "hp" && !S.Quest.Done && S.Hp >= 60) { S.Quest.Progress = 1; Log($"📌 依頼「{S.Quest.Title}」を達成した！", LogKind.Success); }
            RollQuests();
        }
    }
}
