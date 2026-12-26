// ステージイベント（そのステージにいる間ずっと効く）とハプニング（その場で起きる出来事）
// ブラウザ版 index.html の STAGE_EVENTS / STAGE_HAPPENINGS をそのまま移したもの
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieSurvival.Core
{
    public class StageEventDef
    {
        public string Id, Name, Icon, Text;
        public double Eva, Enc, HordeMult = 1, SpecialBonus, RunnerRate;
        public int Infect, Stall;
        public bool NoFlashlight, GasMaskBlocks, OncePerGame, EntryOnly, Titan, Lockdown;
    }

    public class StageMods
    {
        public double Eva, Enc, HordeMult = 1, SpecialBonus, RunnerRate;
        public int Infect;
        public List<string> Notes = new List<string>();
    }

    public partial class GameEngine
    {
        // ステージ番号 → そのステージで起きうるイベント
        public static readonly Dictionary<int, StageEventDef[]> StageEvents = new Dictionary<int, StageEventDef[]>
        {
            [0] = new[] {
                new StageEventDef { Id = "mud", Name = "泥濘（ぬかるみ）", Icon = "🟫", Text = "足元がぬかるみ、農場での回避率が10%ダウン。", Eva = -0.10 },
                new StageEventDef { Id = "windmill", Name = "風車の騒音", Icon = "🌀", Text = "軋む風車の音にゾンビが集まる。農場での遭遇率が10%アップ。", Enc = 0.10 } },
            [1] = new[] {
                new StageEventDef { Id = "car_alarm", Name = "カーアラーム", Icon = "🚨", Text = "放置車のアラームが鳴り響く。住宅街での遭遇率が10%アップ。", Enc = 0.10 },
                new StageEventDef { Id = "downpour", Name = "土砂降り", Icon = "🌧️", Text = "天候が土砂降りに。住宅街にいる間、回避率が10%ダウン。", Eva = -0.10 } },
            [2] = new[] {
                new StageEventDef { Id = "barricade", Name = "机バリケード崩壊", Icon = "🪑", Text = "バリケードが崩れた！ゾンビの大群が出現する確率が50%アップ。", HordeMult = 1.5 },
                new StageEventDef { Id = "blackout", Name = "停電", Icon = "🌑", Text = "校内が停電。回避率が20%ダウン（懐中電灯があれば無効）。", Eva = -0.20, NoFlashlight = true },
                new StageEventDef { Id = "pa", Name = "放送設備の誤作動", Icon = "📢", Text = "校内放送が勝手に流れ出した。学校での遭遇率が10%アップ。", Enc = 0.10 } },
            [3] = new[] {
                new StageEventDef { Id = "blackout", Name = "停電", Icon = "🌑", Text = "署内が停電。回避率が25%ダウン（懐中電灯があれば無効）。", Eva = -0.25, NoFlashlight = true },
                new StageEventDef { Id = "car_alarm", Name = "カーアラーム", Icon = "🚨", Text = "パトカーのアラームが鳴り響く。警察署での遭遇率が10%アップ。", Enc = 0.10 } },
            [4] = new[] {
                new StageEventDef { Id = "mutation", Name = "変異体の発生", Icon = "🧬", Text = "院内で変異が進んでいる。特殊ゾンビの遭遇率が10%アップ。", SpecialBonus = 0.10 },
                new StageEventDef { Id = "blackout", Name = "停電", Icon = "🌑", Text = "病院が停電。回避率が15%ダウン（懐中電灯があれば無効）。", Eva = -0.15, NoFlashlight = true } },
            [5] = new[] {
                new StageEventDef { Id = "mall_shutter", Name = "シャッター強制閉鎖", Icon = "🚧", Text = "防犯システムが暴走しシャッターが閉鎖！モールでの滞在が2フェーズ延長される。", Stall = 2, OncePerGame = true },
                new StageEventDef { Id = "barricade", Name = "バリケードの崩壊", Icon = "🧱", Text = "バリケードが崩れた！ゾンビの大群の出現率が上昇。", HordeMult = 1.5, EntryOnly = true },
                new StageEventDef { Id = "blackout", Name = "停電", Icon = "🌑", Text = "モールが停電。回避率が20%ダウン（懐中電灯があれば無効）。", Eva = -0.20, NoFlashlight = true } },
            [6] = new[] {
                new StageEventDef { Id = "gust", Name = "割れた窓からの突風", Icon = "🌬️", Text = "強風が吹き荒れる。逃走確率が30%ダウン。", Eva = -0.30 },
                new StageEventDef { Id = "runner_surge", Name = "特定の変異体の増殖", Icon = "🏃", Text = "ランナーが増殖している！遭遇するゾンビはすべてランナーになる。", RunnerRate = 1.0, EntryOnly = true },
                new StageEventDef { Id = "escape_route", Name = "避難経路発見", Icon = "🧭", Text = "避難経路の案内を見つけた。回避率が10%アップ。", Eva = 0.10 } },
            [7] = new[] {
                new StageEventDef { Id = "titan", Name = "超変異体の発生", Icon = "🗿", Text = "館の奥から地響きが…！次のフェーズで特殊ゾンビ「タイタン」が確定で出現する。", Titan = true, OncePerGame = true } },
            [8] = new[] {
                new StageEventDef { Id = "lockdown", Name = "独房のロックダウン", Icon = "🔒", Text = "自動ドアが閉鎖された！看守の鍵を使って扉を開けるまで、フェーズが進まない。", Lockdown = true, EntryOnly = true },
                new StageEventDef { Id = "contaminated", Name = "汚染された監獄", Icon = "☣️", Text = "監獄全体が汚染されている！刑務所にいる限り毎フェーズ汚染度+15（ガスマスクがあれば無効）。", Infect = 15, GasMaskBlocks = true } },
        };

        static readonly Dictionary<int, string[]> StageHappenings = new Dictionary<int, string[]>
        {
            [0] = new[] { "farm_trap", "corn" },
            [1] = new[] { "survivor", "gas_explosion" },
            [2] = new[] { "shutter", "glass", "extinguisher" },
            [3] = new[] { "police_safe", "riot", "shutter" },
            [4] = new[] { "chem_explosion", "pharmacy" },
            [5] = new[] { "alarm", "corpse", "shoes" },
            [6] = new[] { "metal_detector", "baggage_gate", "cop_corpse" },
            [7] = new[] { "hidden_door", "booby_trap", "armory" },
            [8] = new[] { "guard_corpse" },
        };
        static readonly int[] NoCommonSafeStages = { 0, 1, 2, 3 }; // 共通の金庫が出ないステージ

        const double WeaponCacheRate = 0.15, RocketInCacheRate = 0.25;
        const int WeaponCacheMinStage = 3;
        const double CrowbarGoldChance = 0.5;
        const int CrowbarGoldMin = 5, CrowbarGoldMax = 15;

        StageEventDef[] EventsOf(int idx) => StageEvents.TryGetValue(idx, out var a) ? a : new StageEventDef[0];

        // 現在のステージで発生中のイベント（ステージが変わると自動でリセット）
        public List<StageEventDef> ActiveStageEvents()
        {
            int idx = S.StageIndex;
            if (S.StageEventsIdx != idx) { S.StageEventsIdx = idx; S.ActiveEvents.Clear(); }
            var defs = EventsOf(idx);
            return S.ActiveEvents.Select(id => defs.FirstOrDefault(d => d.Id == id)).Where(d => d != null).ToList();
        }

        public StageMods Mods()
        {
            var m = new StageMods();
            foreach (var ev in ActiveStageEvents())
            {
                string note = ev.Name;
                if (ev.Eva != 0) { if (ev.NoFlashlight && BlackoutProtected) note += FlashlightOn ? "(懐中電灯で無効)" : "(ライターで無効)"; else m.Eva += ev.Eva; }
                if (ev.Enc != 0) m.Enc += ev.Enc;
                if (ev.Infect > 0) { if (ev.GasMaskBlocks && S.Has("gas_mask")) note += "(ガスマスクで無効)"; else m.Infect += ev.Infect; }
                m.HordeMult *= ev.HordeMult;
                m.SpecialBonus += ev.SpecialBonus;
                m.RunnerRate = Math.Max(m.RunnerRate, ev.RunnerRate);
                m.Notes.Add(ev.Icon + note);
            }
            return m;
        }

        public bool IsLockedDown => S.PrisonLocked && S.StageIndex == 8;

        // ===== イベント =====
        void TriggerAreaEvent()
        {
            int idx = S.StageIndex;
            ActiveStageEvents();
            bool lastPhaseOfStage = S.Phase % 10 == 0;
            var cands = EventsOf(idx).Where(ev =>
                !ev.EntryOnly && !S.ActiveEvents.Contains(ev.Id) && !(ev.OncePerGame && S.OnceEvents.Contains(ev.Id)) && !(ev.Titan && lastPhaseOfStage)).ToList();

            // 武器ケース（警察署から先）
            if (idx >= WeaponCacheMinStage && (cands.Count == 0 || Rand() < WeaponCacheRate))
            {
                string w = Rand() < RocketInCacheRate ? "rocket_launcher" : "shotgun";
                OfferItems(new[] { new FoundItem { Id = w } }, $"【フェーズ {S.Phase} イベント】 🧰 放棄された軍の武器ケースを発見！");
                return;
            }
            if (cands.Count == 0)
            {
                Log($"【フェーズ {S.Phase}】 静寂が包む。何も起こらなかった。");
                AdvancePhase(); return;
            }
            var e = cands[rng.Next(cands.Count)];
            if (e.OncePerGame) S.OnceEvents.Add(e.Id);
            if (e.Stall == 0 && !e.Titan) S.ActiveEvents.Add(e.Id);
            Log($"【フェーズ {S.Phase} イベント】 {e.Icon} {e.Name}：{e.Text}", LogKind.Warning);
            Emit(GameFx.Alarm);
            if (e.Titan) CueFx("quake");
            if (e.Titan) S.Forced = new ForcedEncounter { Type = "titan", StageIdx = idx, Reason = "🗿 地響きと共にタイタンが姿を現した！" };
            AdvancePhase();
            if (e.Stall > 0) S.StallPhases += e.Stall;
        }

        // ステージに入った瞬間に必ず起きるイベント
        void ApplyStageEntryEvents()
        {
            int idx = S.StageIndex;
            ActiveStageEvents();
            var entry = EventsOf(idx).Where(ev => ev.EntryOnly).ToList();
            foreach (var ev in entry)
            {
                if (!ev.Lockdown) S.ActiveEvents.Add(ev.Id);
                else S.PrisonLocked = true;
                Log($"【{Data.Stages[idx].Name}到着 イベント】 {ev.Icon} {ev.Name}：{ev.Text}", LogKind.Warning);
            }
            if (entry.Count > 0) Emit(GameFx.Alarm);
        }

        // ===== 汎用 =====
        void OfferItems(IEnumerable<FoundItem> list, string msg)
        {
            S.FoundItems = list.ToList();
            S.Status = Status.ItemFound;
            string names = string.Join("、", S.FoundItems.Select(f => f.Id == "ammo" && f.Count > 0 ? $"弾薬×{f.Count}" : Data.Items[f.Id].Name));
            Log($"{msg} 「{names}」を見つけた。拾う？".Trim(), LogKind.Success);
            Emit(GameFx.Item);
        }
        static FoundItem F(string id, int count = -1) => new FoundItem { Id = id, Count = count };

        void PresentChoice(string msg, params ChoiceOption[] opts)
        {
            S.Status = Status.Choice;
            S.Choice = opts.ToList();
            Log(msg, LogKind.Warning);
        }

        public void ChooseOption(int i)
        {
            if (S.Status != Status.Choice || i < 0 || i >= S.Choice.Count || S.Choice[i].Disabled) return;
            var opt = S.Choice[i];
            S.Choice = new List<ChoiceOption>();
            opt.Run();
            CheckGameOver();
        }

        void PassAlong(string msg) { if (!string.IsNullOrEmpty(msg)) Log(msg); AdvancePhase(); }
        void Damage(int amount, string msg) { S.Hp -= amount; Log(msg, LogKind.Danger); Emit(GameFx.PlayerHurt); }

        void UseCrowbar()
        {
            RemoveOne("crowbar");
            if (Rand() < CrowbarGoldChance)
            {
                int g = CrowbarGoldMin + rng.Next(CrowbarGoldMax - CrowbarGoldMin + 1);
                S.Gold += g;
                Log($"💰 こじ開けた奥に {g}G が隠されていた！", LogKind.Success);
            }
        }
        ChoiceOption CrowbarOption(string label, Action run)
        {
            bool has = S.Has("crowbar");
            return new ChoiceOption { Label = has ? $"🔧 {label} (バールは壊れる)" : $"🔒 {label} (バールが必要)", Disabled = !has, Run = () => { CueFx("pry"); UseCrowbar(); run(); } };
        }
        ChoiceOption LeaveOption(string label = "🚶 立ち去る", string msg = "関わらずに先へ進んだ。")
            => new ChoiceOption { Label = label, Run = () => PassAlong(msg) };

        // ===== ハプニング =====
        void TriggerStageHappening()
        {
            int idx = S.StageIndex;
            var stageHaps = (StageHappenings.TryGetValue(idx, out var a) ? a : new string[0]).Where(id => id != "guard_corpse" || IsLockedDown);
            var pool = new List<string> { "door" };
            if (!NoCommonSafeStages.Contains(idx)) pool.Add("safe");
            pool.AddRange(stageHaps);
            RunHappening(pool[rng.Next(pool.Count)]);
        }

        public void RunHappening(string id)
        {
            string P = $"【フェーズ {S.Phase}】";
            switch (id)
            {
                case "door": Door(P); return;
                case "safe":
                    {
                        bool has = S.Has("crowbar");
                        PresentChoice($"{P} 🗄️ 重い金庫を発見！ {(has ? "バールでこじ開けられそうだ。" : "鍵がかかっている。バールがあれば開けられるのだが…")}",
                            CrowbarOption("バールでこじ開ける", () =>
                            {
                                int n = 4 + rng.Next(2);
                                var list = Enumerable.Range(0, n).Select(_ => F(PickRandomItem(true))).ToList();
                                OfferItems(list, $"バールで金庫をこじ開けた！(バールは折れてしまった) 中から{n}個の物資が出てきた。");
                            }),
                            LeaveOption("🚶 諦める", "金庫を諦めて先へ進んだ。"));
                        return;
                    }
                // --- 農場 ---
                case "farm_trap":
                    CueFx("trap");
                    Damage(20, $"{P} 🪤 草むらに隠れたトラップを踏んだ！ 20 ダメージ！");
                    OfferItems(new[] { F("bear_trap") }, "足元に挟まっていたのは使えそうなトラバサミだ。");
                    return;
                case "corn":
                    CueFx("rustle");
                    PresentChoice($"{P} 🌽 トウモロコシ畑からガサガサと物音がする…",
                        new ChoiceOption { Label = "👀 確認する", Run = () => { if (Rand() < 0.5) StartEncounter(null, "物音の正体はゾンビだった！"); else OfferItems(new[] { F("canned_food") }, "🐿️ 動物が缶詰を漁っていた。逃げた後に未開封の缶詰が残っている！"); } },
                        LeaveOption("🚶 確認しない", "物音を無視して先へ進んだ。"));
                    return;
                // --- 住宅街 ---
                case "survivor":
                    {
                        bool canShoot = (S.Has("handgun") || S.Has("shotgun")) && S.AmmoCount > 0;
                        Action reward = () => OfferItems(new[] { F("canned_food"), F("antibiotics") }, "🙏 救出した生存者がお礼に物資をくれた！");
                        CueFx("scream");
                        PresentChoice($"{P} 🆘 ゾンビに襲われている生存者を発見！助ける？",
                            new ChoiceOption { Label = canShoot ? "🔫 銃で助ける (弾薬1発を消費)" : "🔫 銃で助ける (銃と弾薬が必要)", Disabled = !canShoot, Run = () => { ConsumeAmmo(); Emit(GameFx.Shoot); reward(); } },
                            new ChoiceOption { Label = S.Has("flare") ? "🏮 発煙筒で助ける (発煙筒を消費)" : "🏮 発煙筒で助ける (発煙筒が必要)", Disabled = !S.Has("flare"), Run = () => { RemoveOne("flare"); reward(); } },
                            LeaveOption("🚶 助けない", "生存者は自力で逃げ切ったようだ。何も起こらなかった。"));
                        return;
                    }
                case "gas_explosion":
                    CueFx("explosion");
                    Damage(20, $"{P} 💥 民家でガス爆発が起きた！ 20 ダメージ！");
                    AdvancePhase(); return;
                // --- 学校・警察署 ---
                case "shutter":
                    CueFx("shutter");
                    PresentChoice($"{P} 🚪 防火シャッターが降りて道が塞がれている。奥に物資が見える…",
                        CrowbarOption("バールでこじ開ける", () => OfferItems(new[] { F("canned_food"), F("ammo", Data.AmmoPerPickup), F("bandage") }, "シャッターをこじ開けた！")),
                        LeaveOption());
                    return;
                case "glass":
                    S.NextEncounterBonus = 0.10;
                    CueFx("glass");
                    Log($"{P} 🪟 窓ガラスが散乱している。歩くたびに音が響く…次のフェーズの遭遇率+10%。", LogKind.Warning);
                    AdvancePhase(); return;
                case "extinguisher":
                    OfferItems(new[] { F("extinguisher") }, $"{P} 🧯 廊下に消火器が残っている。"); return;
                case "police_safe":
                    PresentChoice($"{P} 🗄️ 押収品保管庫の金庫を発見！",
                        CrowbarOption("バールでこじ開ける", () => OfferItems(new[] { F("shotgun") }, "金庫をこじ開けた！")), LeaveOption());
                    return;
                case "riot":
                    StartEncounter("riot", $"{P} 🛡️ 防護服に身を包んだ機動隊がゾンビ化している！"); return;
                // --- 病院 ---
                case "chem_explosion":
                    CueFx(S.Has("gas_mask") ? "chem_masked" : "chem");
                    if (S.Has("gas_mask")) Log($"{P} 🧪 薬品が爆発し汚染ガスが蔓延！…ガスマスクで防いだ！", LogKind.Success);
                    else { S.Infection += 30; Log($"{P} 🧪 薬品が爆発し汚染ガスが蔓延！ 汚染度+30！", LogKind.Danger); Emit(GameFx.PlayerHurt); }
                    AdvancePhase(); return;
                case "pharmacy":
                    PresentChoice($"{P} 💊 施錠された薬局を発見！",
                        CrowbarOption("バールでこじ開ける", () => OfferItems(new[] { F("antibiotics"), F("antibiotics") }, "薬局の棚に薬が残っていた！")), LeaveOption());
                    return;
                // --- モール ---
                case "alarm":
                    S.Forced = new ForcedEncounter { Type = "horde", Reason = "🚨 防犯アラームに引き寄せられた大群が押し寄せてきた！" };
                    CueFx("siren");
                    Log($"{P} 🚨 防犯アラームがけたたましく鳴り響く！次のフェーズでゾンビの大群が来る…！", LogKind.Danger);
                    Emit(GameFx.Alarm);
                    AdvancePhase(); return;
                case "corpse":
                    PresentChoice($"{P} 🧍 生存者の死体が倒れている…",
                        new ChoiceOption { Label = "🔍 調べる (50%で戦闘 / 50%でアイテム)", Run = () => { if (Rand() < 0.5) StartEncounter(null, "死体が起き上がった！"); else OfferItems(new[] { F(PickRandomItem()) }, "死体の荷物を見つけた。"); } },
                        LeaveOption("🚶 調べない", "そっとその場を離れた。"));
                    return;
                case "shoes":
                    OfferItems(new[] { F("running_shoes") }, $"{P} 👟 スポーツ店にランニングシューズが残っている。"); return;
                // --- 空港 ---
                case "metal_detector":
                    {
                        var metal = S.Bag.FirstOrDefault(i => Data.Items[i.Id].Metal);
                        if (metal != null)
                        {
                            S.Forced = new ForcedEncounter { Reason = "🚨 金属探知機の警報を聞きつけたゾンビが現れた！" };
                            CueFx("siren");
                            Log($"{P} 🚨 金属探知機が誤作動！カバンの「{Data.Items[metal.Id].Name}」に反応して警報が鳴った…次のフェーズで確定でゾンビと遭遇する！", LogKind.Danger);
                            Emit(GameFx.Alarm);
                        }
                        else Log($"{P} 🚪 金属探知機のゲートを通過した。金属を持っていないので何も起きなかった。");
                        AdvancePhase(); return;
                    }
                case "baggage_gate":
                    PresentChoice($"{P} 🗄️ 武器管理室を発見した！扉には鍵がかかっている…",
                        CrowbarOption("バールで扉をこじ開ける", () => OfferItems(new[] { F("shotgun"), F("ammo", Data.AmmoPerPickup) }, "武器管理室の扉をこじ開けた！")),
                        LeaveOption("🚶 素通りする", "武器管理室を素通りした。"));
                    return;
                case "cop_corpse":
                    if (Rand() < 0.7) OfferItems(new[] { F("ammo", Data.AmmoPerPickup) }, $"{P} 👮 警察官の死体を発見。ホルスターに弾薬が残っている。");
                    else StartEncounter(null, $"{P} 👮 警察官の死体を調べようとしたら、起き上がった！");
                    return;
                // --- 館 ---
                case "hidden_door":
                    {
                        bool can = S.Has("camera") || S.Has("flashlight");
                        PresentChoice($"{P} 🕯️ 本棚の裏に隠し扉を発見した…",
                            new ChoiceOption { Label = can ? "🔦 探索する" : "🔦 探索する (小型カメラか懐中電灯が必要)", Disabled = !can, Run = () => OfferItems(new[] { F("rocket_launcher") }, "暗い隠し部屋の奥に武器が隠されていた！") },
                            LeaveOption("🚶 探索しない", "隠し扉には近づかなかった。"));
                        return;
                    }
                case "booby_trap":
                    CueFx("slash");
                    Damage(20, $"{P} 🪓 ブービートラップが作動！ 20 ダメージ！");
                    AdvancePhase(); return;
                case "armory":
                    PresentChoice($"{P} 🚪 施錠された部屋を発見した。",
                        CrowbarOption("バールでこじ開ける", () => OfferItems(new[] { F("shotgun"), F("ammo", Data.AmmoPerPickup) }, "中は武器庫だった！")), LeaveOption());
                    return;
                // --- 刑務所 ---
                case "guard_corpse":
                    PresentChoice($"{P} 💀 看守の死体が倒れている。腰に鍵束が見える…",
                        new ChoiceOption { Label = "🔍 調べる (汚染度+10)", Run = () => { S.Infection += 10; Log("死体に触れて汚染度が+10された…", LogKind.Danger); OfferItems(new[] { F("guard_key") }, ""); } },
                        LeaveOption("🚶 調べない", "死体には触れずに進んだ。"));
                    return;
            }
        }

        // 固く閉ざされた部屋（40%で罠）。小型カメラなら自動で、聴診器なら1回だけ偵察できる
        void Door(string P)
        {
            bool trap = Rand() < 0.4;
            bool scouted = S.Has("camera");
            Func<string, string> scout = tool => trap ? $"【{tool}で偵察】危険！扉の向こうに罠が仕掛けられている！" : $"【{tool}で偵察】扉の向こうは安全だ。物資がありそうだ。";
            Action present = null;
            present = () =>
            {
                var opts = new List<ChoiceOption>
                {
                    new ChoiceOption { Label = "🚪 開ける", Run = () =>
                    {
                        if (trap) { CueFx("slash"); Damage(20, "ドアを開けた瞬間トラップが作動！ 20 ダメージ！"); AdvancePhase(); }
                        else
                        {
                            var loot = new[] { "medkit", "canned_food", "handgun", "ammo" }[rng.Next(4)];
                            OfferItems(new[] { F(loot) }, "扉の奥に物資があった！");
                        }
                    } },
                };
                if (!scouted && S.Has("stethoscope"))
                    opts.Add(new ChoiceOption { Label = "🩺 聴診器で偵察 (聴診器は壊れる)", Run = () =>
                    {
                        RemoveOne("stethoscope"); scouted = true;
                        S.Status = Status.Choice;
                        S.Choice = new List<ChoiceOption>();
                        Log($"{scout("聴診器")} (聴診器は壊れてしまった)", trap ? LogKind.Danger : LogKind.Success);
                        present();
                    } });
                opts.Add(new ChoiceOption { Label = "🚶 素通りする", Run = () => PassAlong("リスクを避け、部屋を素通りした。") });
                S.Status = Status.Choice;
                S.Choice = opts;
            };
            Log($"{P} 固く閉ざされた部屋を発見。{(scouted ? " " + scout("小型カメラ") : "")}", LogKind.Warning);
            present();
        }
    }
}
