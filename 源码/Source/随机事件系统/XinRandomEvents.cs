using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using BepInEx;
using HarmonyLib;
using UnityEngine;

// XinRandomEvents —— 随机事件系统调度器（自研，规格见 Specs\RandomEventsSpec.md）
// 归口 Mods\ZZZ_XinMod_UL

[BepInPlugin("xin.random.events", "XinRandomEvents", XinRandomEventsInit.Version)]
public class XinRandomEventsInit : BaseUnityPlugin
{
    public const string ModTag = "XinRandomEvents";
    public const string Version = "2.5.8";
    public static RandomEventsManager Manager;

    void Awake()
    {
            XinLog.Bind(Logger);
        try
        {
            string modPath = Path.Combine(Paths.GameRootPath, "Mods", "ZZZ_XinMod_UL");
            Manager = new RandomEventsManager(Path.Combine(modPath, "XinRandomEvents.cfg"));
            XinLog.Info($"v{Version} BepInEx 调度器已加载（Enabled={Manager.Config.Enabled}）");
            try
            {
                var h = new Harmony("xin.random.events.rally");
                h.Patch(AccessTools.Method(typeof(QuestEventManager), "HandleRallyMarkerActivate",
                    new Type[] { typeof(EntityPlayerLocal), typeof(Vector3i), typeof(BlockValue) }),
                    postfix: new HarmonyMethod(typeof(Patch_XinRallyActivate).GetMethod("Postfix",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)));
                XinLog.Info($"旗子激活钩子已挂载（小型血月）");
            }
            catch (Exception e2) { XinLog.Err($"旗子钩子挂载失败: {e2}"); }

            // v2.5.1：藏宝（寻遗）委托的旗子位置来源
            // 原版 ObjectiveTreasureChest.FinalizePoint(AC 258897-258940) 只写 TreasurePoint，
            // 而 ObjectiveRallyPoint 的 start_mode=Create 分支只认 PositionDataTypes.Location(AC 256842)；
            // 原版唯一把 TreasurePoint 补写成 Location 的地方是 ObjectiveRandomGotoNPC.GetPosition(AC 257607-257612)，
            // 它必须拿到 ownerNPC(AC 257633)，而我们的委托是静默下发（SetupPosition(null, ...)）没有商人 NPC；
            // 且 Quest.SetupPosition(AC 260282-260292) 遇到第一个返回 true 的目标就 return，无法用「先挖点后补写」的接力。
            // 因此这里按原版同一口径补一句：藏宝点一写入，就把 Location 同步成同一个坐标（旗子即生成在藏宝圈中心）。
            try
            {
                var h2 = new Harmony("xin.random.events.treasureloc");
                h2.Patch(AccessTools.Method(typeof(Quest), "SetPositionData",
                    new Type[] { typeof(Quest.PositionDataTypes), typeof(Vector3) }),
                    postfix: new HarmonyMethod(typeof(Patch_XinTreasureLocation).GetMethod("Postfix",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)));
                XinLog.Info($"藏宝点→旗子位置同步钩子已挂载（寻遗委托先出旗子）");
            }
            catch (Exception e3) { XinLog.Err($"藏宝点钩子挂载失败: {e3}"); }
        }
        catch (Exception e)
        {
            XinLog.Err($"加载失败: {e}");
        }
    }

    void Update()
    {
        if (Manager != null) Manager.OnGameUpdate();
        try { XinMiniBloodMoon.Tick(); } catch { }
        try { XinMiniBloodMoon.TickVanilla(); } catch { }
    }

    void OnDestroy()
    {
        if (Manager != null) Manager.OnGameShutdown();
    }
}

// 配置（ini 风格，读 XinRandomEvents.cfg）
public class RandomEventsConfig
{
    public bool Enabled = true;
    public double DailyChance = 0.45;
    public int MaxEventsPerDay = 1;
    public int SameEventCooldownDays = 3;
    public bool BloodMoonBlacklist = true;
    public int NotifyLeadMinutes = 60;   // 事件开始前多少游戏分钟发出预告
    public int NoEventNotifyHour = 20;   // 抽中「无事发生」时，白天池几点给出提示

    // ── v2.1.0 分池权重（权重放大到 100 量级才有百分比精度）─────────────
    public int DayEventWeight = 100;        // 白天池事件默认权重（cfg DayEventWeight）
    public int NightEventWeight = 100;      // 夜晚池事件默认权重（cfg NightEventWeight）
    public int DayNoneWeight = 645;         // 白天池「无事」权重：645/(645+17×100)=27.51% 无事
    public int NightNoneWeight = 1200;      // 夜晚池「无事」权重：1200/(1200+3×100)=80% 无事
    public bool QuietWhenTraderQuest = true; // 玩家有商人任务时静默顺延（不弹强制提示，仅回滚用）
    public bool NightNoneToast = false;      // 夜晚池抽中「无事」是否弹提示（默认静默，避免每夜打扰）
    public int ContractPerDay = 1;           // 每日静默下发委托套数（0 = 关闭委托通道）

    public Dictionary<string, EventCfg> Events = new Dictionary<string, EventCfg>();

    public class EventCfg
    {
        public string Id;
        public bool Enabled = true;
        public int Weight = -1;   // -1 = cfg 未显式指定，交给池默认权重（DayEventWeight / NightEventWeight）
        public int ResolveWeight(int poolDefault) => Weight > 0 ? Weight : poolDefault;
        public Dictionary<string, string> Params = new Dictionary<string, string>();

        public string Get(string key, string def) => Params.TryGetValue(key, out var v) ? v : def;
        public int GetInt(string key, int def) => int.TryParse(Get(key, def.ToString()), out var v) ? v : def;
        public float GetFloat(string key, float def) => float.TryParse(Get(key, def.ToString()), out var v) ? v : def;
    }

    public RandomEventsConfig(string cfgPath)
    {
        if (!File.Exists(cfgPath))
        {
            XinLog.Warn($"配置文件不存在: {cfgPath}，使用默认值");
            InitDefaults();
            return;
        }
        try
        {
            Parse(File.ReadAllLines(cfgPath));
        }
        catch (Exception e)
        {
            XinLog.Err($"配置解析失败({e.Message})，用默认值");
            InitDefaults();
        }
    }

    void InitDefaults()
    {
        // 10 个事件的默认开关/权重（与规格一致）
        // v2.1.0：20 个事件（白天池 17 + 夜晚池 3）+ 「无事」条目
        string[] ids =
        {
            "airdrop", "wandering_horde", "bounty", "hunting", "lucky", "sale", "treasure", "vehicle",
            "harvest_day", "loot_day", "ore_day", "scavenger_day", "barter_day", "exp_day", "stamina_day",
            "blood_hunt", "stealth_day", "fog", "raid", "night_pack", "none"
        };
        foreach (var id in ids)
            Events[id] = new EventCfg { Id = id, Enabled = true, Weight = -1 };
        // v2.1.0：浓雾之夜默认开启（夜晚池要凑够 3 个事件，80% 无事才算得准）
        Events["fog"].Enabled = true;
    }

    void Parse(string[] lines)
    {
        InitDefaults();
        string section = "";
        EventCfg cur = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line.Substring(1, line.Length - 2).Trim().ToLower();
                cur = null;
                if (section != "randomevents" && Events.ContainsKey(section))
                    cur = Events[section];
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            string val = line.Substring(eq + 1).Trim();
            if (section == "randomevents" || section == "")
            {
                switch (key.ToLower())
                {
                    case "enabled": Enabled = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1"; break;
                    case "dailychance": double.TryParse(val, out DailyChance); break;
                    case "maxeventsperday": int.TryParse(val, out MaxEventsPerDay); break;
                    case "sameeventcooldowndays": int.TryParse(val, out SameEventCooldownDays); break;
                    case "bloodmoonblacklist": BloodMoonBlacklist = !(val.Equals("false", StringComparison.OrdinalIgnoreCase) || val == "0"); break;
                    case "notifyleadminutes": int.TryParse(val, out NotifyLeadMinutes); break;
                    case "noeventnotifyhour": int.TryParse(val, out NoEventNotifyHour); break;
                    case "dayeventweight": int.TryParse(val, out DayEventWeight); break;
                    case "nighteventweight": int.TryParse(val, out NightEventWeight); break;
                    case "daynoneweight": int.TryParse(val, out DayNoneWeight); break;
                    case "nightnoneweight": int.TryParse(val, out NightNoneWeight); break;
                    case "quietwhentraderquest": QuietWhenTraderQuest = !(val.Equals("false", StringComparison.OrdinalIgnoreCase) || val == "0"); break;
                    case "nightnonetoast": NightNoneToast = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1"; break;
                    case "contractperday": int.TryParse(val, out ContractPerDay); break;
                }
            }
            else if (cur != null)
            {
                switch (key.ToLower())
                {
                    case "enabled": cur.Enabled = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1"; break;
                    case "weight": int.TryParse(val, out cur.Weight); break;
                    default: cur.Params[key] = val; break;
                }
            }
        }
        // 若总开关未显式关闭但配置缺节，补默认（已由 InitDefaults 保证）
    }

    public EventCfg GetEvent(string id) => Events.TryGetValue(id, out var e) ? e : null;

    public bool IsEventEnabled(string id)
    {
        var e = GetEvent(id);
        return e != null && e.Enabled;
    }
}

// 持久化状态（存档目录 RandomEvents.json）
public class RandomEventsState
{
    // 旧档兼容：v2.1.0 起不再写入（仅读取后丢弃），保留字段避免旧 json 反序列化缺字段
    public int lastRollDay = -1;

    // ── 分池双槽（语义 = lastRollDayByPeriod：每个时段各一个槽，各自记录「当天是否已抽签」）──
    // 缺新字段的旧 json 反序列化后为 -1 ⇒ 视为该时段当天未抽，天然兼容旧档
    public int dayPeriodRollDay = -1;
    public int nightPeriodRollDay = -1;

    public Dictionary<string, int> cooldowns = new Dictionary<string, int>();
    public List<ActiveEventData> active = new List<ActiveEventData>();
    public PendingEvent pending;   // 当前时段的决策结果，开始后清空

    // ── v2.1.0 满包暂存奖励队列 ────────────────────────────────
    public List<PendingReward> pendingRewards = new List<PendingReward>();
    public int pendingRewardDropped = 0;   // 队列超上限被丢弃的条数（保留最早条目）
}

// 满包时暂存的奖励条目。key = 事件 id + 天数 + 物品名 + 批次号，用于幂等去重
public class PendingReward
{
    public string item;    // 物品名（ItemClass.GetItemName）
    public int count;      // 数量
    public string ev;      // 来源事件 id
    public int day;        // 结算当天游戏日
    public string key;     // 唯一 key
}

public class ActiveEventData
{
    public string id;
    public long endDayTime;      // 结束世界时间（ulong tick，存 long）
    public string data;          // 事件自定义 JSON 字符串
    public bool cleanupOnly;     // 事件行为已停止，仅等待离线区块回收完成
    public bool settled;         // 结算奖励已发放（幂等标记，防读档重发）
}

// 每日决策结果：只登记"今天几点做什么"，到点前才预告、到点才真正开始
public class PendingEvent
{
    public string id;
    public int day;
    public string pool = "day";   // "day" / "night"：本条待办属于哪个池（决定文案与结束判定）
    public long startTime;   // 计划开始的世界时间（tick）；id=none 时为当天 06:00
    public long announceTime; // 预告时刻（tick）；0 表示按 startTime - 提前量 计算
    public bool announced;   // 预告是否已发出
    public bool deferredByTrader; // 因玩家正在执行商人任务而顺延启动（仅作日志去重，不影响排程时刻）
}

// 事件统一接口
public interface IRandomEvent
{
    string Id { get; }
    void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec);
    // 返回 false 表示事件已结束（将触发 Terminate + 移除）
    bool Update(RandomEventsManager mgr);
    void Terminate(RandomEventsManager mgr);
    string SerializeData();
    void DeserializeData(string json);
}

// 含世界实体/方块的事件实现此接口；清理未完成时保留台账，等待区块加载。
public interface IRandomEventCleanupStatus
{
    bool IsCleanupComplete(RandomEventsManager mgr);
}

// 有明确「完成目标」判据的事件实现此接口：满足后事件提前结束，从而解锁下一个随机事件的排程。
public interface IRandomEventGoal
{
    bool IsGoalCompleted(RandomEventsManager mgr);
}

// 调度器
public class RandomEventsManager
{
    public RandomEventsConfig Config;
    public RandomEventsState State = new RandomEventsState();
    public string StatePath;

    private readonly Dictionary<string, IRandomEvent> eventFactory = new Dictionary<string, IRandomEvent>();
    private readonly Dictionary<IRandomEvent, ActiveEventData> running = new Dictionary<IRandomEvent, ActiveEventData>();
    // 常驻状态条目：无活跃事件时在左下角 HUD 状态区显示「待命」
    const string StatusIdleBuff = "buffXinEventStatus";

    private readonly Dictionary<string, string> statusBuffs = new Dictionary<string, string>
    {
        { "airdrop", "buffXinEventAirDrop" },
        { "wandering_horde", "buffXinEventWanderingHorde" },
        { "bounty", "buffXinEventBounty" },
        { "hunting", "buffXinEventHunting" },
        { "fog", "buffXinEventFog" },
        { "sale", "buffXinTraderSale" },
        { "treasure", "buffXinEventTreasure" },
        { "raid", "buffXinEventRaid" },
        { "vehicle", "buffXinEventVehicle" },
        { "contract_day", "buffXinEventContract" },
        { "harvest_day", "buffXinEventHarvestDay" },
        { "loot_day", "buffXinEventLootDay" },
        { "ore_day", "buffXinEventOreDay" },
        { "scavenger_day", "buffXinEventScavengerDay" },
        { "barter_day", "buffXinEventBarterDay" },
        { "exp_day", "buffXinEventExpDay" },
        { "stamina_day", "buffXinEventStaminaDay" },
        { "blood_hunt", "buffXinEventBloodHunt" },
        { "stealth_day", "buffXinEventStealthDay" },
        { "night_pack", "buffXinEventNightPack" }
    };
    private int lastProcessedDay = -1;
    private int deferredRollDay = -1;   // 排程被上一个未完成事件阻塞时，记下已写日志的那一天
    // ── v2.1.0 分池双槽（语义 = lastRollDayByPeriod）────────────────
    private int dayPeriodRollDay = -1;
    private int nightPeriodRollDay = -1;
    private int deferredNightDay = -1;        // 夜晚池被阻塞时记下已写日志的那一天
    private EntityPlayerLocal hookedPlayer;   // InventoryChangedEvent 订阅对象
    private bool invHookAttached;
    private bool flushingRewards;             // 补发重入保护（AddItem 会再次触发 InventoryChangedEvent）
    private GameRandom rng;
    private float nextStatusRefresh;
    private bool idleStatusLogged;
    private float nextPeriodicSave;
    private bool disabledStatusCleared;
    private World trackedWorld;
    private EntityPlayerLocal trackedPlayer;
    private bool stateLoadAttempted;

    public RandomEventsManager(string cfgPath)
    {
        Config = new RandomEventsConfig(cfgPath);
        rng = GameRandomManager.Instance.CreateGameRandom((int)DateTime.Now.Ticks);
        RegisterEvents();
    }

    void RegisterEvents()
    {
        eventFactory["airdrop"] = new EventAirDrop();
        eventFactory["wandering_horde"] = new EventWanderingHorde();
        eventFactory["bounty"] = new EventBountyHunt();
        eventFactory["hunting"] = new EventHuntingSeason();
        eventFactory["lucky"] = new EventLuckyBuff();
        eventFactory["fog"] = new EventFogNight();
        eventFactory["sale"] = new EventTraderSale();
        eventFactory["treasure"] = new EventBuriedTreasure();
        eventFactory["raid"] = new EventNightRaid();
        eventFactory["vehicle"] = new EventAbandonedVehicle();
        // 旧档兼容：委托日不再进入任何抽签池（委托改由静默通道每日下发），保留注册只为恢复旧档里正在跑的事件
        eventFactory["contract_day"] = new EventContractDay();
        // v2.1.0 新增：白天池 9 个「被动增益日」（引擎效果由 buffs.xml 的 passive_effect 承担）
        eventFactory["harvest_day"] = new EventHarvestDay();
        eventFactory["loot_day"] = new EventLootDay();
        eventFactory["ore_day"] = new EventOreDay();
        eventFactory["scavenger_day"] = new EventScavengerDay();
        eventFactory["barter_day"] = new EventBarterDay();
        eventFactory["exp_day"] = new EventExpDay();
        eventFactory["stamina_day"] = new EventStaminaDay();
        eventFactory["blood_hunt"] = new EventBloodHunt();
        eventFactory["stealth_day"] = new EventStealthDay();
        // v2.1.0 新增：夜晚池第 3 个事件
        eventFactory["night_pack"] = new EventNightPack();
    }

    // 限时事件：按各自原有规则结束（商人特价日 / 狩猎季 / 幸运增益 / 夜袭时段 / 浓雾夜）
    // 其余为目标型事件：按天排程，铺到当天结束；有明确完成判据的可提前结束（IRandomEventGoal）
    static readonly HashSet<string> TimedEvents = new HashSet<string>
    {
        "sale", "hunting", "lucky", "raid", "fog", "night_pack"
    };

    // ── 分池归属（v2.1.0）──────────────────────────────────────
    // 夜晚池 = 浓雾之夜 / 夜袭警报 / 夜行尸潮；白天池 = 其余 17 个。contract_day 两个池都不进。
    static readonly HashSet<string> NightPool = new HashSet<string> { "fog", "raid", "night_pack" };

    public static bool IsNightPool(string id) => NightPool.Contains(id);

    // 池归属：返回 "day" / "night"；contract_day 及其它未纳入池的事件返回 null
    public static string PoolOf(string id)
    {
        if (id == null) return null;
        if (NightPool.Contains(id)) return "night";
        // v2.5.4：委托日回到白天池 —— 用户规则「委托只在当日是委托日时给」。
        // 抽到 contract_day 的那天才下发委托；没抽到就在当天把残留委托清掉。
        if (id == "contract_day") return "day";
        if (id == "none") return null;
        return "day";
    }

    // 分时段事件：只在某个时段内发生，播报写「（本时段发生）」；其余跨整天写「（全天发生）」
    static readonly HashSet<string> PeriodOnly = new HashSet<string> { "lucky", "raid", "fog", "night_pack" };

    public static bool IsPeriodEvent(string id) => PeriodOnly.Contains(id);

    // 玩家可见文案后缀（不含具体时刻）
    public static string PeriodTag(string id) => IsPeriodEvent(id) ? "（本时段发生）" : "（全天发生）";

    public bool IsTimedEvent(string id) => TimedEvents.Contains(id);

    // 天亮 / 天黑时刻：直接读引擎 World.DawnHour / World.DuskHour（V2.6 AC:311516/311518）。
    // 这两个字段由 GameUtils.CalcDuskDawnHours(GameStats.DayLightLength) 在换日时重算（AC:316229），
    // 所以玩家在游戏设置里改「日照时长」会自动跟随；拿不到时才退回 6 / 22 兜底。
    public static int DawnHourOf(World world) => world != null ? Mathf.Clamp(world.DawnHour, 0, 23) : 6;
    public static int DuskHourOf(World world) => world != null ? Mathf.Clamp(world.DuskHour, 1, 24) : 22;

    // 当前游戏日的 tick 结束点（次日 00:00），即「当天结束」
    public static long DayEndTime(long now)
    {
        return (long)GameUtils.DaysToWorldTime(GameUtils.WorldTimeToDays((ulong)now) + 1);
    }

    // 事件终点：限时事件 = now + 自身时长；目标型 = 当天结束（至少留 600 tick，避免深夜开始即结束）
    public long EndTimeFor(string id, long now, long defaultTicks)
    {
        if (IsTimedEvent(id)) return now + defaultTicks;
        return Math.Max(DayEndTime(now), now + 600L);
    }

    // 还在跑（未到当天结束）的非限时事件会阻塞**同一池**的下一次排程。
    // 跨池互不阻塞：否则白天事件一路铺到次日 00:00，夜晚池永远抽不到签（v2.1.0 修正）
    public bool HasBlockingEvent(long now) => HasBlockingEventInPool(now, "day") || HasBlockingEventInPool(now, "night");

    public bool HasBlockingEventInPool(long now, string pool)
    {
        foreach (var kv in running)
        {
            var rec = kv.Value;
            if (rec.cleanupOnly || IsTimedEvent(rec.id) || rec.endDayTime <= now) continue;
            if (PoolOf(rec.id) == pool) return true;
        }
        return false;
    }

    public void OnGameUpdate()
    {
        try
        {
            var world = WorldRef();
            var player = world?.GetPrimaryPlayer();
            if (world == null || player == null)
            {
                if (trackedWorld != null) SuspendForWorldUnload();
                return;
            }
            if (!ReferenceEquals(world, trackedWorld))
            {
                if (trackedWorld != null) SuspendForWorldUnload();
                trackedWorld = world;
                trackedPlayer = player;
                StatePath = null;
                stateLoadAttempted = false;
                lastProcessedDay = -1;
                deferredRollDay = -1;
                disabledStatusCleared = false;
            }
            trackedPlayer = player;
            AttachInventoryHook(player);
            EnsureStateLoaded();
            if (!Config.Enabled)
            {
                ProcessDisabledCleanup(player);
                return;
            }
            disabledStatusCleared = false;

            ulong time = world.GetWorldTime();
            int day = GameUtils.WorldTimeToDays(time);

            // ── 分池双槽判定（v2.1.0）───────────────────────────────
            // 昼夜只认引擎 World.IsDaytime()（AC:313194 = !IsDark()，阈值取 DawnHour/DuskHour），
            // 绝不按小时数自算。白天池与夜晚池各一个槽，同一天同一时段只抽一次；
            // 槽值随状态存档持久化 ⇒ 反复进出世界不会重复抽签。
            bool isDaytime = world.IsDaytime();
            int slotRollDay = isDaytime ? dayPeriodRollDay : nightPeriodRollDay;
            if (slotRollDay != day)
            {
                string pool = isDaytime ? "day" : "night";
                if (HasBlockingEventInPool((long)time, pool))
                {
                    int deferMark = isDaytime ? deferredRollDay : deferredNightDay;
                    if (deferMark != day)
                    {
                        if (isDaytime) deferredRollDay = day; else deferredNightDay = day;
                        XinLog.Info($"第{day}天{(isDaytime ? "白天池" : "夜晚池")}：同池上一个非限时事件尚未完成（或未到当天结束），本次抽签顺延");
                        Diary(string.Format("[第{0}天] {1}排程顺延：同池上一个非限时事件未完成", day, isDaytime ? "白天池" : "夜晚池"));
                    }
                }
                else
                {
                    if (isDaytime) dayPeriodRollDay = day; else nightPeriodRollDay = day;
                    lastProcessedDay = day;
                    RollForToday(world, player, day, time, isDaytime);
                    SaveState();
                }
            }

            ProcessPending(world, player, day, time);
            TryDeliverContracts(world, player, day, time);

            if (running.Count > 0)
            {
                var finished = new List<IRandomEvent>();
                var cleanupFinished = new List<IRandomEvent>();
                foreach (var kv in running.ToList())
                {
                    if (kv.Value.cleanupOnly)
                    {
                        kv.Key.Terminate(this);
                        if (IsCleanupComplete(kv.Key)) cleanupFinished.Add(kv.Key);
                    }
                    else if (!kv.Key.Update(this) || (kv.Key is IRandomEventGoal g && g.IsGoalCompleted(this)))
                        finished.Add(kv.Key);
                }
                foreach (var ev in finished) EndEvent(ev, world);
                foreach (var ev in cleanupFinished) CompleteEvent(ev);
                if (finished.Count > 0 || cleanupFinished.Count > 0) SaveState();
            }

            RefreshEventStatuses(player, time);
            if (running.Count > 0 && Time.realtimeSinceStartup >= nextPeriodicSave)
            {
                nextPeriodicSave = Time.realtimeSinceStartup + 15f;
                foreach (var kv in running) kv.Value.data = kv.Key.SerializeData();
                SaveState();
            }
        }
        catch (Exception e)
        {
            XinLog.Err($"调度异常: {e}");
        }
    }

    void ProcessDisabledCleanup(EntityPlayerLocal player)
    {
        bool changed = false;
        foreach (var kv in running.ToList())
        {
            if (!kv.Value.cleanupOnly)
            {
                kv.Value.cleanupOnly = true;
                RemoveEventStatus(kv.Key, player);
                changed = true;
            }
            kv.Key.Terminate(this);
            kv.Value.data = kv.Key.SerializeData();
            if (IsCleanupComplete(kv.Key)) { CompleteEvent(kv.Key); changed = true; }
        }
        if (changed) SaveState();
        if (!disabledStatusCleared)
        {
            ClearEventStatusBuffs(player);
            disabledStatusCleared = true;
        }
    }

    public void OnGameShutdown()
    {
        SuspendForWorldUnload();
    }

    void SuspendForWorldUnload()
    {
        try
        {
            foreach (var kv in running) kv.Value.data = kv.Key.SerializeData();
            if (StatePath != null) SaveState();
            if (trackedPlayer != null) ClearEventStatusBuffs(trackedPlayer);
        }
        catch (Exception e)
        {
            XinLog.Err($"世界卸载保存异常: {e.Message}");
        }
        // 只保存事件数据，不 Terminate：实体和箱体随世界存档保留，重进后恢复。
        running.Clear();
        DetachInventoryHook();
        StatePath = null;
        stateLoadAttempted = false;
        lastProcessedDay = -1;
        deferredRollDay = -1;
        deferredNightDay = -1;
        dayPeriodRollDay = -1;
        nightPeriodRollDay = -1;
        contractDeliveredDay = -1;
        trackedWorld = null;
        trackedPlayer = null;
        nextStatusRefresh = 0f;
        nextPeriodicSave = 0f;
        disabledStatusCleared = false;
    }

    void EnsureStateLoaded()
    {
        if (stateLoadAttempted) return;
        stateLoadAttempted = true;
        StatePath = GetStatePath();
        State = new RandomEventsState();
        if (StatePath == null)
        {
            XinLog.Warn($"无法定位当前存档目录，本世界禁用随机事件持久化");
            return;
        }
        try
        {
            if (File.Exists(StatePath))
                State = JsonConvert.DeserializeObject<RandomEventsState>(File.ReadAllText(StatePath)) ?? new RandomEventsState();
        }
        catch (Exception e)
        {
            string backup = StatePath + ".bak";
            try
            {
                if (File.Exists(backup))
                {
                    State = JsonConvert.DeserializeObject<RandomEventsState>(File.ReadAllText(backup)) ?? new RandomEventsState();
                    XinLog.Warn($"主状态损坏，已从备份恢复: {e.Message}");
                }
                else
                {
                    XinLog.Err($"状态读取失败且没有备份: {e.Message}");
                    State = new RandomEventsState();
                }
            }
            catch (Exception be)
            {
                XinLog.Err($"状态备份也无法读取: {be.Message}");
                State = new RandomEventsState();
            }
        }
        if (State.cooldowns == null) State.cooldowns = new Dictionary<string, int>();
        if (State.active == null) State.active = new List<ActiveEventData>();
        lastProcessedDay = State.lastRollDay;
        // 分池双槽：旧 json 缺新字段 ⇒ 反序列化为 -1 ⇒ 视为该时段当天未抽（向后兼容）
        dayPeriodRollDay = State.dayPeriodRollDay;
        nightPeriodRollDay = State.nightPeriodRollDay;
        if (State.pendingRewards == null) State.pendingRewards = new List<PendingReward>();
        if (State.pendingRewards.Count > 0)
            XinLog.Info($"恢复满包暂存奖励 {State.pendingRewards.Count} 条（腾出空间后自动补入）");
        LogLocalizationProbe();
        // 恢复活跃事件
        RestoreActiveEvents();
    }

    // 本地化自检：进世界首帧打印一次新事件的中文名。键缺失会直接暴露（v2.1.0 修复「事件说明是英文」）
    void LogLocalizationProbe()
    {
        try
        {
            string[] probe = { "harvest_day", "loot_day", "ore_day", "scavenger_day", "barter_day", "exp_day", "stamina_day", "blood_hunt", "stealth_day", "night_pack", "fog", "raid" };
            var sb = new System.Text.StringBuilder();
            int missing = 0;
            foreach (var id in probe)
            {
                string nm = EventDisplayName(id);
                if (nm == id) missing++;
                sb.Append(id).Append('=').Append(nm == id ? "缺失" : nm).Append("  ");
            }
            XinLog.Info($"本地化自检（进世界首帧）：{sb}");
            if (missing > 0)
                XinLog.Warn($"{missing} 个事件名键未命中，界面会显示 id：检查 Config\\Localization.txt 的 xin_event_*_name 行");
        }
        catch { }
    }

    void RestoreActiveEvents()
    {
        running.Clear();
        foreach (var rec in State.active.ToList())
        {
            if (rec == null || string.IsNullOrEmpty(rec.id))
            {
                State.active.Remove(rec);
                continue;
            }
            if (eventFactory.TryGetValue(rec.id, out var ev))
            {
                try { ev.DeserializeData(rec.data ?? "{}"); }
                catch { }
                running[ev] = rec;
                XinLog.Info($"恢复事件: {rec.id}");
            }
            else
            {
                // 孤儿数据清理
                State.active.Remove(rec);
                XinLog.Warn($"清理孤儿事件数据: {rec.id}");
            }
        }
    }

    string GetStatePath()
    {
        try
        {
            string dir = GameIO.GetSaveGameDir();
            if (!string.IsNullOrEmpty(dir))
                return Path.Combine(dir, "RandomEvents.json");
        }
        catch (Exception e)
        {
            XinLog.Warn($"定位存档目录失败: {e.Message}");
        }
        // 不用全局共享文件兜底，避免不同存档互相串事件/冷却。
        return null;
    }

    public void SaveState()
    {
        if (StatePath == null) return;
        try
        {
            State.lastRollDay = lastProcessedDay;   // 旧字段只写不读，保留给回滚版本
            State.dayPeriodRollDay = dayPeriodRollDay;
            State.nightPeriodRollDay = nightPeriodRollDay;
            string json = JsonConvert.SerializeObject(State, Formatting.Indented);
            string temp = StatePath + ".tmp";
            string backup = StatePath + ".bak";
            File.WriteAllText(temp, json);
            if (File.Exists(StatePath))
            {
                try { File.Replace(temp, StatePath, backup); }
                catch
                {
                    File.Copy(StatePath, backup, true);
                    File.Copy(temp, StatePath, true);
                    File.Delete(temp);
                }
            }
            else File.Move(temp, StatePath);
        }
        catch (Exception e)
        {
            XinLog.Err($"状态保存失败: {e.Message}");
        }
    }

    // 事件日记：与 RandomEvents.json 同目录的 RandomEvents.log，人类可读、逐日追加
    void Diary(string line)
    {
        if (StatePath == null) return;
        try
        {
            string dir = Path.GetDirectoryName(StatePath);
            if (string.IsNullOrEmpty(dir)) return;
            File.AppendAllText(Path.Combine(dir, "RandomEvents.log"), line + Environment.NewLine);
        }
        catch (Exception e)
        {
            XinLog.Warn($"事件日记写入失败: {e.Message}");
        }
    }

    // 供事件实现写事件日记（决策 / 任务完成 / 目标完成都落在同一个 RandomEvents.log）
    public void DiaryLine(string line) => Diary(line);

    void RollForToday(World world, EntityPlayerLocal player, int day, ulong time, bool isDayPool)
    {
        string pool = isDayPool ? "day" : "night";
        string poolName = isDayPool ? "白天" : "夜晚";
        int poolDefaultWeight = isDayPool ? Config.DayEventWeight : Config.NightEventWeight;
        int noneWeight = isDayPool ? Config.DayNoneWeight : Config.NightNoneWeight;
        XinLog.Info($"第{day}天 {poolName}池抽签");
        Diary(string.Format("[第{0}天] {1}池抽签：无事权重 {2}，事件默认权重 {3}", day, poolName, noneWeight, poolDefaultWeight));
        var ai = world.GetAIDirector();
        var bm = ai?.BloodMoonComponent;

        // a) 血月黑名单
        if (Config.BloodMoonBlacklist && bm != null)
        {
            bool todayBM = bm.bmDay == day || bm.BloodMoonActive;
            bool yesterdayBM = bm.bmDayLast == day - 1 || bm.bmDay == day - 1;
            if (todayBM || yesterdayBM)
            {
                XinLog.Info($"第{day}天：血月黑名单命中，按例行全天安排处理");
                ScheduleNoEvent(day, "血月黑名单（今日或昨日血月）", isDayPool);
                return;
            }
        }

        // b) 不再使用概率门：「无事发生」（id=none）是抽签池里的正式条目，
        //    它的权重就是「今天没有随机事件」的概率，抽签保持单次、可解释。

        // c/d) 按每日上限抽选；同一事件同一天不重复，冷却与开关逐次过滤。
        if (Config.MaxEventsPerDay <= 0)
        {
            XinLog.Info($"第{day}天：MaxEventsPerDay={Config.MaxEventsPerDay}，今日不排事件");
            return;
        }
        {
            var candidates = new List<KeyValuePair<string, int>>();
            foreach (var kv in eventFactory)
            {
                // 分池过滤：只累加本池事件的权重；contract_day 等未归池事件永远不进候选
                if (PoolOf(kv.Key) != pool) continue;
                if (!Config.IsEventEnabled(kv.Key) || IsOnCooldown(kv.Key, day)) continue;
                if (running.Keys.Any(e => e.Id == kv.Key)) continue;
                RandomEventsConfig.EventCfg ecfg = Config.GetEvent(kv.Key);
                int w = ecfg != null ? ecfg.ResolveWeight(poolDefaultWeight) : poolDefaultWeight;
                candidates.Add(new KeyValuePair<string, int>(kv.Key, w));
            }
            // 「无事发生」与真实事件同等地位进入池子；权重取本池的 NoneWeight
            if (Config.IsEventEnabled("none") && Config.GetEvent("none") != null)
                candidates.Add(new KeyValuePair<string, int>("none", noneWeight));
            if (candidates.Count == 0)
            {
                XinLog.Info($"第{day}天：无可用事件（全冷却或全关）");
                return;
            }

            int total = candidates.Sum(c => c.Value);
            int roll = rng.RandomRange(0, total);
            string picked = candidates[candidates.Count - 1].Key;
            int acc = 0;
            foreach (var c in candidates)
            {
                acc += c.Value;
                if (roll < acc) { picked = c.Key; break; }
            }

            // 「无事发生」：占满当天，按例行全天安排走完，不触发任何事件
            if (picked == "none")
            {
                ScheduleNoEvent(day, "抽签抽中「无事发生」", isDayPool);
                return;
            }

            // 决策：全天型事件抽中即生效（文案写「（全天发生）」就必须当场开始，
            // 否则玩家看完预告却发现状态栏仍是「待命」）；分时段事件仍按槽位时刻开始。
            long startTime;
            long announceTime;
            bool shifted = false;
            if (!IsPeriodEvent(picked))
            {
                startTime = (long)time + 60L;    // 1 秒缓冲，避免同一帧里既预告又启动
                announceTime = (long)time;
            }
            else
            {
                int sh, sm;
                PickStartHourMinute(picked, out sh, out sm);
                startTime = (long)GameUtils.DayTimeToWorldTime(day, sh, sm);
                long leadTicks = Math.Max(0L, (long)Config.NotifyLeadMinutes * 1000L / 60L);
                if (startTime <= (long)time + leadTicks)
                {
                    // 玩家在槽位时间之后才进游戏：顺延，保证仍有完整的预告提前量
                    startTime = (long)time + Math.Max(leadTicks, 300L);
                    shifted = true;
                }
                announceTime = startTime - leadTicks;
            }
            State.pending = new PendingEvent
            {
                id = picked,
                day = day,
                pool = pool,
                startTime = startTime,
                announceTime = announceTime,
                announced = false
            };
            LogSchedule(picked, day, startTime, announceTime, shifted);
            Diary(string.Format("[第{0}天] 今日随机事件：{1}（{2}），发生 {3}，预告 {4}",
                day, picked, EventDisplayName(picked), TimeText(startTime), TimeText(announceTime)));
        }
    }

    // ── 事件时间槽：什么时间段发生什么事件（自定，抽查时在槽内随机具体时刻） ──
    static readonly Dictionary<string, int[]> EventSlots = new Dictionary<string, int[]>
    {
        { "hunting",         new[] { 6, 10 } },   // 清晨：动物最活跃
        { "sale",            new[] { 8, 12 } },   // 上午：商人营业
        { "treasure",        new[] { 8, 16 } },   // 白天：适合寻宝
        { "airdrop",         new[] { 9, 18 } },   // 白天：空投
        { "vehicle",         new[] { 9, 17 } },   // 白天：路边残车
        { "lucky",           new[] { 7, 20 } },   // 白天任意
        { "wandering_horde", new[] { 10, 18 } },  // 白天：尸群游荡
        { "bounty",          new[] { 12, 20 } },  // 下午到傍晚：精英出动
        { "fog",             new[] { 21, 23 } },  // 夜间：浓雾
        { "raid",            new[] { 22, 23 } },  // 夜间：22:00 固定
        // v2.1.0 白天池新增 9 个「被动增益日」：白天开局即生效，覆盖一整天
        { "harvest_day",     new[] { 6, 10 } },
        { "loot_day",        new[] { 6, 10 } },
        { "ore_day",         new[] { 6, 10 } },
        { "scavenger_day",   new[] { 6, 10 } },
        { "barter_day",      new[] { 8, 12 } },   // 商人营业时段
        { "exp_day",         new[] { 6, 12 } },
        { "stamina_day",     new[] { 6, 12 } },
        { "blood_hunt",      new[] { 6, 12 } },
        { "stealth_day",     new[] { 6, 12 } },
        { "night_pack",      new[] { 22, 24 } },  // 夜晚池：入夜即刷
        { "contract_day",    new[] { 6, 9 } }     // 旧档兼容（已不进池）
    };

    static readonly Dictionary<string, string> EventNameKeys = new Dictionary<string, string>
    {
        { "airdrop", "xin_event_name_airdrop" },
        { "wandering_horde", "xin_event_name_horde" },
        { "bounty", "xin_event_name_bounty" },
        { "hunting", "xin_event_name_hunting" },
        { "lucky", "xin_event_name_lucky" },
        { "fog", "xin_event_name_fog" },
        { "sale", "xin_event_name_sale" },
        { "treasure", "xin_event_name_treasure" },
        { "raid", "xin_event_name_raid" },
        { "vehicle", "xin_event_name_vehicle" },
        { "contract_day", "xin_event_name_contract" },
        // v2.1.0 新事件的键名与 Config\\Localization.txt / buffs.xml 的 name_key 逐字一致
        { "harvest_day", "xin_event_harvest_day_name" },
        { "loot_day", "xin_event_loot_day_name" },
        { "ore_day", "xin_event_ore_day_name" },
        { "scavenger_day", "xin_event_scavenger_day_name" },
        { "barter_day", "xin_event_barter_day_name" },
        { "exp_day", "xin_event_exp_day_name" },
        { "stamina_day", "xin_event_stamina_day_name" },
        { "blood_hunt", "xin_event_blood_hunt_name" },
        { "stealth_day", "xin_event_stealth_day_name" },
        { "night_pack", "xin_event_night_pack_name" },
        { "none", "xin_event_name_none" }
    };

    // 事件说明文案键：11 个事件统一 5 段结构（简介/触发/地点/达成/收益），文案在 Localization.txt
    static readonly Dictionary<string, string> EventDescKeys = new Dictionary<string, string>
    {
        { "airdrop", "xin_event_airdrop_desc" },
        { "wandering_horde", "xin_event_horde_desc" },
        { "bounty", "xin_event_bounty_desc" },
        { "hunting", "xin_event_hunting_desc" },
        { "lucky", "xin_event_lucky_desc" },
        { "fog", "xin_event_fog_desc" },
        { "sale", "xin_event_sale_desc" },
        { "treasure", "xin_event_treasure_desc" },
        { "raid", "xin_event_raid_desc" },
        { "vehicle", "xin_event_vehicle_desc" },
        { "contract_day", "xin_event_contract_desc" },
        { "harvest_day", "xin_event_harvest_day_desc" },
        { "loot_day", "xin_event_loot_day_desc" },
        { "ore_day", "xin_event_ore_day_desc" },
        { "scavenger_day", "xin_event_scavenger_day_desc" },
        { "barter_day", "xin_event_barter_day_desc" },
        { "exp_day", "xin_event_exp_day_desc" },
        { "stamina_day", "xin_event_stamina_day_desc" },
        { "blood_hunt", "xin_event_blood_hunt_desc" },
        { "stealth_day", "xin_event_stealth_day_desc" },
        { "night_pack", "xin_event_night_pack_desc" }
    };

    public string EventDesc(string id)
    {
        string key;
        if (!EventDescKeys.TryGetValue(id, out key)) return "";
        string text = Localization.Get(key);
        return string.IsNullOrEmpty(text) || text == key ? "" : text;
    }

    // 统一时限文本：按天排程的事件给「当天结束」，限时事件给具体时刻
    public string NoticeTime(long endTime)
    {
        var world = WorldRef();
        long now = world != null ? (long)world.GetWorldTime() : endTime;
        if (endTime <= DayEndTime(now)) return "当天结束（次日 00:00）";
        return "至 " + TimeText(endTime);
    }

    // 统一「事件说明」块：所有事件都用同一套 5 段结构 + 本次地点/时限，落日志与事件日记
    public void PublishEventNotice(string id, string placeText, string timeText)
    {
        var world = WorldRef();
        int day = world != null ? GameUtils.WorldTimeToDays(world.GetWorldTime()) : 0;
        string name = EventDisplayName(id);
        string desc = EventDesc(id);
        string body = string.IsNullOrEmpty(desc) ? "（缺说明文案）" : desc;
        string tag = "[" + XinRandomEventsInit.ModTag + "] ";
        Log.Out(tag + "===== 事件说明：" + name + "（" + id + "）=====");
        Log.Out(tag + "简介/触发/地点/达成/收益 : " + body);
        Log.Out(tag + "本次地点 : " + placeText);
        Log.Out(tag + "本次时限 : " + timeText);
        Log.Out(tag + "================================");
        Diary(string.Format("[第{0}天] 事件说明「{1}」：{2}｜本次地点：{3}｜本次时限：{4}",
            day, name, body, placeText, timeText));
    }

    public string EventDisplayName(string id)
    {
        string key;
        if (!EventNameKeys.TryGetValue(id, out key)) return id;
        string name = Localization.Get(key);
        return string.IsNullOrEmpty(name) || name == key ? id : name;
    }

    void PickStartHourMinute(string id, out int hour, out int minute)
    {
        int minH = 6, maxH = 22;
        int[] slot;
        if (EventSlots.TryGetValue(id, out slot)) { minH = slot[0]; maxH = slot[1]; }
        if (id == "raid") { hour = 22; minute = 0; return; }
        int spanMinutes = Math.Max(1, (maxH - minH) * 60);
        int m = rng.RandomRange(0, spanMinutes);
        hour = minH + m / 60;
        minute = m % 60;
    }

    static readonly Dictionary<string, long> EventDurationTicks = new Dictionary<string, long>
    {
        { "airdrop", 24000L }, { "wandering_horde", 24000L }, { "hunting", 24000L },
        { "fog", 24000L }, { "sale", 24000L },
        { "bounty", 48000L }, { "treasure", 48000L }, { "vehicle", 48000L }
    };

    string SlotText(string id)
    {
        if (id == "none") return "全天（无事发生，例行安排）";
        if (id == "raid") return "22:00 固定（事件内部 22:00→次日04:00）";
        int[] slot;
        if (EventSlots.TryGetValue(id, out slot))
            return string.Format("{0:00}:00 - {1:00}:00 内随机", slot[0], slot[1]);
        return "06:00 - 22:00 内随机";
    }

    string EndText(string id, long startTime)
    {
        int d0 = GameUtils.WorldTimeToDays((ulong)startTime);
        if (id == "raid") return "次日 04:00（事件内部固定时段）";
        if (id == "lucky")
        {
            long le = startTime + RealSecondsToWorldTicks(720f);
            return TimeText(le) + "（720 现实秒）";
        }
        if (!IsTimedEvent(id)) return "当天结束 00:00（按天排程）";
        long dur;
        if (!EventDurationTicks.TryGetValue(id, out dur)) return "由事件自身决定";
        long end = startTime + dur;
        int d1 = GameUtils.WorldTimeToDays((ulong)end);
        return string.Format("{0}{1}（{2} 游戏日）", d1 == d0 ? "当天 " : "次日 ", TimeText(end), dur / 24000L);
    }

    // 例行日：「无事发生」占满一整天，按常规流程执行，只在定点做一次提示
    void ScheduleNoEvent(int day, string reason, bool isDayPool)
    {
        // 无事条目按池分时段：白天池从「天亮/睡醒」起算，夜晚池从「入夜」起算（两者都读引擎 DawnHour/DuskHour）
        var world = WorldRef();
        int hStart = isDayPool ? DawnHourOf(world) : DuskHourOf(world);
        long noneStart = (long)GameUtils.DayTimeToWorldTime(day, hStart, 0);
        long noneAnnounce = noneStart;   // 醒来/入夜立刻提示，不再拖到固定钟点
        State.pending = new PendingEvent
        {
            id = "none",
            day = day,
            pool = isDayPool ? "day" : "night",
            startTime = noneStart,
            announceTime = noneAnnounce,
            announced = false
        };
        LogSchedule("none", day, noneStart, noneAnnounce, false);
        if (!string.IsNullOrEmpty(reason))
            Log.Out("[" + XinRandomEventsInit.ModTag + "] 例行日原因：" + reason);
        Diary(string.Format("[第{0}天] 今日无随机事件（本时段）｜{1}", day,
            string.IsNullOrEmpty(reason) ? "例行安排" : reason));
        SaveState();
    }

    // 每天的决策结果打成一张日程表写进日志（不对玩家通知）
    void LogSchedule(string id, int day, long startTime, long announceTime, bool shifted)
    {
        RandomEventsConfig.EventCfg cfg = Config.GetEvent(id);
        string tag = "[" + XinRandomEventsInit.ModTag + "] ";
        Log.Out(tag + "===== 第" + day + "天 随机事件日程 =====");
        string disp = EventDisplayName(id);
        if (disp == id)
            XinLog.Warn($"事件名本地化缺失：id={id} 的 Localization 键未命中，界面会显示 id（检查 Config\\Localization.txt 的 xin_event_*_name 行）");
        Log.Out(tag + "抽中事件 : " + id + "（" + disp + "）");
        if (id == "none")
        {
            // 时段归属只看待办条目记录的池（绝不按小时数自算昼夜）
            var w = WorldRef();
            int dh = DawnHourOf(w), dk = DuskHourOf(w);
            bool daySlot = !(State.pending != null && State.pending.pool == "night");
            Log.Out(tag + "发生时间 : " + (daySlot ? string.Format("{0:00}:00（天亮） - 入夜", dh) : string.Format("{0:00}:00（入夜） - 次日 {1:00}:00（天亮）", dk, dh)) + "（例行安排，不触发任何事件）");
            Log.Out(tag + "结束时间 : " + (daySlot ? string.Format("{0:00}:00（入夜）", dk) : string.Format("次日 {0:00}:00", dh)));
            Log.Out(tag + "预告时间 : " + TimeText(announceTime) + "（提示「今日无随机事件（本时段）」）");
        }
        else
        {
            Log.Out(tag + "发生时间 : " + TimeText(startTime) + (shifted ? "（原槽位已过，已顺延）" : ""));
            Log.Out(tag + "结束时间 : " + EndText(id, startTime));
            Log.Out(tag + "预告时间 : " + TimeText(announceTime) + "（提前 " + Config.NotifyLeadMinutes + " 游戏分钟）");
        }
        int shownWeight = id == "none"
            ? (State.pending != null && State.pending.pool == "night" ? Config.NightNoneWeight : Config.DayNoneWeight)
            : (cfg != null ? cfg.ResolveWeight(cfg.Weight > 0 ? cfg.Weight : (IsNightPool(id) ? Config.NightEventWeight : Config.DayEventWeight)) : 0);
        Log.Out(tag + "槽位/权重: " + SlotText(id) + "；权重 " + shownWeight + "；冷却 " + Config.SameEventCooldownDays + " 天");
        Log.Out(tag + "================================");
    }

    string TimeText(long worldTime)
    {
        int h = GameUtils.WorldTimeToHours((ulong)worldTime);
        int m = GameUtils.WorldTimeToMinutes((ulong)worldTime);
        return string.Format("{0:00}:{1:00}", h, m);
    }

    // 每天例行检查：到预告点就预告，到开始点才真正启动
    void ProcessPending(World world, EntityPlayerLocal player, int day, ulong time)
    {
        var p = State.pending;
        if (p == null) return;
        long now = (long)time;

        // 「无事发生」：只做一次"今日正常"提示，当天结束自动清除，不启动任何事件
        if (p.id == "none")
        {
            if (p.day != day)
            {
                XinLog.Info($"第{p.day}天为「无事发生」例行日，日程结束");
                State.pending = null;
                SaveState();
                return;
            }
            if (!p.announced && now >= p.announceTime)
            {
                p.announced = true;
                XinLog.Info($"预告已发出：第{p.day}天「无事发生」，按例行全天安排执行");
                // 夜晚池「无事」默认静默（八成夜晚都无事，每夜弹窗是骚扰）；cfg NightNoneToast=1 才提示
                if (p.pool != "night" || Config.NightNoneToast)
                    Toast(player, "今日无随机事件（本时段）");
                SaveState();
            }
            return;
        }

        if (p.day != day)
        {
            if (now >= p.startTime)
            {
                XinLog.Info($"第{p.day}天的待办事件 {p.id}（计划 {TimeText(p.startTime)}）已过期，作废");
                State.pending = null;
                SaveState();
            }
            return;
        }

        if (now >= p.startTime)
        {
            // 玩家正在执行商人任务 → 不启动任何新的随机事件（悬赏/委托/寻宝都算任务），等交完再开
            if (REQuests.HasTraderQuest(player))
            {
                if (!p.deferredByTrader)
                {
                    p.deferredByTrader = true;
                    XinLog.Info($"玩家正在执行商人任务：{p.id}（计划 {TimeText(p.startTime)}）顺延启动，不做任务叠加");
                    // v2.1.0：默认不弹强制提示（QuietWhenTraderQuest=1）；该键改 0 才恢复旧 Toast（仅回滚用）
                    if (!Config.QuietWhenTraderQuest)
                        Toast(player, "你正在执行商人任务，随机事件「" + EventDisplayName(p.id) + "」等你交完再开始");
                    SaveState();
                }
                return;
            }
            p.deferredByTrader = false;
            StartPending(world, player, p);
            return;
        }

        long lead = Math.Max(0L, (long)Config.NotifyLeadMinutes * 1000L / 60L);
        long ann = p.announceTime > 0L ? p.announceTime : p.startTime - lead;
        if (!p.announced && now >= ann)
        {
            p.announced = true;
            XinLog.Info($"预告已发出：第{p.day}天 {TimeText(p.startTime)} 将发生 {p.id}（{EventDisplayName(p.id)}）");
            // v2.1.0：玩家可见文案只报事件名，不报时刻（时刻只留在日志与 RandomEvents.log）
            Toast(player, "今日事件：" + EventDisplayName(p.id) + PeriodTag(p.id));
            SaveState();
        }
    }

    void StartPending(World world, EntityPlayerLocal player, PendingEvent p)
    {
        State.pending = null;
        IRandomEvent ev;
        if (!eventFactory.TryGetValue(p.id, out ev))
        {
            XinLog.Warn($"事件 {p.id} 不在事件库中，忽略");
            SaveState();
            return;
        }
        var rec = new ActiveEventData { id = p.id, endDayTime = 0, data = "{}" };
        try
        {
            ev.DeserializeData("{}");
            ev.Start(this, player, rec);
        }
        catch (Exception e)
        {
            XinLog.Err($"事件 {p.id} 启动异常: {e}");
            SaveState();
            return;
        }
        if (rec.endDayTime <= (long)world.GetWorldTime())
        {
            XinLog.Warn($"事件 {p.id} 启动失败：不占用活跃槽位与冷却");
            SaveState();
            return;
        }
        rec.data = ev.SerializeData();
        running[ev] = rec;
        State.active.Add(rec);
        State.cooldowns[p.id] = p.day;
        XinLog.Info($"第{p.day}天 {TimeText((long)world.GetWorldTime())} 事件开始：{p.id}（{EventDisplayName(p.id)}）");
        Diary(string.Format("[第{0}天] 事件开始：{1}（{2}）", p.day, p.id, EventDisplayName(p.id)));
        SaveState();
    }

    bool IsOnCooldown(string id, int day)
    {
        if (State.cooldowns.TryGetValue(id, out int last))
            return day - last < Config.SameEventCooldownDays;
        return false;
    }

    bool IsCleanupComplete(IRandomEvent ev)
    {
        return !(ev is IRandomEventCleanupStatus status) || status.IsCleanupComplete(this);
    }

    void CompleteEvent(IRandomEvent ev)
    {
        if (!running.TryGetValue(ev, out var rec)) return;
        running.Remove(ev);
        State.active.Remove(rec);
        XinLog.Info($"事件清理完成: {rec.id}");
    }

    void EndEvent(IRandomEvent ev, World world)
    {
        var rec = running[ev];
        if (ev is IRandomEventGoal goal && goal.IsGoalCompleted(this))
        {
            XinLog.Info($"目标完成，事件提前结束：{rec.id}（{EventDisplayName(rec.id)}）");
            Diary(string.Format("[第{0}天] 目标完成，事件结束：{1}（{2}）",
                GameUtils.WorldTimeToDays(world.GetWorldTime()), rec.id, EventDisplayName(rec.id)));
        }
        rec.cleanupOnly = true;
        if (trackedPlayer != null) RemoveEventStatus(ev, trackedPlayer);
        ev.Terminate(this);
        rec.data = ev.SerializeData();
        SettleEventRewards(ev, rec);   // v2.1.0：事件结束统一结算 → 直入背包（幂等标记 settled）
        if (IsCleanupComplete(ev)) CompleteEvent(ev);
        else XinLog.Info($"事件行为已停止，等待区块加载清理: {rec.id}");
    }

    static string StatusCVar(string id) => ".xinEvent" + id.Replace("_", "") + "Remaining";

    string GetStatusBuffName(IRandomEvent ev)
    {
        // E5 直接使用实际幸运 buff 的原生 720 秒倒计时，不另加重复图标。
        if (ev.Id == "lucky") return null;
        return statusBuffs.TryGetValue(ev.Id, out string name) ? name : null;
    }

    void RefreshEventStatuses(EntityPlayerLocal player, ulong worldTime)
    {
        if (Time.realtimeSinceStartup < nextStatusRefresh) return;
        nextStatusRefresh = Time.realtimeSinceStartup + 1f;
        bool anyActive = false;
        foreach (var kv in running)
        {
            if (kv.Value.cleanupOnly) continue;
            anyActive = true;
            string buffName = GetStatusBuffName(kv.Key);
            if (string.IsNullOrEmpty(buffName)) continue;
            long ticksLeft = kv.Value.endDayTime - (long)worldTime;
            if (ticksLeft <= 0) continue;
            if (!player.Buffs.HasBuff(buffName))
                player.Buffs.AddBuff(buffName, player.entityId, false, false, 0f);
            player.Buffs.SetCustomVar(StatusCVar(kv.Key.Id), WorldTicksToRealSeconds(ticksLeft), false);
        }
        // 常驻状态项：无活跃事件时保留 HUD 上的「待命」条目，有事件时让位给事件条目
        bool hasIdle = player.Buffs.HasBuff(StatusIdleBuff);
        if (!anyActive && !hasIdle)
        {
            player.Buffs.AddBuff(StatusIdleBuff, player.entityId, false, false, 0f);
            if (!idleStatusLogged)
            {
                idleStatusLogged = true;
                XinLog.Info($"常驻状态条目已显示: buffXinEventStatus（左下 HUD 状态区）");
            }
        }
        else if (anyActive && hasIdle)
        {
            player.Buffs.RemoveBuff(StatusIdleBuff);
            XinLog.Info($"常驻状态条目让位给进行中的事件");
        }
    }

    void RemoveEventStatus(IRandomEvent ev, EntityPlayerLocal player)
    {
        string buffName = GetStatusBuffName(ev);
        if (string.IsNullOrEmpty(buffName)) return;
        if (player.Buffs.HasBuff(buffName)) player.Buffs.RemoveBuff(buffName);
        player.Buffs.RemoveCustomVar(StatusCVar(ev.Id));
    }

    void ClearEventStatusBuffs(EntityPlayerLocal player)
    {
        string[] buffNames = {
            "buffXinEventAirDrop", "buffXinEventWanderingHorde", "buffXinEventBounty",
            "buffXinEventHunting", "buffXinEventFog", "buffXinTraderSale",
            "buffXinEventTreasure", "buffXinEventRaid", "buffXinEventVehicle", "buffXinEventContract",
            "buffXinLuckyXP", "buffXinLuckyStamina", "buffXinLuckyMelee", "buffXinEventStatus"
        };
        foreach (string name in buffNames)
            if (player.Buffs.HasBuff(name)) player.Buffs.RemoveBuff(name);
        foreach (string id in statusBuffs.Keys)
            player.Buffs.RemoveCustomVar(StatusCVar(id));
        player.Buffs.RemoveCustomVar(EventTraderSale.DiscountCVar);
    }

    public static float WorldTicksToRealSeconds(long ticks)
    {
        int dayMinutes = Math.Max(1, GamePrefs.GetInt(EnumGamePrefs.DayNightLength));
        return Mathf.Max(0f, ticks * dayMinutes * 60f / 24000f);
    }

    public static long RealSecondsToWorldTicks(float seconds)
    {
        int dayMinutes = Math.Max(1, GamePrefs.GetInt(EnumGamePrefs.DayNightLength));
        return Math.Max(1L, (long)Math.Round(seconds * 24000f / (dayMinutes * 60f)));
    }

    // ---- 供事件使用的基础工具 ----

    public World WorldRef()
    {
        var gm = GameManager.Instance;
        return gm != null ? gm.World as World : null;
    }

    public GameRandom Rng => rng;

    public RandomEventsConfig.EventCfg EventCfg(string id) => Config.GetEvent(id);

    // 保存事件自定义数据
    public void SaveEventData(IRandomEvent ev)
    {
        if (running.TryGetValue(ev, out var rec))
            rec.data = ev.SerializeData();
        SaveState();
    }

    // toast 通知
    // ═══════════════════════════════════════════════════════════════
    //  v2.1.0 奖励直入背包（绝不落地）
    //  · 入包唯一入口 = EntityPlayerLocal.inventory.AddItem(ItemStack, out int slot)（AC:161992）
    //  · 满包判定 = Bag.IsFull()（AC:230440），入包失败写 pendingRewards，腾出空间自动补入
    //  · 幂等：ActiveEventData.settled + 队列唯一 key（事件 id + 天数 + 物品名 + 批次号）
    // ═══════════════════════════════════════════════════════════════
    public const int PendingRewardLimit = 400;

    private int contractDeliveredDay = -1;   // 委托静默通道：当天是否已下发

    public int CurDay()
    {
        var w = WorldRef();
        return w != null ? GameUtils.WorldTimeToDays(w.GetWorldTime()) : 0;
    }

    // 结算入口：事件在结束时把应得物品交给这里，一律入包
    public void SettleRewards(EntityPlayerLocal player, string evId, List<ItemStack> rewards)
    {
        if (player == null || rewards == null || rewards.Count == 0) return;
        int batch = 0;
        foreach (var stk in rewards)
        {
            if (stk == null || stk.itemValue == null || stk.itemValue.IsEmpty() || stk.count <= 0) continue;
            GiveOrStash(player, evId, stk, batch++);
        }
        SaveState();
    }

    public static List<ItemStack> ParseRewardSpec(string spec)
    {
        var list = new List<ItemStack>();
        if (string.IsNullOrEmpty(spec)) return list;
        foreach (var part in spec.Split(','))
        {
            var kv = part.Split(':');
            string name = kv[0].Trim();
            if (name.Length == 0) continue;
            int count = kv.Length > 1 && int.TryParse(kv[1], out int c) ? c : 1;
            ItemValue iv = ItemClass.GetItem(name);
            if (iv == null || iv.IsEmpty())
            {
                XinLog.Warn($"奖励物品 {name} 不存在，已跳过");
                continue;
            }
            list.Add(new ItemStack(iv, Math.Max(1, count)));
        }
        return list;
    }

    public string EventRewardSpec(string id)
    {
        var c = Config.GetEvent(id);
        return c != null ? c.Get("Reward", "") : "";
    }

    // 事件结束时统一结算：事件侧只声明奖励（cfg Reward=...），落地方式唯一由本方法决定
    public void SettleEventRewards(IRandomEvent ev, ActiveEventData rec)
    {
        if (ev == null || rec == null || rec.settled) return;   // rec.settled = 幂等标记
        if (ev.Id == "contract_day") return;                    // 委托日按件结算（见 EventContractDay.GrantReward）
        rec.settled = true;
        var p = WorldRef()?.GetPrimaryPlayer();
        string spec = EventRewardSpec(ev.Id);
        if (p == null || string.IsNullOrEmpty(spec)) return;
        SettleRewards(p, ev.Id, ParseRewardSpec(spec));
    }

    void GiveOrStash(EntityPlayerLocal player, string evId, ItemStack stk, int batch)
    {
        string name = stk.itemValue.ItemClass != null ? stk.itemValue.ItemClass.GetItemName() : stk.itemValue.ToString();
        int slot = -1;
        // 入包唯一入口（AC:161992）；返回 false 即「格数不够 = 满包」
        // 注：任务书写的 Bag.IsFull()（AC:230440）反编译核实落在 Party 类，不是背包 API，
        //     故满包判据改为 AddItem 返回 false —— 语义等价且不引错 API
        bool ok = player.inventory != null && player.inventory.AddItem(stk, out slot);
        if (ok)
        {
            XinLog.Info($"奖励已入包：{name} ×{stk.count}（来源 {evId}，格 {slot}）");
            Diary(string.Format("[第{0}天] 奖励入包：{1} ×{2}（来源 {3}）", CurDay(), name, stk.count, evId));
            return;
        }
        Toast(player, "背包已满，奖励已暂存，腾出空间后自动入库");
        XinLog.Info($"背包已满，奖励暂存：{name} ×{stk.count}（来源 {evId}）");
        EnqueuePendingReward(new PendingReward
        {
            item = name,
            count = stk.count,
            ev = evId,
            day = CurDay(),
            key = evId + "|" + CurDay() + "|" + name + "|" + batch
        });
    }

    void EnqueuePendingReward(PendingReward pr)
    {
        if (State.pendingRewards == null) State.pendingRewards = new List<PendingReward>();
        foreach (var e in State.pendingRewards) if (e.key == pr.key) return;   // 幂等
        if (State.pendingRewards.Count >= PendingRewardLimit)
        {
            State.pendingRewardDropped++;    // 保留最早条目，丢弃新条目并记账
            XinLog.Warn($"暂存队列已达上限 {PendingRewardLimit}，丢弃新条目（累计丢弃 {State.pendingRewardDropped}）");
            SaveState();
            return;
        }
        State.pendingRewards.Add(pr);
        XinLog.Info($"暂存奖励入队：{pr.item} ×{pr.count}（来源 {pr.ev}，第{pr.day}天，队列 {State.pendingRewards.Count} 条）");
        SaveState();
    }

    // 腾出空间后补发：每次 InventoryChangedEvent 触发一次
    public void FlushPendingRewards(EntityPlayerLocal player)
    {
        if (player == null || flushingRewards) return;
        var q = State.pendingRewards;
        if (q == null || q.Count == 0) return;
        flushingRewards = true;
        try
        {
            for (int i = q.Count - 1; i >= 0; i--)
            {
                var pr = q[i];
                ItemValue iv = ItemClass.GetItem(pr.item);
                if (iv == null || iv.IsEmpty())
                {
                    q.RemoveAt(i);
                    XinLog.Warn($"暂存奖励物品 {pr.item} 已不存在，条目移除");
                    continue;
                }
                int slot = -1;
                bool ok = player.inventory != null && player.inventory.AddItem(new ItemStack(iv, Math.Max(1, pr.count)), out slot);
                if (!ok) continue;
                q.RemoveAt(i);
                XinLog.Info($"暂存奖励已补入：{pr.item} {pr.count} 来源 {pr.ev}");
                Diary(string.Format("[第{0}天] 暂存奖励已补入：{1} ×{2} 来源 {3}", CurDay(), pr.item, pr.count, pr.ev));
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"暂存奖励补发异常: {e.Message}");
        }
        finally { flushingRewards = false; }
        SaveState();
    }

    // ── InventoryChangedEvent 订阅（AC:134532 / 134884-134895；签名为 Action，无参数）──
    void AttachInventoryHook(EntityPlayerLocal player)
    {
        if (player == null) return;
        if (invHookAttached && ReferenceEquals(hookedPlayer, player)) return;
        DetachInventoryHook();
        hookedPlayer = player;
        try
        {
            hookedPlayer.InventoryChangedEvent += OnInventoryChanged;
            invHookAttached = true;
            XinLog.Info($"已订阅 InventoryChangedEvent（满包暂存奖励在腾出空间后自动补入）");
        }
        catch (Exception e)
        {
            invHookAttached = false;
            XinLog.Warn($"订阅 InventoryChangedEvent 失败: {e.Message}");
        }
    }

    void DetachInventoryHook()
    {
        if (invHookAttached && hookedPlayer != null)
        {
            try { hookedPlayer.InventoryChangedEvent -= OnInventoryChanged; } catch { }
        }
        hookedPlayer = null;
        invHookAttached = false;
    }

    void OnInventoryChanged()
    {
        try { if (trackedPlayer != null) FlushPendingRewards(trackedPlayer); }
        catch (Exception e) { XinLog.Warn($"InventoryChanged 处理异常: {e.Message}"); }
    }

    // ── v2.1.0 委托静默通道 ─────────────────────────────────────
    // 委托不占抽签池（20 事件池保持 17+3）：每天 06:00 后首次进世界按玩家派系等级静默下发，
    // 全部走 AddQuest(q, false)（notify=false）⇒ 只进任务簿，不弹任何强制提示（需求 9）
    void TryDeliverContracts(World world, EntityPlayerLocal player, int day, ulong time)
    {
        // v2.5.4（用户规则）：委托只发在「当日是委托日」的时候。
        // 非委托日：把任务簿里残留的 xin_contract_* 全部剔除（未完成也剔除），
        // 这样任务总览里不会出现「今天无事发生却挂着一堆委托」。
        if (Config.ContractPerDay <= 0) return;
        bool isContractDay = false;
        try
        {
            if (State.active != null)
            {
                for (int k = 0; k < State.active.Count; k++)
                {
                    var rec = State.active[k];
                    if (rec != null && rec.id == "contract_day") { isContractDay = true; break; }
                }
            }
        }
        catch { isContractDay = false; }
        if (!isContractDay)
        {
            int swept = REQuests.ClearAllContracts(player, "今日非委托日");
            if (swept > 0)
                XinLog.Info($"第{day}天 今日不是委托日，已剔除 {swept} 条残留委托");
            return;
        }
        if (contractDeliveredDay == day) return;
        // 天亮（= 玩家睡醒的时刻）之后才下发，不写死 06:00：改游戏「日照时长」会自动跟随
        if (time < GameUtils.DayTimeToWorldTime(day, DawnHourOf(WorldRef()), 0)) return;
        contractDeliveredDay = day;
        int delivered = 0;
        for (int i = 0; i < Config.ContractPerDay; i++)
            if (REQuests.DeliverContract(player, this, day, i)) delivered++;
        if (delivered > 0) SaveState();
    }

    public static void Toast(EntityPlayerLocal player, string msg)
    {
        if (player == null || string.IsNullOrEmpty(msg)) return;
        GameManager.ShowTooltip(player, msg);
    }

    // 定时提示：N 秒后自动消失（原版 ShowTooltip 的 timeout 参数 476411-476421），用于「新任务提示」这类一次性播报
    public static void ToastTimed(EntityPlayerLocal player, string msg, float seconds)
    {
        if (player == null || string.IsNullOrEmpty(msg)) return;
        try { GameManager.ShowTooltip(player, msg, false, false, seconds > 0f ? seconds : 0f); }
        catch { GameManager.ShowTooltip(player, msg); }
    }

    public static void ToastKey(EntityPlayerLocal player, string key, string fallback, params object[] args)
    {
        string msg = Localization.Get(key);
        if (string.IsNullOrEmpty(msg) || msg == key) msg = fallback;
        if (args != null && args.Length > 0) msg = string.Format(msg, args);
        Toast(player, msg);
    }

    // 方向 + 距离文案
    public static string DirectionText(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0;
        float dist = d.magnitude;
        float angle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; // 0°=+Z(北)
        if (angle < 0) angle += 360f;
        string[] dirs = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };
        int idx = Mathf.RoundToInt(angle / 45f) % 8;
        return $"{dirs[idx]}方向约 {Mathf.RoundToInt(dist)} 米";
    }
}

// v2.5.0：旗子激活 → 启动小型血月（固守委托）
[HarmonyLib.HarmonyPatch(typeof(QuestEventManager), "HandleRallyMarkerActivate",
    new Type[] { typeof(EntityPlayerLocal), typeof(Vector3i), typeof(BlockValue) })]
internal static class Patch_XinRallyActivate
{
    public static void Postfix(EntityPlayerLocal _player)
    {
        try
        {
            if (_player == null || _player.QuestJournal == null) return;
            var list = _player.QuestJournal.quests;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var q = list[i];
                if (q == null) continue;
                if (!XinMiniBloodMoon.IsNightWatch(q.ID)) continue;
                if (q.CurrentState != Quest.QuestState.InProgress) continue;
                if (!q.RallyMarkerActivated) continue;
                XinMiniBloodMoon.Start(q, MiniDurationSeconds, MiniSpawnInterval, MiniPerWave, MiniMaxSpawned, MiniGroup);
                return;
            }
        }
        catch (Exception e) { XinLog.Warn("旗子激活钩子异常：" + e.Message); }
    }

    // 参数（因为无法用自定义 objective 从 XML 读，这里用常量；改数值直接改这里）
    const float MiniDurationSeconds = 180f;   // 守满多少秒完成
    const float MiniSpawnInterval = 10f;      // 每批间隔
    const int MiniPerWave = 2;                // 每批只数
    const int MiniMaxSpawned = 20;            // 总量上限（到了就只计时不生成）
    const string MiniGroup = "ZombieBurntGroup";   // 原版真实组名（Data\Config\entitygroups.xml）
}

// v2.5.1：藏宝（寻遗）委托 —— 把藏宝点同步成旗子位置
// 依据见 Awake 里的注释：原版 ObjectiveTreasureChest 只写 TreasurePoint，Create 模式的旗子只读 Location。
[HarmonyLib.HarmonyPatch(typeof(Quest), "SetPositionData",
    new Type[] { typeof(Quest.PositionDataTypes), typeof(Vector3) })]
internal static class Patch_XinTreasureLocation
{
    public static void Postfix(Quest __instance, Quest.PositionDataTypes dataType, Vector3 value)
    {
        if (__instance == null) return;
        if (dataType != Quest.PositionDataTypes.TreasurePoint) return;
        try
        {
            Vector3 exists;
            if (__instance.GetPositionData(out exists, Quest.PositionDataTypes.Location)) return;   // 已有 Location 不覆盖（多点委托只给第一处旗子）
            __instance.SetPositionData(Quest.PositionDataTypes.Location, value);                     // 与 ObjectiveRandomGotoNPC 同口径(AC 257610)
            XinLog.Info($"藏宝点已同步为旗子位置：{value.x:0.#},{value.z:0.#}（{__instance.ID}）");
        }
        catch (Exception e) { XinLog.Warn($"藏宝点同步 Location 失败：{e.Message}"); }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "RANDOMEVENTS";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;
    private static BepInEx.Logging.ManualLogSource s_log;
    internal static void Bind(BepInEx.Logging.ManualLogSource log) { s_log = log; }

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { if (s_log != null) s_log.LogInfo(Prefix + msg); }
    internal static void Warn(string msg) { if (s_log != null) s_log.LogWarning(Prefix + msg); }
    internal static void Err(string msg) { if (s_log != null) s_log.LogError(Prefix + msg); }

    private static string ResolveVersion()
    {
        try
        {
            foreach (Mod m in ModManager.GetLoadedMods())
            {
                if (m == null) continue;
                if (m.FolderName == "ZZZ_XinMod_UL" || m.Name == "ZZZ_XinMod_UL")
                    if (!string.IsNullOrEmpty(m.VersionString)) return m.VersionString;
            }
        }
        catch (Exception) { }
        try
        {
            string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string p = System.IO.Path.Combine(root, "Mods", "ZZZ_XinMod_UL", "ModInfo.xml");
            if (System.IO.File.Exists(p))
            {
                string text = System.IO.File.ReadAllText(p);
                int i = text.IndexOf("<Version", StringComparison.Ordinal);
                if (i >= 0)
                {
                    int v = text.IndexOf("value=\"", i, StringComparison.Ordinal);
                    if (v >= 0)
                    {
                        v += 7;
                        int e = text.IndexOf('"', v);
                        if (e > v) return text.Substring(v, e - v);
                    }
                }
            }
        }
        catch (Exception) { }
        if (s_log != null) s_log.LogWarning("「XinMod_RANDOMEVENTS_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

