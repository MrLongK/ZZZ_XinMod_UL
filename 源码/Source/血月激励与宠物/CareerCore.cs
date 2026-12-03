// XinBloodMoonCareer —— 血月激励与宠物护卫系统（规格：Specs\BloodMoonCareerSpec.md）
// 归口 Mods\ZZZ_XinMod_UL，BepInEx 插件（plugins\XinBloodMoonCareer.dll）
// 本文件：入口 / 配置 / 持久化状态 / 血月判定与主循环 / Harmony 补丁
// 其余模块：CareerGrowth.cs（成长·称号·专精）/ CareerRewards.cs（奖励·返利·盲盒·挑战）
//           PetSystem.cs（宠物）/ DawnEvents.cs（胜利黎明事件）

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

[BepInPlugin("xin.bloodmoon.career", "XinBloodMoonCareer", XinBloodMoonCareerInit.Version)]
public class XinBloodMoonCareerInit : BaseUnityPlugin
{
    public const string ModTag = "BloodMoonCareer";
    public const string Version = "2.2.0";
    public static CareerManager Manager;

    void Awake()
    {
        try
        {
            string modPath = Path.Combine(Paths.GameRootPath, "Mods", "ZZZ_XinMod_UL");
            Manager = new CareerManager(Path.Combine(modPath, "BloodMoonCareer.cfg"));
            var harmony = new Harmony("xin.bloodmoon.career");
            harmony.PatchAll(typeof(CareerKillPatch));
            harmony.PatchAll(typeof(CareerWeaponPatch));
            harmony.PatchAll(typeof(CareerAmmoPatch));
            harmony.PatchAll(typeof(CareerTargetPatch));
            harmony.PatchAll(typeof(CareerTradeBuyPatch));
            harmony.PatchAll(typeof(CareerTradeSellPatch));
            CareerManager.HookQuestEvents();
            XinLog.Info($"v{Version} 已加载（{Manager.Config.Describe()}，4 个补丁已挂载，称号 {CareerManager.TitleDefs.Length} 个）");
            XinLog.Info($"宠物模块={(Manager.Config.PetsEnabled ? "on" : "off")} 开关=cfg 物种={Manager.Config.TameableSpecies} 上限={Manager.Config.MaxPets} 喂食键={Manager.Config.TameKey} 待命键={Manager.Config.WhistleKey}");
        }
        catch (Exception e)
        {
            XinLog.Err($"加载失败: {e}");
        }
    }

    void Update()
    {
        if (Manager != null) Manager.OnGameUpdate();
    }

    void OnDestroy()
    {
        CareerManager.UnhookQuestEvents();
        if (Manager != null) Manager.OnGameShutdown();
    }
}

// ---------------- 配置 ----------------

public class GrowCfg
{
    public bool Enabled = true;
    public float Per;
    public float Cap;
}

public class CareerConfig
{
    const string T = XinBloodMoonCareerInit.ModTag;

    public bool Enabled = true;
    public bool DeathForfeits = true;
    public bool HudDetail = true;
    public bool ShowZeroEntries = false;
    public float MinParticipateMinutes = 120f;

    public readonly Dictionary<string, GrowCfg> Growth = new Dictionary<string, GrowCfg>();

    public int BaseDukes = 500;
    public float GrowthPerCount = 0.1f;
    public int MilestoneEvery = 5;
    public long MilestoneDukes = 5000;
    public int KillTier1 = 50, KillTier2 = 150, KillTier3 = 300;
    public long KillTier1Dukes = 0, KillTier2Dukes = 1000, KillTier3Dukes = 3000;
    public string BaseItems = "foodCanBeef:3,drinkJarBoiledWater:3,medicalFirstAidKit:1,ammo9mmBulletAP:40";
    public string MilestoneItems = "medicalFirstAidKit:3,ammo762mmBulletAP:60,resourceMechanicalParts:10";
    public string KillTier1Items = "medicalBandage:5";
    public string KillTier2Items = "medicalFirstAidKit:2,ammo9mmBulletAP:60";
    public string KillTier3Items = "medicalFirstAidKit:4,ammo762mmBulletAP:120";

    public bool TitlesEnabled = true;
    // 称号阈值：全部可在 cfg [Titles] 段调。
    // 2026-11-08 用户要求「达成条件所需数值下调约 80%」——以下默认值均已按原值 ×0.2 重设
    //（只降"达成门槛"，称号自身提供的加成一点没动）。
    public int KillsHunter = 100, KillsThousand = 1000, KillsMyriad = 4000;
    public int Species1 = 4, Species2 = 7, Species3 = 10;
    public int NightKill1 = 100, NightKill2 = 300;
    public long BuyRegular = 1000, BuyBig = 5000, SellSupplier = 1000, BankTycoon = 10000;
    public int Craft1 = 20, Craft2 = 100;
    public int PlaceBlocks = 100;
    public int DestroyBlocks = 200;
    public int Repairs = 10;
    public int Harvests = 100;
    public int DaysSurvived = 6;
    public int DistanceMeters = 2000;
    public int PetsTamed = 1;
    public int SpecLevelReq = 1;
    // 血月次数 / 连击：这类条件的"数值"就是称号名本身（"三夜"=3 次），
    // 再按 80% 砍会变成 1/1/2/4，四个称号退化成两个、且与"幸存者"重复。
    // 所以默认值保持原名实，但同样开放 cfg 可调 —— 想砍自己改。
    public int Nights1 = 1, Nights2 = 3, Nights3 = 10, Nights4 = 20;
    public int Streak1 = 3, Streak2 = 5;

    public bool AmmoRefundEnabled = true;
    public float AmmoRefundRatio = 0.3f;
    public int AmmoRefundCap = 200;

    public bool MysteryBoxEnabled = true;
    public float MysteryBoxChance = 0.25f;

    public bool SpecEnabled = true;
    public int SpecKillReq = 100;
    public int SpecViolationKills = 10;
    public float SpecBuffCap = 20f;
    public KeyCode SpecKey = KeyCode.J;

    public bool StreakFireEnabled = true;
    public int StreakMin = 3;
    public float StreakPer = 0.1f;
    public int StreakCap = 7;

    public bool PetsEnabled = true;
    public int MaxPets = 2;
    public int TameFeedsNeeded = 5;
    public float FeedCooldownMin = 10f;
    public bool TrapProtection = true;
    public bool DireWolfEnabled = false;
    public string TameableSpecies = "animalWolf,animalBear,animalMountainLion,animalCoyote";
    public readonly Dictionary<string, string> FoodMap = new Dictionary<string, string>();
    public float LoyaltyPerFeed = 10f, LoyaltyDecayPerDay = -5f, LoyaltyHitPenalty = -20f, LoyaltyHealBonus = 15f, LoyaltyKillBonus = 2f;
    public int ZombiePriorityMode = 1;
    public float FollowMin = 5f, FollowMax = 15f, TeleportDist = 40f;
    public KeyCode TameKey = KeyCode.V;
    public KeyCode WhistleKey = KeyCode.B;

    public bool ChallengeMode = false;
    public float ChallengeHPMult = 1.3f, ChallengeSpeedMult = 1.1f, ChallengeRewardMult = 1.5f;

    public float DawnEventChance = 0.5f;
    public readonly Dictionary<string, bool> DawnEnabled = new Dictionary<string, bool>();
    public readonly Dictionary<string, int> DawnWeight = new Dictionary<string, int>();

    public CareerConfig(string cfgPath)
    {
        InitDefaults();
        if (!File.Exists(cfgPath))
        {
            XinLog.Warn($"配置文件不存在: {cfgPath}，使用默认值");
            return;
        }
        try { Parse(File.ReadAllLines(cfgPath)); }
        catch (Exception e)
        {
            XinLog.Err($"配置解析失败({e.Message})，用默认值");
        }
    }

    void InitDefaults()
    {
        Growth.Clear();
        Growth["health"] = new GrowCfg { Per = 5f, Cap = 100f };
        Growth["stamina"] = new GrowCfg { Per = 5f, Cap = 100f };
        Growth["fooddrain"] = new GrowCfg { Per = -2f, Cap = -50f };
        Growth["waterdrain"] = new GrowCfg { Per = -2f, Cap = -50f };
        Growth["falldamage"] = new GrowCfg { Per = -5f, Cap = -60f };
        Growth["regen"] = new GrowCfg { Per = 0.01f, Cap = 0.2f };
        Growth["carry"] = new GrowCfg { Per = 1f, Cap = 20f };

        FoodMap.Clear();
        FoodMap["animalWolf"] = "foodRawMeat,foodRottingFlesh";
        FoodMap["animalMountainLion"] = "foodRawMeat,foodRottingFlesh";
        FoodMap["animalCoyote"] = "foodRawMeat,foodRottingFlesh";
        FoodMap["animalBear"] = "foodRawMeat,foodRottingFlesh,foodCropBlueberries";
        FoodMap["animalDireWolf"] = "foodRawMeat";

        DawnEnabled.Clear();
        DawnWeight.Clear();
        foreach (var id in new[] { "V1", "V2", "V3", "V4" })
        {
            DawnEnabled[id] = true;
            DawnWeight[id] = 1;
        }
    }

    void Parse(string[] lines)
    {
        string section = "";
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq).Trim().ToLowerInvariant();
            string v = line.Substring(eq + 1).Trim();

            switch (section)
            {
                case "":
                case "bloodmooncareer":
                    switch (k)
                    {
                        case "enabled": Enabled = B(v); break;
                        case "deathforfeits": DeathForfeits = B(v); break;
                        case "huddetail": HudDetail = B(v); break;
                        case "showzeroentries": ShowZeroEntries = B(v); break;
                        case "minparticipateminutes": F(v, ref MinParticipateMinutes); break;
                    }
                    break;
                case "rewards":
                    switch (k)
                    {
                        case "basedukes": BaseDukes = I(v, BaseDukes); break;
                        case "growthpercount": F(v, ref GrowthPerCount); break;
                        case "milestoneevery": MilestoneEvery = I(v, MilestoneEvery); break;
                        case "milestonedukes": L(v, ref MilestoneDukes); break;
                        case "kiltier1": KillTier1 = I(v, KillTier1); break;
                        case "kiltier2": KillTier2 = I(v, KillTier2); break;
                        case "kiltier3": KillTier3 = I(v, KillTier3); break;
                        case "kiltier1dukes": L(v, ref KillTier1Dukes); break;
                        case "kiltier2dukes": L(v, ref KillTier2Dukes); break;
                        case "kiltier3dukes": L(v, ref KillTier3Dukes); break;
                        case "baseitems": BaseItems = v; break;
                        case "milestoneitems": MilestoneItems = v; break;
                        case "kiltier1items": KillTier1Items = v; break;
                        case "kiltier2items": KillTier2Items = v; break;
                        case "kiltier3items": KillTier3Items = v; break;
                    }
                    break;
                case "titles":
                    switch (k)
                    {
                        case "enabled": TitlesEnabled = B(v); break;
                        case "killshunter": KillsHunter = I(v, KillsHunter); break;
                        case "killsthousand": KillsThousand = I(v, KillsThousand); break;
                        case "killsmyriad": KillsMyriad = I(v, KillsMyriad); break;
                        case "species1": Species1 = I(v, Species1); break;
                        case "species2": Species2 = I(v, Species2); break;
                        case "species3": Species3 = I(v, Species3); break;
                        case "nightkill1": NightKill1 = I(v, NightKill1); break;
                        case "nightkill2": NightKill2 = I(v, NightKill2); break;
                        case "buyregular": L(v, ref BuyRegular); break;
                        case "buybig": L(v, ref BuyBig); break;
                        case "sellsupplier": L(v, ref SellSupplier); break;
                        case "banktycoon": L(v, ref BankTycoon); break;
                        case "craft1": Craft1 = I(v, Craft1); break;
                        case "craft2": Craft2 = I(v, Craft2); break;
                        case "placeblocks": PlaceBlocks = I(v, PlaceBlocks); break;
                        case "destroyblocks": DestroyBlocks = I(v, DestroyBlocks); break;
                        case "repairs": Repairs = I(v, Repairs); break;
                        case "harvests": Harvests = I(v, Harvests); break;
                        case "dayssurvived": DaysSurvived = I(v, DaysSurvived); break;
                        case "distancemeters": DistanceMeters = I(v, DistanceMeters); break;
                        case "petstamed": PetsTamed = I(v, PetsTamed); break;
                        case "speclevelreq": SpecLevelReq = I(v, SpecLevelReq); break;
                        case "nights1": Nights1 = I(v, Nights1); break;
                        case "nights2": Nights2 = I(v, Nights2); break;
                        case "nights3": Nights3 = I(v, Nights3); break;
                        case "nights4": Nights4 = I(v, Nights4); break;
                        case "streak1": Streak1 = I(v, Streak1); break;
                        case "streak2": Streak2 = I(v, Streak2); break;
                    }
                    break;
                case "ammorefund":
                    switch (k)
                    {
                        case "enabled": AmmoRefundEnabled = B(v); break;
                        case "ratio": F(v, ref AmmoRefundRatio); break;
                        case "cap": AmmoRefundCap = I(v, AmmoRefundCap); break;
                    }
                    break;
                case "mysterybox":
                    switch (k)
                    {
                        case "enabled": MysteryBoxEnabled = B(v); break;
                        case "chance": F(v, ref MysteryBoxChance); break;
                    }
                    break;
                case "specialization":
                    switch (k)
                    {
                        case "enabled": SpecEnabled = B(v); break;
                        case "killreq": SpecKillReq = I(v, SpecKillReq); break;
                        case "violationkills": SpecViolationKills = I(v, SpecViolationKills); break;
                        case "buffcap": F(v, ref SpecBuffCap); break;
                        case "key":
                            KeyCode kc;
                            if (Enum.TryParse(v, true, out kc)) SpecKey = kc;
                            break;
                    }
                    break;
                case "streakfire":
                    switch (k)
                    {
                        case "enabled": StreakFireEnabled = B(v); break;
                        case "minstreak": StreakMin = I(v, StreakMin); break;
                        case "perstreak": F(v, ref StreakPer); break;
                        case "streakcap": StreakCap = I(v, StreakCap); break;
                    }
                    break;
                case "challenge":
                    switch (k)
                    {
                        case "mode": ChallengeMode = B(v); break;
                        case "hp": F(v, ref ChallengeHPMult); break;
                        case "speed": F(v, ref ChallengeSpeedMult); break;
                        case "reward": F(v, ref ChallengeRewardMult); break;
                    }
                    break;
                case "dawevents":
                case "dawnevents":
                    switch (k)
                    {
                        case "chance": F(v, ref DawnEventChance); break;
                        default:
                            if (k.EndsWith(".enabled"))
                            {
                                DawnEnabled[k.Substring(0, k.Length - 8).ToUpperInvariant()] = B(v);
                            }
                            else if (k.EndsWith(".weight"))
                            {
                                int w;
                                if (int.TryParse(v, out w)) DawnWeight[k.Substring(0, k.Length - 7).ToUpperInvariant()] = w;
                            }
                            break;
                    }
                    break;
                case "petguards":
                case "pet":
                    switch (k)
                    {
                        case "enabled": PetsEnabled = B(v); break;
                        case "maxpets": MaxPets = I(v, MaxPets); break;
                        case "tamefeedsneeded": TameFeedsNeeded = I(v, TameFeedsNeeded); break;
                        case "feedcooldownmin": F(v, ref FeedCooldownMin); break;
                        case "trapprotection": TrapProtection = B(v); break;
                        case "direwolfenabled": DireWolfEnabled = B(v); break;
                        case "zombiepriority": ZombiePriorityMode = I(v, ZombiePriorityMode); break;
                        case "followmin": F(v, ref FollowMin); break;
                        case "followmax": F(v, ref FollowMax); break;
                        case "teleportdist": F(v, ref TeleportDist); break;
                    }
                    break;
                case "tameable": if (k == "species") TameableSpecies = v; break;
                case "foodmap": FoodMap[k] = v; break;
                case "loyalty":
                    switch (k)
                    {
                        case "perfeed": F(v, ref LoyaltyPerFeed); break;
                        case "decayperday": F(v, ref LoyaltyDecayPerDay); break;
                        case "hitpenalty": F(v, ref LoyaltyHitPenalty); break;
                        case "healbonus": F(v, ref LoyaltyHealBonus); break;
                        case "killbonus": F(v, ref LoyaltyKillBonus); break;
                    }
                    break;
                default:
                    if (Growth.TryGetValue(section, out var g))
                    {
                        switch (k)
                        {
                            case "enabled": g.Enabled = B(v); break;
                            case "per": F(v, ref g.Per); break;
                            case "cap": F(v, ref g.Cap); break;
                        }
                    }
                    break;
            }
        }
    }

    static bool B(string v) => v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
    static int I(string v, int d) => int.TryParse(v, out var r) ? r : d;
    static void L(string v, ref long d) { long r; if (long.TryParse(v, out r)) d = r; }
    static void F(string v, ref float d)
    {
        float r;
        if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r)) d = r;
    }

    public string Describe()
    {
        return $"总开关={Enabled} 成长门槛={MinParticipateMinutes:0}游戏分钟 称号={TitlesEnabled} 返利={AmmoRefundEnabled} " +
               $"盲盒={MysteryBoxEnabled} 专精={SpecEnabled} 连胜={StreakFireEnabled} 宠物={PetsEnabled} 挑战={ChallengeMode}";
    }
}

// ---------------- 持久化状态 ----------------

public class SpecData
{
    public int level;          // 已达标层数（0 起）
    public int bonusPermille;  // 强化值（千分比，20% = 200）
}

public class CareerRecord
{
    public int totalKills;
    public int worstNightKills;
    public int fastestDawnMinutes;
    public int totalBloodMoons;
}

public class CareerState
{
    // 生涯
    public int survivedCount;
    public int streak;
    public int lastDawnDay = -1;
    public List<string> titles = new List<string>();
    // 2026-11-08 起支持同时佩戴多个称号；同一"组"（递进档位）内只保留最高档，见 CareerGrowth.ToggleTitle
    public List<string> equippedTitles = new List<string>();
    // 旧字段：单佩戴时代的遗留，只在读档时做一次迁移，不再写回
    public string equipped;
    public Dictionary<string, SpecData> specs = new Dictionary<string, SpecData>();
    public CareerRecord career = new CareerRecord();
    public CareerStats stats = new CareerStats();   // 30 个称号的统计数据源（CareerTitles.cs 采集）

    // 当晚台账（跨读档保留）
    public bool pendingActive;
    public int pendingDay;
    public bool pendingDied;
    public long pendingTicks;
    public int pendingKills;
    public int pendingDamage;
    public int pendingAmmo;
    public string pendingSpec;
    public int pendingSpecKills;
    public int pendingForeignKills;
    public long pendingStartWorldTime;
}

// ---------------- 主管理器 ----------------

public partial class CareerManager
{
    public const string ModTag = XinBloodMoonCareerInit.ModTag;

    public CareerConfig Config;
    public CareerState State = new CareerState();
    public string StatePath;
    public string PetPath;

    public static CareerManager Instance;

    public World TrackedWorld;
    public EntityPlayerLocal TrackedPlayer;
    public PetManager Pets;
    public bool FirstBankLogged;
    public bool StateLoadAttempted;
    public ulong LastWorldTime;
    public bool ResumeHintPending;
    public float NextTick;
    public bool FirstAppliedLogged;

    // 成长期 buff 定义（顺序即状态栏顺序）；passive_effect 通道全部取自原版 buffs.xml
    public static readonly GrowDef[] Grows =
    {
        new GrowDef("health",    "buffXinBmHealth",  "$xinBmHealth",  false),
        new GrowDef("stamina",   "buffXinBmStamina", "$xinBmStamina", false),
        new GrowDef("fooddrain", "buffXinBmFood",    "$xinBmFood",    true),
        new GrowDef("waterdrain","buffXinBmWater",   "$xinBmWater",   true),
        new GrowDef("falldamage","buffXinBmFall",    "$xinBmFall",    true),
        new GrowDef("regen",     "buffXinBmRegen",   "$xinBmRegen",   false),
        new GrowDef("carry",     "buffXinBmCarry",   "$xinBmCarry",   false),
    };

    const string StatusBuff = "buffXinBmStatus";

    public CareerManager(string cfgPath)
    {
        Config = new CareerConfig(cfgPath);
        Instance = this;
        Pets = new PetManager(this);
    }

    // ========== 主循环 ==========

    public void OnGameUpdate()
    {
        try
        {
            var world = WorldRef();
            var player = world != null ? world.GetPrimaryPlayer() : null;

            // 每帧：宠物喂食/口哨按键检测。GetKeyDown 只在按下那一帧为 true，
            // 放 0.25s/0.5s 节流里会让按键 90%+ 概率漏掉（"按 V 没反应"的根因）。
            // 门控：总开关与宠物子开关都开时才检测。
            if (world != null && player != null && Config.Enabled && Config.PetsEnabled)
            {
                Pets.HandleInput(world, player);
            }

            if (Time.realtimeSinceStartup < NextTick) return;
            NextTick = Time.realtimeSinceStartup + 0.25f;

            if (world == null || player == null)
            {
                if (TrackedWorld != null) OnWorldUnloaded();
                return;
            }

            if (!ReferenceEquals(world, TrackedWorld))
            {
                TrackedWorld = world;
                TrackedPlayer = player;
                LastWorldTime = 0;
                ResumeHintPending = true;
                FirstAppliedLogged = false;
                EnsureStateLoaded();
                Pets.EnsureLoaded();
            }
            TrackedPlayer = player;

            if (!Config.Enabled)
            {
                ClearAllEntries(player);
                Pets.SuspendAll();
                return;
            }

            ApplyGrows(player);
            ApplyTitles(player);
            ApplySpecBuffs(player);
            HandleSpecKey(player);
            TickStats(world, player);
            TickBloodMoon(world, player);

            // 宠物子开关：PetsEnabled=false 时转野生、不跑 AI Tick（R1 与总开关解耦）。
            if (Config.PetsEnabled) Pets.Tick(world, player);
            else Pets.SuspendAll();
        }
        catch (Exception e)
        {
            XinLog.Err($"Tick 异常: {e}");
        }
    }

    public void OnGameShutdown()
    {
        try
        {
            SaveState();
            Pets.Save();
            if (TrackedPlayer != null) ClearAllEntries(TrackedPlayer);
        }
        catch (Exception e)
        {
            XinLog.Err($"退出保存异常: {e.Message}");
        }
        TrackedWorld = null;
        TrackedPlayer = null;
        StatePath = null;
        PetPath = null;
        StateLoadAttempted = false;
        LastWorldTime = 0;
    }

    void OnWorldUnloaded()
    {
        try
        {
            SaveState();
            Pets.Save();
        }
        catch { }
        if (State.pendingActive)
            XinLog.Info($"世界卸载：血月台账已保存（已累计在场 {TicksToMinutes(State.pendingTicks)} 游戏分钟），休息后回来继续");
        TrackedWorld = null;
        TrackedPlayer = null;
        StatePath = null;
        PetPath = null;
        StateLoadAttempted = false;
        LastWorldTime = 0;
    }

    // ========== 血月判定 ==========

    const float WorldUnitsPerGameMinute = 1000f / 60f;

    public long NeedTicks()
    {
        float m = Math.Max(0f, Config.MinParticipateMinutes);
        return (long)Math.Round(m * WorldUnitsPerGameMinute);
    }

    public static int TicksToMinutes(long ticks)
    {
        return (int)Math.Round(ticks / WorldUnitsPerGameMinute);
    }

    void TickBloodMoon(World world, EntityPlayerLocal player)
    {
        var ai = world.GetAIDirector();
        var bm = ai != null ? ai.BloodMoonComponent : null;
        if (bm == null) return;

        bool active = bm.BloodMoonActive;
        int day = GameUtils.WorldTimeToDays(world.worldTime);
        ulong wt = world.worldTime;

        // 参与时长：只统计血月期间推进的世界时间；单机退出时世界冻结，休息不扣
        if (State.pendingActive && LastWorldTime > 0 && wt > LastWorldTime)
            State.pendingTicks += (long)(wt - LastWorldTime);
        LastWorldTime = wt;

        if (active)
        {
            if (!State.pendingActive) BeginPending(day, player);
            else if (player.IsDead()) State.pendingDied = true;

            if (Config.ChallengeMode) ApplyChallengeToEnemies(world, player);

            if (ResumeHintPending && State.pendingActive)
            {
                ResumeHintPending = false;
                int got = TicksToMinutes(State.pendingTicks);
                int need = TicksToMinutes(NeedTicks());
                if (got < need)
                    Toast(player, $"血月仍在继续：本夜已累计在场 {got}/{need} 游戏分钟，死亡记录={State.pendingDied}，可随时退出休息再回来接着算");
            }
        }
        else if (State.pendingActive && player.IsSpawned())
        {
            SettlePending(day, player);
        }
    }

    // 挑战模式：给血月期间附近的丧尸挂加压 buff（HealthMax/RunSpeed 在 buffs.xml 里配），
    // 用 buff 而不是改生成流程，避免与 UL/其它刷怪补丁打架。
    float nextChallengeScan;

    void ApplyChallengeToEnemies(World world, EntityPlayerLocal player)
    {
        if (Time.realtimeSinceStartup < nextChallengeScan) return;
        nextChallengeScan = Time.realtimeSinceStartup + 2f;
        try
        {
            var list = world.GetEntitiesInBounds(player, new Bounds(player.position, new Vector3(90f, 30f, 90f)), false);
            int n = 0;
            foreach (var e in list)
            {
                var en = e as EntityEnemy;
                if (en == null || en.IsDead()) continue;
                if (en.Buffs.HasBuff("buffXinBmChallenge")) continue;
                en.Buffs.AddBuff("buffXinBmChallenge", en.entityId, false, false, 0f);
                try { en.Health = en.GetMaxHealth(); } catch { }
                if (++n >= 40) break;
            }
            if (n > 0) XinLog.Info($"挑战模式：{n} 只丧尸已加压（HP/速度提升）");
        }
        catch (Exception e)
        {
            XinLog.Warn($"挑战模式加压异常: {e.Message}");
        }
    }

    void BeginPending(int day, EntityPlayerLocal player)
    {
        State.pendingActive = true;
        State.pendingDay = day;
        State.pendingDied = false;
        State.pendingTicks = 0;
        State.pendingKills = 0;
        State.pendingDamage = 0;
        State.pendingAmmo = 0;
        State.pendingSpecKills = 0;
        State.pendingForeignKills = 0;
        State.pendingStartWorldTime = (long)player.world.worldTime;
        SaveState();

        int need = TicksToMinutes(NeedTicks());
        XinLog.Info($"第{day}天血月开始登记（门槛 {need} 游戏分钟，累计已度过 {State.survivedCount} 次，专精={State.pendingSpec ?? "未宣布"}）");
        Toast(player, $"血月降临（第{day}天）：撑到黎明、当晚别死，累计在场 {need} 游戏分钟即算度过（中途退出休息不清零）");
    }

    void SettlePending(int day, EntityPlayerLocal player)
    {
        if (State.lastDawnDay == day)
        {
            ResetPending();
            SaveState();
            return;
        }

        bool died = State.pendingDied || (player != null && player.IsDead());
        long ticks = State.pendingTicks;
        long need = NeedTicks();
        bool passed = !(Config.DeathForfeits && died) && ticks >= need;
        // ---- 2026-11-12 扩充成就：死亡累计 + 零死亡过夜累计 ----
        try
        {
            var stats = ST(State);
            if (died) { stats.deathsTotal++; statsDirty = true; }
            else if (passed) { stats.nightZeroDeath++; statsDirty = true; }
        }
        catch { }
        int dayMinutes = TicksToMinutes(Math.Max(1, (long)(player.world.worldTime - (ulong)Math.Max(0, State.pendingStartWorldTime))));

        RunDawnPipeline(day, player, passed, died, ticks, need, dayMinutes);
        ResetPending();
        SaveState();
    }

    void ResetPending()
    {
        State.pendingActive = false;
        State.pendingDied = false;
        State.pendingTicks = 0;
        State.pendingKills = 0;
        State.pendingDamage = 0;
        State.pendingAmmo = 0;
        State.pendingSpecKills = 0;
        State.pendingForeignKills = 0;
    }

    // ========== 外部事件入口（补丁调用） ==========

    public static void OnEntityKilled(EntityAlive killedBy, EntityAlive killedEntity)
    {
        var m = Instance;
        if (m == null || killedBy == null || killedEntity == null) return;
        if (!(killedEntity is EntityEnemy)) return;

        // 宠物击杀
        if (m.Pets.IsPet(killedBy.entityId))
        {
            m.Pets.NotePetKill(killedBy);
            return;
        }
        if (!(killedBy is EntityPlayer)) return;
        if (!m.State.pendingActive) return;

        m.State.pendingKills++;
        // 总击杀与丧尸种类由 CareerTitles.cs 订阅 QuestEventManager.EntityKill 事件统一统计，
        // 这里只记"当晚"，避免与事件重复计数。
    }

    public void NoteDamage(EntityAlive victim, EntityAlive attacker, int damage)
    {
        if (victim is EntityPlayerLocal && State.pendingActive && damage > 0)
            State.pendingDamage += damage;

        // 专精武器归类：只能在这里拿到攻击者手持物品
        if (attacker is EntityPlayer && victim is EntityEnemy && State.pendingActive && State.pendingSpec != null)
        {
            string cls = ClassifyWeapon(attacker as EntityPlayer);
            if (cls == null) return;
            if (cls == State.pendingSpec) State.pendingSpecKills++;
            else State.pendingForeignKills++;
        }
    }

    public void NoteAmmoSpent(int count, EntityPlayer player)
    {
        if (player == null || !State.pendingActive || count <= 0) return;
        State.pendingAmmo += count;
    }

    // ========== 存档 ==========

    public World WorldRef()
    {
        var gm = GameManager.Instance;
        return gm != null ? gm.World : null;
    }

    void EnsureStateLoaded()
    {
        if (StateLoadAttempted) return;
        StateLoadAttempted = true;
        StatePath = GetStatePath("BloodMoonCareer.json");
        PetPath = GetStatePath("Pets.json");
        State = new CareerState();
        if (StatePath == null)
        {
            XinLog.Warn($"无法定位存档目录，本世界禁用生涯持久化");
            return;
        }
        try
        {
            if (File.Exists(StatePath))
            {
                var loaded = JsonConvert.DeserializeObject<CareerState>(File.ReadAllText(StatePath));
                if (loaded != null) State = loaded;
            }
            if (State.titles == null) State.titles = new List<string>();
            if (State.specs == null) State.specs = new Dictionary<string, SpecData>();
            if (State.career == null) State.career = new CareerRecord();
            if (State.stats == null) State.stats = new CareerStats();
            if (State.stats.speciesSeen == null) State.stats.speciesSeen = new List<string>();
            // 旧存档迁移：把单佩戴时代的 equipped 搬进 equippedTitles
            if (State.equippedTitles == null) State.equippedTitles = new List<string>();
            if (State.equippedTitles.Count == 0 && !string.IsNullOrEmpty(State.equipped))
            {
                State.equippedTitles.Add(State.equipped);
                XinLog.Info($"佩戴数据迁移：旧单佩戴 {State.equipped} → 多佩戴列表");
                State.equipped = null;
            }
            XinLog.Info($"生涯读取：累计 {State.survivedCount} 次 / 连击 {State.streak} / 称号 {State.titles.Count} 个 / 专精 {State.specs.Count} 项 / 总击杀 {State.career.totalKills}");
        }
        catch (Exception e)
        {
            XinLog.Err($"生涯读取失败: {e.Message}");
        }
    }

    public string GetStatePath(string fileName)
    {
        try
        {
            string dir = GameIO.GetSaveGameDir();
            if (!string.IsNullOrEmpty(dir)) return Path.Combine(dir, fileName);
        }
        catch (Exception e)
        {
            XinLog.Warn($"定位存档目录失败: {e.Message}");
        }
        return null;
    }

    public void SaveState()
    {
        if (StatePath == null) return;
        WriteAtomic(StatePath, State);
    }

    public static void WriteAtomic(string path, object obj)
    {
        try
        {
            string json = JsonConvert.SerializeObject(obj, Formatting.Indented);
            string temp = path + ".tmp";
            string backup = path + ".bak";
            File.WriteAllText(temp, json);
            if (File.Exists(path))
            {
                try { File.Replace(temp, path, backup); }
                catch
                {
                    File.Copy(path, backup, true);
                    File.Copy(temp, path, true);
                    File.Delete(temp);
                }
            }
            else File.Move(temp, path);
        }
        catch (Exception e)
        {
            XinLog.Err($"保存失败 {path}: {e.Message}");
        }
    }

    // ========== 通用工具 ==========

    public static void Toast(EntityPlayerLocal player, string msg)
    {
        if (player == null || string.IsNullOrEmpty(msg)) return;
        try { GameManager.ShowTooltip(player, msg); }
        catch { }
    }

    public static EntityPlayerLocal LocalPlayer()
    {
        var gm = GameManager.Instance;
        var w = gm != null ? gm.World : null;
        return w != null ? w.GetPrimaryPlayer() : null;
    }

    public static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            catch { }
        }
        return null;
    }
}

// 成长期定义
public class GrowDef
{
    public readonly string Id;
    public readonly string Buff;
    public readonly string CvarBase;
    public readonly bool Percent;

    public GrowDef(string id, string buff, string cvarBase, bool percent)
    {
        Id = id; Buff = buff; CvarBase = cvarBase; Percent = percent;
    }
}

// ---------------- Harmony 补丁 ----------------

// 击杀：QuestEventManager.EntityKilled(EntityAlive, EntityAlive)
[HarmonyPatch(typeof(QuestEventManager), nameof(QuestEventManager.EntityKilled))]
static class CareerKillPatch
{
    static void Postfix(EntityAlive killedBy, EntityAlive killedEntity)
    {
        try { CareerManager.OnEntityKilled(killedBy, killedEntity); }
        catch (Exception e) { XinLog.Warn($"击杀统计异常: {e.Message}"); }
    }
}

// 受伤 / 专精伤害 / 武器归类：EntityAlive.DamageEntity(DamageSource, int, bool, float) → int
[HarmonyPatch(typeof(EntityAlive), "DamageEntity")]
static class CareerWeaponPatch
{
    // 专精强化：真正把倍率乘进伤害（buff 只负责在状态栏展示，避免与 buff tags 语义打架）
    static void Prefix(EntityAlive __instance, DamageSource _damageSource, ref int _strength)
    {
        try
        {
            var m = CareerManager.Instance;
            if (m == null || _strength <= 0) return;
            if (!(__instance is EntityEnemy)) return;
            var dse = _damageSource as DamageSourceEntity;
            if (dse == null) return;
            var w = m.WorldRef();
            if (w == null) return;
            var attacker = w.GetEntity(dse.getEntityId()) as EntityPlayer;
            if (attacker == null) return;
            float mult = m.SpecDamageMult(attacker);
            if (mult > 1f) _strength = Mathf.Max(1, (int)(_strength * mult));
        }
        catch { }
    }

    static void Postfix(EntityAlive __instance, DamageSource _damageSource, int __result)
    {
        try
        {
            var m = CareerManager.Instance;
            if (m == null || __instance == null || __result <= 0) return;
            EntityAlive attacker = null;
            var dse = _damageSource as DamageSourceEntity;
            if (dse != null)
            {
                var w = m.WorldRef();
                if (w != null) attacker = w.GetEntity(dse.getEntityId()) as EntityAlive;
            }
            m.NoteDamage(__instance, attacker, __result);
        }
        catch { }
    }
}

// 弹药消耗：ItemActionRanged.ExecuteAction(ItemActionData, bool)
[HarmonyPatch(typeof(ItemActionRanged), "ExecuteAction")]
static class CareerAmmoPatch
{
    static void Prefix(ItemActionData _actionData, out int __state)
    {
        __state = -1;
        try
        {
            var inv = _actionData != null ? _actionData.invData : null;
            if (inv != null && inv.itemValue != null) __state = inv.itemValue.Meta;
        }
        catch { }
    }

    static void Postfix(ItemActionData _actionData, int __state)
    {
        try
        {
            if (__state < 0 || _actionData == null) return;
            var inv = _actionData.invData;
            if (inv == null || inv.itemValue == null) return;
            int now = inv.itemValue.Meta;
            if (now >= __state) return;
            var m = CareerManager.Instance;
            var holder = inv.holdingEntity as EntityPlayer;
            m?.NoteAmmoSpent(__state - now, holder);
        }
        catch { }
    }
}

// 丧尸目标优先级：宠物 = 低优先（有玩家在就改打玩家）
[HarmonyPatch(typeof(EntityAlive), "SetAttackTarget")]
static class CareerTargetPatch
{
    static void Prefix(EntityAlive __instance, ref EntityAlive _attackTarget)
    {
        try
        {
            if (_attackTarget == null) return;
            _attackTarget = PetManager.RedirectZombieTarget(__instance, _attackTarget);
        }
        catch { }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "CAREER";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { Log.Out(Prefix + msg); }
    internal static void Warn(string msg) { Log.Warning(Prefix + msg); }
    internal static void Err(string msg) { Log.Error(Prefix + msg); }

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
        Log.Warning("「XinMod_CAREER_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

