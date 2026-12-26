// ゲームのルール。画面（Unity）からはこのクラスの関数を呼ぶだけで、ゲームが進む
// ブラウザ版（index.html）のルールをそのまま移したもの
// まだ移していないもの：ステージのイベント・ハプニング（今は「何も起こらない」として扱う）
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieSurvival.Core
{
    // 画面に「何か起きた」と伝えるための合図（音やエフェクトを出す）
    public enum GameFx { Alarm, EnemyHit, EnemyKilled, PlayerHurt, Heal, Item, Shelter, BossIntro, BossKilled, Death, Clear, Shoot }

    public partial class GameEngine
    {
        public readonly GameData Data;
        public GameState S { get; private set; } = new GameState();
        public event Action<GameFx> Fx;
        // ハプニングごとの専用演出の合図（"explosion" "chem" "trap" など。画面側が絵を出す）
        public event Action<string> Cue;
        void CueFx(string kind) => Cue?.Invoke(kind);
        public event Action<LogEntry> Logged;
        readonly Random rng;
        public List<string> ShopStock = new List<string>();
        public HashSet<string> ShopSold = new HashSet<string>();

        public GameEngine(GameData data, int? seed = null)
        {
            Data = data;
            rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        double Rand() => rng.NextDouble();
        void Log(string text, LogKind kind = LogKind.Normal)
        {
            var e = new LogEntry { Text = text, Kind = kind };
            S.Log.Add(e);
            Logged?.Invoke(e);
        }
        void Emit(GameFx fx) => Fx?.Invoke(fx);
        StageDef Stage => Data.Stages[S.StageIndex];

        // ===== 開始 =====
        public void StartGame(string classId)
        {
            S = new GameState { Class = Data.Class(classId), Status = Status.Explore };
            S.Cols = S.Class.Cols; S.Rows = S.Class.Rows;
            foreach (var id in S.Class.Items) AddItem(id);
            Log($"【ゲーム開始】 職業: {S.Class.Name} で出撃した。100フェーズの生還を目指せ！", LogKind.Success);
        }

        // ===== 計算 =====
        public double Evasion
        {
            get
            {
                double e = 0.5;
                if (S.Has("car_battery")) e -= 0.1;
                if (FlashlightOn) e += 0.1;   // 懐中電灯は手に持って点けている時だけ
                if (S.Has("running_shoes")) e += 0.1;
                e += Mods().Eva;
                return Math.Max(0, Math.Min(1, e));
            }
        }
        public double EncounterRate
        {
            get
            {
                double e = Stage.Encounter;
                if (S.Has("raw_meat")) e += 0.15;
                e += Mods().Enc + S.NextEncounterBonus;
                return Math.Max(0, Math.Min(1, e));
            }
        }
        public bool TrapArmed => S.TrapArmedStage == S.StageIndex;
        public double FleeChance
        {
            get
            {
                if (TrapArmed) return 1;
                var z = S.CurrentEnemy != null ? S.CurrentEnemy.Def : Data.Zombies["normal"];
                return Math.Max(0.1, Math.Min(1, Evasion - z.EvaPenalty + S.FleeBonus));
            }
        }
        // 照準が1秒に動く距離（480×320の画面で）。先のステージ・速い敵ほど速い
        public double AimSpeed
        {
            get
            {
                string type = S.Status == Status.Boss ? "boss" : S.CurrentEnemy?.Type;
                double extra = type != null && Data.AimSpeed.TryGetValue(type, out var v) ? v : 0;
                return Data.AimSpeed["base"] + S.StageIndex * Data.AimSpeed["perStage"] + extra;
            }
        }

        void Clamp()
        {
            S.Hp = Math.Max(0, Math.Min(S.MaxHp, S.Hp));
            S.Hunger = Math.Max(0, Math.Min(S.MaxHunger, S.Hunger));
            S.Infection = Math.Max(0, Math.Min(100, S.Infection));
        }

        // ===== 探索：次のフェーズへ =====
        public void NextPhase()
        {
            if (S.Status != Status.Explore) return;
            S.Hunger -= 5;
            AutoEat();
            if (S.Hunger <= 0) { S.Hunger = 0; Log("【餓死】 空腹度が0になった…！", LogKind.Danger); CheckGameOver(); return; }

            if (Stage.InfectPerTurn > 0)
            {
                if (!S.Has("gas_mask")) { S.Infection = Math.Min(100, S.Infection + (int)Stage.InfectPerTurn); Log($"【有毒環境】 汚染度が+{Stage.InfectPerTurn}%上昇。", LogKind.Warning); }
                else Log("【ガスマスク】 空気の汚染を防御！", LogKind.Success);
            }
            int envInfect = Mods().Infect;
            if (envInfect > 0) { S.Infection += envInfect; Log($"【汚染環境】 イベントの影響で汚染度が+{envInfect}%上昇。", LogKind.Danger); }
            AutoCure();
            if (S.Infection >= 100) { CheckGameOver(); return; }

            double enc = EncounterRate;
            S.NextEncounterBonus = 0; // 「次のフェーズだけ」の補正はここで使い切る

            if (S.Phase == 100) { StartBoss(); return; }

            // 前のフェーズのハプニングで確定した遭遇（防犯アラーム・金属探知機・タイタン）
            if (S.Forced != null)
            {
                var f = S.Forced; S.Forced = null;
                if (f.Type != "titan" || f.StageIdx == S.StageIndex) { StartEncounter(f.Type, f.Reason); CheckGameOver(); return; }
            }

            double roll = Rand();
            if (roll < enc) StartEncounter();
            else if (roll < enc + Stage.Item) FindItems();
            else if (roll < enc + Stage.Item + Stage.Happening) TriggerStageHappening();
            else if (roll < enc + Stage.Item + Stage.Happening + Stage.Event) TriggerAreaEvent();
            else
            {
                Log($"【フェーズ {S.Phase}】 静寂が包む。何も起こらなかった。");
                AdvancePhase();
            }
            CheckGameOver();
        }

        void AdvancePhase()
        {
            if (IsLockedDown)
            {
                Log("🔒 独房のロックダウン中…フェーズが進まない。看守の鍵を見つけて使おう。", LogKind.Warning);
                S.Status = Status.Explore; return;
            }
            if (S.StallPhases > 0)
            {
                S.StallPhases--;
                Log($"🔒 閉じ込められている…このフェーズはカウントされない (残り{S.StallPhases}フェーズ)", LogKind.Warning);
                S.Status = Status.Explore; return;
            }
            S.Phase++;
            DrainFlashlight();
            if (S.Phase > 100) return;
            if ((S.Phase - 1) % 10 == 0 && S.Phase > 1) EnterShelter();
            else S.Status = Status.Explore;
        }

        // ===== 遭遇・戦闘 =====
        public void StartEncounter(string forcedType = null, string reason = null)
        {
            S.Status = Status.Encounter;
            var mods = Mods();
            string type = forcedType;
            if (type == null)
            {
                double special = S.Phase / 100.0 * 0.60 + mods.SpecialBonus;
                if (mods.RunnerRate > 0 && Rand() < mods.RunnerRate) type = "runner";
                else if (Rand() < special)
                {
                    if (Rand() < Math.Min(1, 0.2 * mods.HordeMult)) type = "horde";
                    else { var others = new[] { "runner", "spreader", "brute", "mutant" }; type = others[rng.Next(others.Length)]; }
                }
                else type = "normal";
            }
            if (forcedType == null && type == "normal" && (Stage.Name == "モール" || Stage.Name == "空港") && Rand() < 0.3) type = "guard";   // 警備員ゾンビ
            var def = Data.Zombies[type];
            S.CurrentEnemy = new Enemy { Def = def, Hp = def.Hp }; S.FleeBonus = 0;
            string hint = def.ImmuneTo.Count > 0 ? "(銃が効かない！ロケットランチャー以外では倒せない)" : KillHint(def);
            Log($"{(reason != null ? reason + " " : $"【フェーズ {S.Phase}】 ")}{def.Name}と遭遇！ {hint}", LogKind.Danger);
            if (TrapArmed) Log("🪤 設置したトラバサミがある！今なら確実に逃げられる。", LogKind.Success);
            Emit(GameFx.Alarm);
        }

        public bool CanUseWeapon(string weaponId)
        {
            if (!Data.Weapons.TryGetValue(weaponId, out var w) || !(w.Innate || S.Has(weaponId))) return false;
            if (w.UsesAmmo && S.AmmoCount <= 0) return false;
            if (S.Status == Status.Encounter && S.CurrentEnemy.Def.ImmuneTo.Contains(weaponId)) return false;
            return true;
        }
        public bool NeedsAim(string weaponId) => weaponId != "rocket_launcher" && weaponId != "molotov" && !(Data.Weapons.TryGetValue(weaponId, out var w) && w.Melee); // ロケランは爆発、バール・素手は殴るので狙わない

        static string ZoneKey(AimZone z) => z == AimZone.Crit ? "crit" : z == AimZone.Head ? "head" : z == AimZone.Miss ? "miss" : "body";
        static string ZonePrefix(AimZone z) => z == AimZone.Crit ? "🎯 ど真ん中ヘッドショット！ " : z == AimZone.Head ? "🎯 ヘッドショット！ " : "";

        // ===== 倒すのに必要な発数 =====
        // 敵の体力は24。頭／体に当てると「24 ÷ 必要な発数」ずつ減る（24 は 1,2,3,4,8 で割り切れる）
        public int[] KillsFor(ZombieDef d, string weaponId) => d.Kills.TryGetValue(weaponId, out var k) ? k : new[] { 1, 1 };
        public int HitDamage(ZombieDef d, string weaponId, AimZone zone)
        {
            if (zone == AimZone.Miss) return 0;
            if (weaponId == "rocket_launcher") return 999;
            if (weaponId == "molotov") return d.Id == "titan" ? HitDamage(d, "shotgun", AimZone.Body) : 999;   // 火炎瓶：大群も焼ける。タイタンにはショットガン1発分
            var k = KillsFor(d, weaponId);
            int head = d.Hp / Math.Max(1, k[0]), body = d.Hp / Math.Max(1, k[1]);
            return zone == AimZone.Crit ? head * 2 : zone == AimZone.Head ? head : body;   // ど真ん中は頭2発分
        }
        public int ShotsLeft(string weaponId, AimZone zone = AimZone.Body)
        {
            var e = S.CurrentEnemy; if (e == null || weaponId == null) return 0;
            int dmg = HitDamage(e.Def, weaponId, zone);
            return dmg <= 0 ? 0 : (e.Hp + dmg - 1) / dmg;
        }
        string KillHint(ZombieDef d)
        {
            var h = KillsFor(d, "handgun"); var s = KillsFor(d, "shotgun");
            if (h[0] == 1 && h[1] == 1 && s[0] == 1 && s[1] == 1) return "";
            return $"(ハンドガン {KillText(h)} / ショットガン {KillText(s)} / ロケラン 1発 / バール {KillsFor(d, "crowbar")[1]}回 / 素手 {KillsFor(d, "fist")[1]}回)";
        }
        static string KillText(int[] k) => k[0] == k[1] ? $"{k[0]}発" : $"頭{k[0]}発・体{k[1]}発";

        int Hit(Enemy e) => DamageTaken(e.Def.Dmg);   // 防弾装備で減らした後のダメージ
        void EnemyCounterAttack(Enemy e)
        {
            S.Hp -= Hit(e);
            if (e.Def.InfPenalty > 0) S.Infection += e.Def.InfPenalty;
            Emit(GameFx.PlayerHurt);
        }

        public void Fight(string weaponId, AimZone zone = AimZone.Body)
        {
            if (S.Status != Status.Encounter) return;
            var e = S.CurrentEnemy;
            if (!CanUseWeapon(weaponId)) return;
            var w = Data.Weapons[weaponId];
            if (w.UsesAmmo) ConsumeAmmo();
            if (w.SingleUse) RemoveOne(weaponId);
            if (!w.Melee) Emit(GameFx.Shoot);

            if (zone == AimZone.Miss)
            {
                EnemyCounterAttack(e);
                Log($"外れた！{e.Def.Name}の反撃で {Hit(e)} ダメージ！", LogKind.Danger);
                CheckGameOver(); return;
            }
            e.Hp -= HitDamage(e.Def, weaponId, zone);
            if (e.Hp <= 0)
            {
                S.Gold += e.Def.Reward;
                Log($"{ZonePrefix(zone)}{w.Name}で{(w.Melee ? "殴り倒した" : "撃破")}！{e.Def.Name}を倒した！ 💰+{e.Def.Reward}G" + (w.SingleUse ? $" ({w.Name}は使い切った)" : ""), LogKind.Success);
                Emit(GameFx.EnemyKilled);
                if (e.Def.DeathGas > 0)
                {
                    if (S.Has("gas_mask")) Log("☣️ 死骸から有毒ガスが噴き出した！…が、ガスマスクで防いだ！", LogKind.Success);
                    else { S.Infection += e.Def.DeathGas; Log($"☣️ 死骸から有毒ガスが噴き出した！汚染度が{e.Def.DeathGas}%上昇！", LogKind.Danger); }
                }
                AutoCure();
                OnEnemyKilled(e); S.FleeBonus = 0;
                if (S.PendingDrop != null && S.Hp > 0) { var drop = S.PendingDrop; S.PendingDrop = null; OfferItems(new[] { F(drop) }, $"{e.Def.Name}が{Data.Items[drop].Name}を身につけていた！"); }
                else AdvancePhase();
            }
            else
            {
                Emit(GameFx.EnemyHit);
                EnemyCounterAttack(e);
                string left = w.Melee ? $"{w.Name}であと{ShotsLeft(weaponId)}回" : $"{w.Name}であと体{ShotsLeft(weaponId)}発・頭{ShotsLeft(weaponId, AimZone.Head)}発";
                Log($"{ZonePrefix(zone)}{(w.Melee ? "殴った" : "命中")}！だが{e.Def.Name}はまだ倒れない（{left}）。反撃を受け {Hit(e)} ダメージ！", LogKind.Danger);
            }
            CheckGameOver();
        }

        public void Flee()
        {
            if (S.Status != Status.Encounter) return;
            var e = S.CurrentEnemy;
            double chance = FleeChance;
            if (TrapArmed) { S.TrapArmedStage = -1; Log($"🪤 {e.Def.Name}がトラバサミに足を取られた！", LogKind.Success); }
            S.Hunger -= 5;
            AutoEat();
            S.FleeBonus = 0;   // 瓶の効果はこのターンだけ
            if (Rand() < chance) { Log($"{e.Def.Name}から無事に逃走に成功した！", LogKind.Success); AdvancePhase(); }
            else
            {
                EnemyCounterAttack(e);
                Log($"逃走失敗！背後から攻撃され {Hit(e)} ダメージ！ {e.Def.Name}が再び迫ってくる…！", LogKind.Danger);
            }
            CheckGameOver();
        }

        public void UseFlare()
        {
            if (S.Status != Status.Encounter || !S.Has("flare")) return;
            RemoveOne("flare"); S.FleeBonus = 0;
            Log("発煙筒を投擲！煙に紛れて100%安全に逃走した！", LogKind.Success);
            AdvancePhase(); CheckGameOver();
        }

        public void UseExtinguisher()
        {
            var ext = S.Bag.FirstOrDefault(i => i.Id == "extinguisher");
            if (ext == null) return;
            if (S.Status == Status.Encounter)
            {
                ext.Uses--;
                Log("🧯 消火器を噴射！白煙に紛れて100%安全に逃げ切った！", LogKind.Success);
                if (ext.Uses <= 0) { S.Bag.Remove(ext); Log("🧯 消火器が空になった。"); }
                AdvancePhase(); CheckGameOver();
            }
            else if (S.Status == Status.Boss) BossEvade("extinguisher");
        }

        // ===== アイテム発見 =====
        // allowEventOnly: 金庫の中身など、普段は落ちていない武器も出る
        string PickRandomItem(bool allowEventOnly = false)
        {
            if (Stage.FoodRate > 0 && Rand() < Stage.FoodRate) return GameData.FoodIds[rng.Next(GameData.FoodIds.Length)];
            var keys = Data.ItemOrder.Where(k => !Data.Items[k].NoRandomDrop && (allowEventOnly || !Data.Items[k].EventOnly)).ToList();
            double total = keys.Sum(k => Data.Items[k].Weight), r = Rand() * total;
            foreach (var k in keys) { r -= Data.Items[k].Weight; if (r < 0) return k; }
            return keys[keys.Count - 1];
        }

        void FindItems()
        {
            int n = S.StageIndex == 2 ? 2 : S.StageIndex == 5 ? 2 + rng.Next(2) : 1;
            S.FoundItems = Enumerable.Range(0, n).Select(_ => new FoundItem { Id = PickRandomItem() }).ToList();
            S.Status = Status.ItemFound;
            Log($"【フェーズ {S.Phase}】 物資を発見した！ ({string.Join(", ", S.FoundItems.Select(f => Data.Items[f.Id].Name))})", LogKind.Warning);
            Emit(GameFx.Item);
        }

        // 見つけた物の1つ目を拾う（入らなければ false）。全部拾い終えたら先へ進む
        public bool TakeFoundItem()
        {
            if (S.Status != Status.ItemFound || S.FoundItems.Count == 0) return false;
            string id = S.FoundItems[0].Id;
            if (!AddItem(id, S.FoundItems[0].Count))
            {
                var d = Data.Items[id];
                Log($"カバンに「{d.Name}」({d.W}×{d.H})を入れる空きがない！アイテムを整理・破棄・回転してから拾おう。", LogKind.Danger);
                return false;
            }
            Log($"「{Data.Items[id].Name}」をカバンに収納した。", LogKind.Success);
            S.FoundItems.RemoveAt(0);
            if (S.FoundItems.Count == 0) AdvancePhase();
            return true;
        }
        // 見つけた物の1つ目だけ捨てて、次へ（全部終わったら先へ進む）
        public void DiscardFoundItem()
        {
            if (S.Status != Status.ItemFound || S.FoundItems.Count == 0) return;
            Log($"「{Data.Items[S.FoundItems[0].Id].Name}」は置いていった。");
            S.FoundItems.RemoveAt(0);
            if (S.FoundItems.Count == 0) AdvancePhase();
        }
        // 見つけた物の1つ目を、カバンに入れずにその場で使う（食料・回復・抗生剤）
        static readonly HashSet<string> UseNowIds = new HashSet<string> { "bandage", "medkit", "antibiotics", "canned_food", "dog_food", "raw_meat", "cooked_meat" };
        public bool CanUseFoundNow => S.Status == Status.ItemFound && S.FoundItems.Count > 0 && UseNowIds.Contains(S.FoundItems[0].Id);
        public bool IsDeadlyToUseFound => CanUseFoundNow && S.FoundItems[0].Id == "raw_meat" && S.Hp - 30 <= 0;
        public void UseFoundItem()
        {
            if (!CanUseFoundNow) return;
            var it = new InvItem { Id = S.FoundItems[0].Id, Count = 1, W = 1, H = 1 };
            S.Bag.Add(it);        // 使う処理はカバンの中の物が相手なので、いったん入れてすぐ使う
            UseItem(it);
            S.Bag.Remove(it);
            S.FoundItems.RemoveAt(0);
            if (S.Status != Status.ItemFound) return;   // 生肉で倒れた等
            if (S.FoundItems.Count == 0) AdvancePhase();
        }
        public void SkipFoundItems()
        {
            if (S.Status != Status.ItemFound) return;
            S.FoundItems.Clear();
            Log("残りのアイテムを諦めて進んだ。");
            AdvancePhase();
        }

        // ===== カバン（マス目）・ストレージ =====
        public bool InStorage(InvItem it) => S.Storage.Contains(it);
        List<InvItem> ListOf(bool storage) => storage ? S.Storage : S.Bag;
        int ColsOf(bool storage) => storage ? S.StorageCols : S.Cols;
        int RowsOf(bool storage) => storage ? S.StorageRows : S.Rows;

        public bool CanPlaceIn(bool storage, int w, int h, int x, int y, InvItem ignore = null)
        {
            if (x < 0 || y < 0 || x + w > ColsOf(storage) || y + h > RowsOf(storage)) return false;
            foreach (var it in ListOf(storage))
            {
                if (it == ignore) continue;
                bool hit = !(x + w <= it.X || x >= it.X + it.W || y + h <= it.Y || y >= it.Y + it.H);
                if (hit) return false;
            }
            return true;
        }
        public bool CanPlace(int w, int h, int x, int y, InvItem ignore = null) => CanPlaceIn(false, w, h, x, y, ignore);
        bool FindSpot(int w, int h, out int fx, out int fy, out int fw, out int fh) => FindSpotIn(false, w, h, out fx, out fy, out fw, out fh);
        bool FindSpotIn(bool storage, int w, int h, out int fx, out int fy, out int fw, out int fh)
        {
            for (int r = 0; r < 2; r++)
            {
                int tw = r == 0 ? w : h, th = r == 0 ? h : w;
                for (int y = 0; y <= RowsOf(storage) - th; y++)
                    for (int x = 0; x <= ColsOf(storage) - tw; x++)
                        if (CanPlaceIn(storage, tw, th, x, y)) { fx = x; fy = y; fw = tw; fh = th; return true; }
            }
            fx = fy = fw = fh = 0;
            return false;
        }

        // アイテムをカバンに入れる。そのままの向きで入らなければ向きを変える。弾薬は12発までまとめる
        public bool AddItem(string id, int count = -1)
        {
            var d = Data.Items[id];
            if (count < 0) count = id == "ammo" ? Data.AmmoPerPickup : d.Count;
            if (d.Stackable)
            {
                int room = S.Bag.Where(i => i.Id == id).Sum(i => d.MaxCount - i.Count);
                int rest = count - Math.Min(room, count);
                // あふれる分の新しいマスが取れるかを先に確かめる
                var temp = new List<InvItem>();
                int r = rest;
                while (r > 0)
                {
                    if (!FindSpot(d.W, d.H, out int x, out int y, out int w, out int h)) { foreach (var t in temp) S.Bag.Remove(t); return false; }
                    var it = new InvItem { InstanceId = S.NextInstanceId++, Id = id, X = x, Y = y, W = w, H = h, Count = 0 };
                    S.Bag.Add(it); temp.Add(it);
                    r -= d.MaxCount;
                }
                int left = count;
                foreach (var st in S.Bag.Where(i => i.Id == id).OrderByDescending(i => i.Count))
                {
                    int put = Math.Min(d.MaxCount - st.Count, left);
                    st.Count += put; left -= put;
                    if (left <= 0) break;
                }
                return true;
            }
            if (!FindSpot(d.W, d.H, out int fx, out int fy, out int fw, out int fh)) return false;
            S.Bag.Add(new InvItem { InstanceId = S.NextInstanceId++, Id = id, X = fx, Y = fy, W = fw, H = fh, Uses = d.Uses, Charge = d.Charge });
            return true;
        }

        void RemoveOne(string id)
        {
            var it = S.Bag.FirstOrDefault(i => i.Id == id);
            if (it != null) S.Bag.Remove(it);
        }

        void ConsumeAmmo()
        {
            var st = S.Bag.Where(i => i.Id == "ammo" && i.Count > 0).OrderBy(i => i.Count).FirstOrDefault();
            if (st == null) return;
            st.Count--;
            if (st.Count <= 0) S.Bag.Remove(st);
        }

        public bool MoveItem(InvItem it, int x, int y) => PlaceItem(it, x, y, false);

        // つかんだアイテムを置く（rotated = つかんでいる間に回した）。同じ入れ物の中での移動
        public bool PlaceItem(InvItem it, int x, int y, bool rotated)
        {
            bool st = InStorage(it);
            int w = rotated ? it.H : it.W, h = rotated ? it.W : it.H;
            if (!CanPlaceIn(st, w, h, x, y, it)) return MergeInto(it, st, x, y);   // 同じ弾薬の上なら、まとめる
            it.X = x; it.Y = y; it.W = w; it.H = h; return true;
        }

        // 回転：その場で回せなければ、近くへずらして入る所を探す（テトリスの「Tスピン」のように、すき間へ回し入れる）
        static readonly int[][] Kicks = {
            new[]{0,0}, new[]{-1,0}, new[]{1,0}, new[]{0,-1}, new[]{0,1}, new[]{-1,-1}, new[]{1,-1}, new[]{-1,1}, new[]{1,1},
            new[]{-2,0}, new[]{2,0}, new[]{0,-2}, new[]{0,2}, new[]{-2,-1}, new[]{2,-1}, new[]{-2,1}, new[]{2,1}, new[]{-1,-2}, new[]{1,-2}, new[]{-1,2}, new[]{1,2} };
        public bool RotateItem(InvItem it)
        {
            bool st = InStorage(it);
            int nw = it.H, nh = it.W;
            // 真ん中を軸に回した位置から試す
            int cx = it.X + (it.W - nw) / 2, cy = it.Y + (it.H - nh) / 2;
            foreach (var bx in new[] { new[] { cx, cy }, new[] { it.X, it.Y } })
                foreach (var k in Kicks)
                {
                    int x = bx[0] + k[0], y = bx[1] + k[1];
                    if (CanPlaceIn(st, nw, nh, x, y, it)) { it.X = x; it.Y = y; it.W = nw; it.H = nh; return true; }
                }
            return false;
        }

        // ===== スタック（弾薬など）をまとめる =====
        // (x, y) のマスにある同じアイテムを探す（まだ入る余地があるもの）
        InvItem StackAt(bool storage, InvItem it, int x, int y)
        {
            var d = Data.Items[it.Id];
            if (!d.Stackable) return null;
            return ListOf(storage).FirstOrDefault(o => o != it && o.Id == it.Id && o.Count < d.MaxCount &&
                                                      x >= o.X && x < o.X + o.W && y >= o.Y && y < o.Y + o.H);
        }
        public bool CanMergeAt(bool storage, InvItem it, int x, int y) => (storage == InStorage(it) || S.Status == Status.Shelter) && StackAt(storage, it, x, y) != null;

        // it を (x, y) にある同じアイテムへ入るだけ移す。全部移ったら it は消える
        public bool MergeInto(InvItem it, bool storage, int x, int y)
        {
            if (storage != InStorage(it) && S.Status != Status.Shelter) return false;
            var target = StackAt(storage, it, x, y);
            if (target == null) return false;
            int move = Math.Min(Data.Items[it.Id].MaxCount - target.Count, it.Count);
            target.Count += move; it.Count -= move;
            if (it.Count <= 0) { S.Bag.Remove(it); S.Storage.Remove(it); }
            return true;
        }

        // 同じ入れ物の中の弾薬をできるだけまとめる（預けた・取り出した時に自動で）
        void Consolidate(bool storage)
        {
            var list = ListOf(storage);
            foreach (var id in list.Select(i => i.Id).Distinct().ToList())
            {
                var d = Data.Items[id];
                if (!d.Stackable) continue;
                var stacks = list.Where(i => i.Id == id).OrderByDescending(i => i.Count).ToList();
                for (int a = 0; a < stacks.Count; a++)
                    for (int b = stacks.Count - 1; b > a; b--)
                    {
                        if (stacks[a].Count >= d.MaxCount) break;
                        int move = Math.Min(d.MaxCount - stacks[a].Count, stacks[b].Count);
                        stacks[a].Count += move; stacks[b].Count -= move;
                    }
                list.RemoveAll(i => i.Id == id && i.Count <= 0);
            }
        }

        public void DiscardItem(InvItem it)
        {
            if (!S.Bag.Remove(it) && !S.Storage.Remove(it)) return;
            Log($"「{Data.Items[it.Id].Name}」を捨てた。", LogKind.Warning);
        }

        // カバン ⇔ ストレージ（セーフルームの中だけ）。TransferItem は空いている所へ自動で、TransferItemTo は指定したマスへ
        public bool TransferItem(InvItem it) => Transfer(it, true, 0, 0, false);
        public bool TransferItemTo(InvItem it, int x, int y, bool rotated = false) => Transfer(it, false, x, y, rotated);

        // ===== 入れ替え：A を (x,y) に置こうとして、そこに別の物 B が1つだけある時、B を A が元いた場所へ動かす =====
        // toStorage = A を置く先（カバン／ストレージ）。B は A が元いた入れ物の、A の元の位置へ（入らなければ回して試す）
        public bool CanSwapAt(InvItem a, bool toStorage, int x, int y, bool rotated) => FindSwap(a, toStorage, x, y, rotated, out _, out _);
        bool FindSwap(InvItem a, bool toStorage, int x, int y, bool rotated, out InvItem b, out bool bRot)
        {
            b = null; bRot = false;
            bool fromStorage = InStorage(a);
            if (toStorage != fromStorage && S.Status != Status.Shelter) return false;
            int w = rotated ? a.H : a.W, h = rotated ? a.W : a.H;
            if (x < 0 || y < 0 || x + w > ColsOf(toStorage) || y + h > RowsOf(toStorage)) return false;
            var hits = ListOf(toStorage).Where(o => o != a && !(x + w <= o.X || x >= o.X + o.W || y + h <= o.Y || y >= o.Y + o.H)).ToList();
            if (hits.Count != 1) return false;
            var bb = hits[0];
            foreach (bool rot in new[] { false, true })
            {
                int bw = rot ? bb.H : bb.W, bh = rot ? bb.W : bb.H;
                int bx = a.X, by = a.Y;
                if (bx + bw > ColsOf(fromStorage) || by + bh > RowsOf(fromStorage)) continue;
                bool ok = true;
                foreach (var o in ListOf(fromStorage))
                {
                    if (o == a || o == bb) continue;
                    if (!(bx + bw <= o.X || bx >= o.X + o.W || by + bh <= o.Y || by >= o.Y + o.H)) { ok = false; break; }
                }
                // 同じ入れ物の中なら、B の行き先が A の新しい場所と重なってはだめ
                if (ok && fromStorage == toStorage && !(bx + bw <= x || bx >= x + w || by + bh <= y || by >= y + h)) ok = false;
                if (ok) { b = bb; bRot = rot; return true; }
            }
            return false;
        }
        public bool SwapItem(InvItem a, bool toStorage, int x, int y, bool rotated)
        {
            if (!FindSwap(a, toStorage, x, y, rotated, out var b, out bool bRot)) return false;
            bool fromStorage = InStorage(a);
            int ax = a.X, ay = a.Y;
            if (rotated) { int t = a.W; a.W = a.H; a.H = t; }
            if (bRot) { int t = b.W; b.W = b.H; b.H = t; }
            if (fromStorage != toStorage)
            {
                ListOf(fromStorage).Remove(a); ListOf(toStorage).Add(a);
                ListOf(toStorage).Remove(b); ListOf(fromStorage).Add(b);
            }
            a.X = x; a.Y = y; b.X = ax; b.Y = ay;
            Log($"「{Data.Items[a.Id].Name}」と「{Data.Items[b.Id].Name}」の場所を入れ替えた。");
            return true;
        }
        bool Transfer(InvItem it, bool auto, int x, int y, bool rotated)
        {
            if (S.Status != Status.Shelter) return false;
            bool from = InStorage(it), to = !from;
            if (!ListOf(from).Contains(it)) return false;
            int w = rotated ? it.H : it.W, h = rotated ? it.W : it.H;
            string nm = Data.Items[it.Id].Name;
            if (!auto && !CanPlaceIn(to, w, h, x, y))
            {
                // 置いた先が同じ弾薬なら、そこにまとめる
                if (!MergeInto(it, to, x, y)) return false;
                Log(to ? $"「{nm}」をストレージの弾薬にまとめた。" : $"「{nm}」をカバンの弾薬にまとめた。", LogKind.Success);
                return true;
            }
            if (auto && Data.Items[it.Id].Stackable)
            {
                // 預ける／取り出す：まず向こうにある同じ弾薬へ入るだけ入れる
                foreach (var st in ListOf(to).Where(o => o.Id == it.Id).ToList())
                {
                    int move = Math.Min(Data.Items[it.Id].MaxCount - st.Count, it.Count);
                    st.Count += move; it.Count -= move;
                }
                if (it.Count <= 0)
                {
                    ListOf(from).Remove(it);
                    Log(to ? $"「{nm}」をストレージに預けた。" : $"「{nm}」をストレージから取り出した。", LogKind.Success);
                    return true;
                }
            }
            if (auto)
            {
                if (!FindSpotIn(to, w, h, out x, out y, out w, out h)) { Log(to ? "ストレージに空きがない！" : "カバンに空きがない！", LogKind.Danger); return false; }
            }
            else if (!CanPlaceIn(to, w, h, x, y)) return false;
            ListOf(from).Remove(it);
            it.X = x; it.Y = y; it.W = w; it.H = h;
            ListOf(to).Add(it);
            Consolidate(to);
            Log(to ? $"「{Data.Items[it.Id].Name}」をストレージに預けた。" : $"「{Data.Items[it.Id].Name}」をストレージから取り出した。", LogKind.Success);
            return true;
        }

        // ===== アイテムを使う =====
        public bool CanUse(InvItem it)
        {
            if (S.Status == Status.GameOver || S.Status == Status.Clear || !S.Bag.Contains(it)) return false; // ストレージの中身は使えない
            switch (it.Id)
            {
                case "bandage": case "medkit": case "antibiotics": case "canned_food": case "dog_food": case "raw_meat": case "cooked_meat": return true;
                case "bear_trap": return S.Status != Status.Encounter && S.Status != Status.Boss && !TrapArmed;
                case "guard_key": return IsLockedDown;
                default: return false;
            }
        }
        public bool IsDeadlyToUse(InvItem it) => it.Id == "raw_meat" && S.Hp - 30 <= 0;

        public void UseItem(InvItem it)
        {
            if (!CanUse(it) || !S.Bag.Contains(it)) return;
            switch (it.Id)
            {
                case "bandage": S.Hp = Math.Min(S.MaxHp, S.Hp + 30); Log("包帯を使用。HPが30回復した。", LogKind.Success); break;
                case "medkit": S.Hp = Math.Min(S.MaxHp, S.Hp + 80); S.Infection = Math.Max(0, S.Infection - 80); Log("救急箱を使用。HPが80回復し、汚染度が80%低下した！", LogKind.Success); break;
                case "antibiotics": S.Infection = Math.Max(0, S.Infection - 35); Log("抗生剤を服用。汚染度が35%低下した。", LogKind.Success); break;
                case "bear_trap":
                    S.TrapArmedStage = S.StageIndex;
                    Log("🪤 トラバサミを設置した。このステージにいる間、次のゾンビ遭遇で一度だけ確実に逃げられる。", LogKind.Success);
                    break;
                case "guard_key":
                    S.PrisonLocked = false;
                    Log("🗝️ 看守の鍵で独房の扉を開けた！ロックダウンが解除され、先へ進めるようになった。(鍵は使い切った)", LogKind.Success);
                    break;
                default: ApplyFood(it.Id, ""); break;
            }
            S.Bag.Remove(it);
            Emit(GameFx.Heal);
            CheckGameOver();
        }

        void ApplyFood(string id, string prefix)
        {
            if (id == "canned_food") { S.Hunger = Math.Min(S.MaxHunger, S.Hunger + 40); Log($"{prefix}缶詰を食べた。空腹度が40回復。", LogKind.Success); }
            else if (id == "dog_food") { S.Hunger = Math.Min(S.MaxHunger, S.Hunger + 25); S.Infection = Math.Min(100, S.Infection + 5); Log($"{prefix}ドッグフードを食べた。空腹+25、汚染度+5%。", LogKind.Warning); }
            else if (id == "cooked_meat") { S.Hunger = Math.Min(S.MaxHunger, S.Hunger + 70); Log($"{prefix}焼いた肉を食べた。空腹度が70回復。", LogKind.Success); }
            else if (id == "raw_meat") { S.Hunger = Math.Min(S.MaxHunger, S.Hunger + 70); S.Hp -= 30; Log($"{prefix}生肉を食らった！空腹度が70回復するも、食中毒でHP-30ダメージ。", LogKind.Danger); }
        }

        void AutoEat()
        {
            while (S.Hunger <= 0)
            {
                string id = Data.AutoEatOrder.FirstOrDefault(f => S.Has(f));
                if (id == null) return;
                S.Hunger = 0;
                RemoveOne(id);
                ApplyFood(id, "🍽️【自動】空腹で倒れそうになり、");
            }
        }
        void AutoCure()
        {
            while (S.Infection >= 100 && S.Has("antibiotics"))
            {
                RemoveOne("antibiotics");
                S.Infection = Math.Max(0, S.Infection - 35);
                Log("💊【自動】体が限界まで汚染され、抗生剤を飲んだ。汚染度が35%低下した。", LogKind.Success);
            }
        }

        // ===== セーフルーム・ショップ =====
        void EnterShelter()
        {
            S.Status = Status.Shelter;
            S.Hp = Math.Min(S.MaxHp, S.Hp + Data.ShelterHpHeal);
            Log($"【拠点到着】 セーフルームに無事到達！ HPが{Data.ShelterHpHeal}回復した。（空腹度・汚染度は回復しない）", LogKind.Success);
            RollShop();
            QuestOnShelter();
            Emit(GameFx.Shelter);
        }
        // テスト用：次のセーフルームまで飛ぶ（Unity エディタの F9 からだけ呼ぶ）
        public void DebugJumpToShelter()
        {
            if (S.Status == Status.GameOver || S.Status == Status.Clear || S.Phase >= 91) return;
            S.Phase = (S.Phase - 1) / 10 * 10 + 11;
            S.CurrentEnemy = null; S.FoundItems.Clear(); S.Choice.Clear();
            EnterShelter();
        }

        public void LeaveShelter()
        {
            if (S.Status != Status.Shelter) return;
            S.Status = Status.Explore;
            Log("【再出撃】 装備を整え、次のステージへ足を踏み入れた…", LogKind.Warning);
            ApplyStageEntryEvents();
        }

        void RollShop()
        {
            var pool = Data.SellBase.Keys.Where(id => Data.Items.ContainsKey(id) && id != "ammo" && id != "car_battery").OrderBy(_ => rng.Next()).ToList();
            // 病院の直前は抗生剤を必ず並べる
            var next = Data.Stages[Math.Min(S.Phase / 10, Data.Stages.Count - 1)];
            if (next.Name == "病院" && pool.Remove("antibiotics")) pool.Insert(0, "antibiotics");
            ShopStock = pool.Take(Data.ShopSlots).ToList();
            ShopSold.Clear();
        }
        public int BuyPrice(string id) => Data.SellBase.TryGetValue(id, out var b) ? b * 2 : 0;
        public int AmmoPackPrice => BuyPrice("ammo") * Data.AmmoPerPickup;
        public int? SellPrice(InvItem it)
        {
            if (!Data.SellBase.TryGetValue(it.Id, out var b)) return null;
            int unit = Data.SellOverride.TryGetValue(it.Id, out var o) ? o : (int)Math.Floor(b * 2 * Data.SellRate);
            if (Data.Items[it.Id].Stackable) return unit * it.Count;   // 弾薬・鉄屑・布は数の分
            if (it.Id == "car_battery") return (int)Math.Round(unit * it.Charge / 100.0);   // 残りが減るほど安くなる
            return unit;
        }
        public bool Buy(string id)
        {
            if (S.Status != Status.Shelter || !ShopStock.Contains(id) || ShopSold.Contains(id)) return false;
            int price = BuyPrice(id);
            if (S.Gold < price) return false;
            if (!AddItem(id)) { Log($"カバンに「{Data.Items[id].Name}」を入れる空きがない！カバンを整理してから買おう。", LogKind.Danger); return false; }
            S.Gold -= price; ShopSold.Add(id);
            Log($"🛒 「{Data.Items[id].Name}」を {price}G で購入した。", LogKind.Success);
            return true;
        }
        public bool BuyAmmo()
        {
            if (S.Status != Status.Shelter || S.Gold < AmmoPackPrice) return false;
            if (!AddItem("ammo")) { Log("カバンに弾薬を入れる空きがない！カバンを整理してから買おう。", LogKind.Danger); return false; }
            S.Gold -= AmmoPackPrice;
            Log($"🛒 弾薬({Data.AmmoPerPickup}発)を {AmmoPackPrice}G で購入した。", LogKind.Success);
            return true;
        }
        public bool BuyBackpack()
        {
            if (S.Status != Status.Shelter || S.BoughtBackpack || S.Gold < Data.BackpackPrice) return false;
            S.Gold -= Data.BackpackPrice; S.BoughtBackpack = true; S.Cols++;
            Log($"🎒 拡張バックパックを購入！カバンが {S.Cols}×{S.Rows}マスに広がった。", LogKind.Success);
            return true;
        }
        public bool Sell(InvItem it)
        {
            var p = SellPrice(it);
            if (S.Status != Status.Shelter || p == null || !(S.Bag.Remove(it) || S.Storage.Remove(it))) return false;   // ストレージの中身も売れる
            S.Gold += p.Value;
            Log($"💱 「{Data.Items[it.Id].Name}」を {p.Value}G で売却した。", LogKind.Success);
            return true;
        }

        // ===== ボス戦 =====
        void StartBoss()
        {
            S.Status = Status.Boss;
            S.Boss = new BossFight { Hp = Data.Boss.Hp, MaxHp = Data.Boss.Hp, NextAttack = RollBossAttack() };
            Log("【最終フェーズ】 脱出地点に極変異体「ホルゼイン」が出現した！！ この戦闘中は空腹度が減らない。", LogKind.Danger);
            AnnounceBossAttack();
            Emit(GameFx.BossIntro);
        }
        BossAttackDef RollBossAttack() => Data.Boss.Attacks[rng.Next(Data.Boss.Attacks.Count)];
        void AnnounceBossAttack() => Log($"ホルゼインが「{S.Boss.NextAttack.Name}」の構えを見せた！({S.Boss.NextAttack.Desc})", LogKind.Warning);

        public bool CanBossWeapon(string id) => Data.Weapons.TryGetValue(id, out var w) && (w.Innate || S.Has(id)) && (!w.UsesAmmo || S.AmmoCount > 0);

        public void BossAttack(string weaponId, AimZone zone = AimZone.Body)
        {
            if (S.Status != Status.Boss) return;
            {
                if (!CanBossWeapon(weaponId)) return;
                var w = Data.Weapons[weaponId];
                if (w.UsesAmmo) ConsumeAmmo();
                if (w.SingleUse) RemoveOne(weaponId);
                if (!w.Melee) Emit(GameFx.Shoot);
                int dmg = (int)Math.Ceiling(Data.Boss.WeaponDamage[weaponId] * Data.BossAimMult[ZoneKey(zone)]);
                S.Boss.Hp -= dmg;
                if (S.Boss.Hp <= 0)
                {
                    S.Boss.Hp = 0; S.Gold += Data.KillReward;
                    Log($"{w.Name}が直撃！ ホルゼインを討伐した！！ 💰+{Data.KillReward}G", LogKind.Success);
                    S.Phase = 101;
                    Emit(GameFx.BossKilled);
                    CheckGameOver(); return;
                }
                if (zone == AimZone.Miss) Log("外れた！", LogKind.Danger);
                else Log($"{(zone == AimZone.Crit ? "🎯 弱点のど真ん中に命中！ " : zone == AimZone.Head ? "🎯 弱点に命中！ " : "")}{w.Name}で {dmg} ダメージ！ (ホルゼイン残りHP {S.Boss.Hp}/{S.Boss.MaxHp})", LogKind.Success);
            }
            ApplyBossAttack();
            NextBossTurn();
            CheckGameOver();
        }
        public void BossEvade(string itemId)
        {
            if (S.Status != Status.Boss) return;
            if (itemId == "flare" && S.Has("flare")) { RemoveOne("flare"); Log($"🏮 発煙筒の煙に隠れ、ホルゼインの「{S.Boss.NextAttack.Name}」を完全に回避した！", LogKind.Success); }
            else if (itemId == "stun_gun" && HasStunCharge)
            {
                var st = S.Bag.First(i => i.Id == "stun_gun" && i.Uses > 0); st.Uses--;
                Log($"⚡ スタンガンでホルゼインをしびれさせ、「{S.Boss.NextAttack.Name}」を完全に回避した！（残り{st.Uses}回）", LogKind.Success);
            }
            else if (itemId == "extinguisher" && S.Has("extinguisher"))
            {
                var ext = S.Bag.First(i => i.Id == "extinguisher"); ext.Uses--;
                if (ext.Uses <= 0) S.Bag.Remove(ext);
                Log($"🧯 消火器を噴射し、ホルゼインの「{S.Boss.NextAttack.Name}」を完全に回避した！", LogKind.Success);
            }
            else return;
            NextBossTurn();
            CheckGameOver();
        }
        void ApplyBossAttack()
        {
            var a = S.Boss.NextAttack;
            if (a.Id == "rush") { int d = DamageTaken(30); S.Hp -= d; Log($"ホルゼインの突進！ {d} ダメージ！", LogKind.Danger); }
            else if (a.Id == "explode") { S.Infection += 30; Log("ホルゼインが爆発的に体液を撒き散らした！ 汚染度+30！", LogKind.Danger); AutoCure(); }
            else { S.Hunger -= 30; Log("ホルゼインの叫び声で体力を奪われた！ 空腹度-30！", LogKind.Danger); AutoEat(); }
            Emit(GameFx.PlayerHurt);
        }
        void NextBossTurn()
        {
            S.Boss.Turn++;
            S.Boss.NextAttack = RollBossAttack();
            if (S.Hp > 0 && S.Infection < 100 && S.Hunger > 0) AnnounceBossAttack();
        }

        // ===== ゲームオーバー・クリア =====
        public void CheckGameOver()
        {
            Clamp();
            if (S.Status == Status.GameOver || S.Status == Status.Clear) return;
            if (S.Hp <= 0 || S.Infection >= 100 || S.Hunger <= 0)
            {
                S.KillerType = S.Status == Status.Encounter ? S.CurrentEnemy?.Type : S.Status == Status.Boss ? "boss" : null;
                S.Death = S.Hp <= 0 ? DeathCause.Hp : S.Infection >= 100 ? DeathCause.Infection : DeathCause.Hunger;
                S.Status = Status.GameOver;
                string reason = S.Death == DeathCause.Hp ? "ダメージにより死亡した…" : S.Death == DeathCause.Infection ? "体が完全に腐敗し、ゾンビと化した…" : "飢えにより倒れた…";
                Log($"【GAME OVER】 {reason}", LogKind.Danger);
                Emit(GameFx.Death);
            }
            else if (S.Phase > 100)
            {
                S.Status = Status.Clear;
                Log("【GAME CLEAR!!】 極変異体ホルゼインを倒し、100フェーズを生き延びて奇跡の脱出を果たした！！", LogKind.Success);
                Emit(GameFx.Clear);
            }
        }
    }
}
