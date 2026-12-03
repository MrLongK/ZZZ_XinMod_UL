// CareerGrowth.cs —— 属性成长（含连胜倍率）/ 称号 / 专精
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CareerManager
{
    // ================= 一、属性成长（只存次数 N，全量重算） =================

    public float StreakMultiplier()
    {
        if (!Config.StreakFireEnabled) return 1f;
        int s = State.streak;
        if (s < Config.StreakMin) return 1f;
        int eff = Math.Min(s, Math.Max(1, Config.StreakCap));
        return 1f + Config.StreakPer * eff;
    }

    public static float ComputeGrow(GrowCfg cfg, int n)
    {
        if (cfg == null) return 0f;
        double v = (double)cfg.Per * n;
        v = cfg.Per >= 0f ? Math.Min(v, cfg.Cap) : Math.Max(v, cfg.Cap);
        return (float)v;
    }

    public void ApplyGrows(EntityPlayerLocal player)
    {
        int n = Math.Max(0, State.survivedCount);
        float mult = StreakMultiplier();

        // 2026-11-08：明细 buff 一律「只挂不显示」——buffs.xml 里这 8 个已设为 hidden="true"，
        // HUD 只保留唯一的「血月奖励机制」图标（buffXinBmStatus）。效果不变，只是不再堆一列图标。
        foreach (var d in Grows)
        {
            var cfg = Config.Growth.TryGetValue(d.Id, out var c) ? c : null;
            if (cfg == null || !cfg.Enabled) { RemoveIfPresent(player, d.Buff); continue; }

            float baseV = ComputeGrow(cfg, n);
            float shown = baseV;
            // 百分比类与回血类按倍率放大（Cap 仍然生效，防倍率突破上限）
            if (baseV != 0f)
            {
                shown = baseV * mult;
                shown = cfg.Per >= 0f ? Math.Min(shown, cfg.Cap) : Math.Max(shown, cfg.Cap);
            }

            if (shown == 0f && !Config.ShowZeroEntries) { RemoveIfPresent(player, d.Buff); continue; }

            float xmlValue = d.Percent ? shown / 100f : shown;
            SetVar(player, d.CvarBase + "Val", xmlValue);
            SetVar(player, d.CvarBase + "Show", shown);
            EnsureBuff(player, d.Buff);
        }

        // 唯一显示项：图标上的数字 = 当前累计层数（度过血月次数）
        SetVar(player, "$xinBmStatusShow", n);
        EnsureBuff(player, StatusBuff);
    }

    public void ClearAllEntries(EntityPlayerLocal player)
    {
        if (player == null) return;
        foreach (var d in Grows) RemoveIfPresent(player, d.Buff);
        RemoveIfPresent(player, StatusBuff);
        foreach (var t in TitleDefs) RemoveIfPresent(player, t.Buff);
        foreach (var s in SpecKeys) RemoveIfPresent(player, SpecBuff(s));
    }

    public static void EnsureBuff(EntityPlayerLocal player, string buff)
    {
        try
        {
            if (!player.Buffs.HasBuff(buff))
                player.Buffs.AddBuff(buff, player.entityId, false, false, 0f);
        }
        catch (Exception e)
        {
            XinLog.Warn($"挂载 {buff} 失败: {e.Message}");
        }
    }

    public static void RemoveIfPresent(EntityPlayerLocal player, string buff)
    {
        try
        {
            if (player.Buffs.HasBuff(buff)) player.Buffs.RemoveBuff(buff);
        }
        catch { }
    }

    public static void SetVar(EntityPlayerLocal player, string name, float value)
    {
        try { player.Buffs.SetCustomVar(name, value, false); }
        catch (Exception e) { XinLog.Warn($"写 CVar {name} 失败: {e.Message}"); }
    }

    // ================= 二、称号（C 模块） =================

    public class TitleDef
    {
        public string Id;
        public string Buff;
        public string Label;
        public string Gain;                 // 该称号实际生效的增益（给状态栏汇总图标用）
        public Func<CareerState, bool> Meet;
    }

    // 30 个称号：8 血月 / 7 击杀(含丧尸种类图鉴) / 4 经济 / 5 制作建造 / 3 生存探索 / 3 宠物专精
    // 判定依据：血月类读 State 台账；其余读 CareerStats（由 CareerTitles.cs 订阅 QuestEventManager 事件采集）
    // 读 cfg 的阈值（cfg 未加载时用默认值），让称号节奏可随玩法调整
    static int CFG(Func<CareerConfig, int> f, int def)
    {
        var m = Instance;
        return (m != null && m.Config != null) ? f(m.Config) : def;
    }

    static long CFGL(Func<CareerConfig, long> f, long def)
    {
        var m = Instance;
        return (m != null && m.Config != null) ? f(m.Config) : def;
    }

    static CareerStats ST(CareerState s)
    {
        if (s.stats == null) s.stats = new CareerStats();
        return s.stats;
    }

    static bool SpecLevel(CareerState s, string key, int need)
    {
        if (s.specs == null) return false;
        SpecData d;
        return s.specs.TryGetValue(key, out d) && d != null && d.level >= need;
    }

    public static readonly TitleDef[] TitleDefs =
    {
        // ---- 血月（9） ----
        new TitleDef { Id = "t_survivor",     Buff = "buffXinTitleSurvivor",     Label = "幸存者", Gain = "生命 +2",   Meet = s => s.survivedCount >= CFG(c => c.Nights1, 1) },
        new TitleDef { Id = "t_three",        Buff = "buffXinTitleThree",        Label = "三夜", Gain = "耐力 +2",     Meet = s => s.survivedCount >= CFG(c => c.Nights2, 3) },
        new TitleDef { Id = "t_ten",          Buff = "buffXinTitleTen",          Label = "十夜", Gain = "生命 +5",     Meet = s => s.survivedCount >= CFG(c => c.Nights3, 10) },
        new TitleDef { Id = "t_master",       Buff = "buffXinTitleMaster",       Label = "主宰", Gain = "生命 +10 耐力 +10",     Meet = s => s.survivedCount >= CFG(c => c.Nights4, 20) },
        new TitleDef { Id = "t_streakfire",   Buff = "buffXinTitleStreak",       Label = "连胜之火", Gain = "生命 +3", Meet = s => s.streak >= CFG(c => c.Streak1, 3) },
        new TitleDef { Id = "t_eternalflame", Buff = "buffXinTitleEternalflame", Label = "不灭传火", Gain = "生命 +4", Meet = s => s.streak >= CFG(c => c.Streak2, 5) },
        new TitleDef { Id = "t_ironwall",     Buff = "buffXinTitleIronwall",     Label = "铁壁黎明", Gain = "物抗 +2", Meet = s => ST(s).lowDamagePasses >= 1 },
        // 单夜击杀档：阈值在 cfg [Titles] NightKill1/NightKill2（已按 80% 下调为 100 / 300）
        new TitleDef { Id = "t_bmbutcher",    Buff = "buffXinTitleBmbutcher",    Label = "屠宰之夜", Gain = "伤害 +1%", Meet = s => s.career != null && s.career.worstNightKills >= CFG(c => c.NightKill1, 100) },
        new TitleDef { Id = "t_hordeking",    Buff = "buffXinTitleHordeking",    Label = "尸潮之王", Gain = "伤害 +2%", Meet = s => s.career != null && s.career.worstNightKills >= CFG(c => c.NightKill2, 300) },

        // ---- 击杀（6，阈值在 cfg [Titles]，已按 80% 下调）----
        // 命名规则（用户 2026-11-08 约定）：按档位命名，百尸 / 千尸 / 万尸 分别对应 百杀 / 千杀 / 万杀。
        // ⚠ 禁用「X人斩」类命名（易与历史事件联想，涉及南京大屠杀相关词汇），一律用「尸」等纯游戏语义字。
        // 原版 entityclasses 共 175 个 zombie 类（38 基础种 + 137 变体，变体各自算独立种类）
        new TitleDef { Id = "t_hunter",       Buff = "buffXinTitleHunter",       Label = "百尸", Gain = "伤害 +1%",     Meet = s => ST(s).killsTotal >= CFG(c => c.KillsHunter, 100) },
        new TitleDef { Id = "t_hundred",      Buff = "buffXinTitleHundred",      Label = "千尸", Gain = "伤害 +1%",     Meet = s => ST(s).killsTotal >= CFG(c => c.KillsThousand, 1000) },
        new TitleDef { Id = "t_threehundred", Buff = "buffXinTitleThreeHundred", Label = "万尸", Gain = "伤害 +2%",     Meet = s => ST(s).killsTotal >= CFG(c => c.KillsMyriad, 4000) },
        new TitleDef { Id = "t_bestiary1",    Buff = "buffXinTitleBestiary1",    Label = "物种图鉴", Gain = "搜刮 +2%", Meet = s => ST(s).SpeciesCount >= CFG(c => c.Species1, 4) },
        new TitleDef { Id = "t_bestiary2",    Buff = "buffXinTitleBestiary2",    Label = "深入图鉴", Gain = "搜刮 +3%", Meet = s => ST(s).SpeciesCount >= CFG(c => c.Species2, 7) },
        new TitleDef { Id = "t_bestiary3",    Buff = "buffXinTitleBestiary3",    Label = "全会图鉴", Gain = "搜刮 +5%", Meet = s => ST(s).SpeciesCount >= CFG(c => c.Species3, 10) },

        // ---- 经济 / 商人（4，按公爵币金额防刷；阈值已按 80% 下调） ----
        new TitleDef { Id = "t_regular",      Buff = "buffXinTitleRegular",      Label = "常客", Gain = "买价 -1%",     Meet = s => ST(s).buyDukes >= CFGL(c => c.BuyRegular, 1000) },
        new TitleDef { Id = "t_bigbuyer",     Buff = "buffXinTitleBigbuyer",     Label = "大客户", Gain = "买价 -2%",   Meet = s => ST(s).buyDukes >= CFGL(c => c.BuyBig, 5000) },
        new TitleDef { Id = "t_supplier",     Buff = "buffXinTitleSupplier",     Label = "供货商", Gain = "卖价 +2%",   Meet = s => ST(s).sellDukes >= CFGL(c => c.SellSupplier, 1000) },
        new TitleDef { Id = "t_tycoon",       Buff = "buffXinTitleTycoon",       Label = "富甲一方", Gain = "买价 -2%", Meet = s => ST(s).bankBalance >= CFGL(c => c.BankTycoon, 10000) },

        // ---- 制作 / 建造 / 维修（5，阈值已按 80% 下调） ----
        new TitleDef { Id = "t_crafter",      Buff = "buffXinTitleCrafter",      Label = "工匠", Gain = "造速 +5%",     Meet = s => ST(s).craftCount >= CFG(c => c.Craft1, 20) },
        new TitleDef { Id = "t_mastercraft",  Buff = "buffXinTitleMastercraft",  Label = "大师工匠", Gain = "造速 +10%", Meet = s => ST(s).craftCount >= CFG(c => c.Craft2, 100) },
        new TitleDef { Id = "t_architect",    Buff = "buffXinTitleArchitect",    Label = "建筑师", Gain = "负重 +3",   Meet = s => ST(s).placeCount >= CFG(c => c.PlaceBlocks, 100) },
        new TitleDef { Id = "t_miner",        Buff = "buffXinTitleMiner",        Label = "矿工", Gain = "采集 +5%",     Meet = s => ST(s).destroyCount >= CFG(c => c.DestroyBlocks, 200) },
        new TitleDef { Id = "t_repairman",    Buff = "buffXinTitleRepairman",    Label = "维修工", Gain = "耐久 +5%",   Meet = s => ST(s).repairCount >= CFG(c => c.Repairs, 10) },

        // ---- 生存 / 探索（3，阈值已按 80% 下调） ----
        new TitleDef { Id = "t_veteran",      Buff = "buffXinTitleVeteran",      Label = "老油条", Gain = "生命 +5",   Meet = s => ST(s).daysSurvived >= CFG(c => c.DaysSurvived, 6) },
        new TitleDef { Id = "t_longmarch",    Buff = "buffXinTitleLongmarch",    Label = "长征", Gain = "移速 +2%",     Meet = s => ST(s).distanceMoved >= CFG(c => c.DistanceMeters, 2000) },
        new TitleDef { Id = "t_harvester",    Buff = "buffXinTitleHarvester",    Label = "采集者", Gain = "采集 +3%",   Meet = s => ST(s).harvestCount >= CFG(c => c.Harvests, 100) },

        // ---- 宠物 / 专精（3，阈值已按 80% 下调） ----
        new TitleDef { Id = "t_beastmaster",  Buff = "buffXinTitleBeastmaster",  Label = "驯兽师", Gain = "生命 +3",   Meet = s => ST(s).petsTamedTotal >= CFG(c => c.PetsTamed, 1) },
        new TitleDef { Id = "t_meleemaster",  Buff = "buffXinTitleMeleemaster",  Label = "近战宗师", Gain = "伤害 +2%", Meet = s => SpecLevel(s, "melee", CFG(c => c.SpecLevelReq, 1)) },
        new TitleDef { Id = "t_gunmaster",    Buff = "buffXinTitleGunmaster",    Label = "枪王", Gain = "伤害 +2%",     Meet = s => SpecLevel(s, "ranged", CFG(c => c.SpecLevelReq, 1)) },
        new TitleDef { Id = "t_ach_a1", Buff = "buffXinTitleAchA1", Label = "五十夜", Gain = "生命 +6", Meet = s => s.survivedCount >= 50 },
        new TitleDef { Id = "t_ach_a2", Buff = "buffXinTitleAchA2", Label = "十连", Gain = "生命 +6", Meet = s => s.streak >= 10 },
        new TitleDef { Id = "t_ach_a3", Buff = "buffXinTitleAchA3", Label = "十五连", Gain = "生命 +8", Meet = s => s.streak >= 15 },
        new TitleDef { Id = "t_ach_a4", Buff = "buffXinTitleAchA4", Label = "铁壁·二", Gain = "物抗 +3", Meet = s => ST(s).lowDamagePasses >= 3 },
        new TitleDef { Id = "t_ach_a5", Buff = "buffXinTitleAchA5", Label = "铁壁·三", Gain = "物抗 +5", Meet = s => ST(s).lowDamagePasses >= 10 },
        new TitleDef { Id = "t_ach_a6", Buff = "buffXinTitleAchA6", Label = "首夜无死", Gain = "生命 +3", Meet = s => ST(s).nightZeroDeath >= 1 },
        new TitleDef { Id = "t_ach_a7", Buff = "buffXinTitleAchA7", Label = "三夜无死", Gain = "生命 +3", Meet = s => ST(s).nightZeroDeath >= 3 },
        new TitleDef { Id = "t_ach_a8", Buff = "buffXinTitleAchA8", Label = "八夜无死", Gain = "生命 +5", Meet = s => ST(s).nightZeroDeath >= 8 },
        new TitleDef { Id = "t_ach_a9", Buff = "buffXinTitleAchA9", Label = "七连", Gain = "生命 +5", Meet = s => s.streak >= 7 },
        new TitleDef { Id = "t_ach_a10", Buff = "buffXinTitleAchA10", Label = "二十连", Gain = "生命 +10", Meet = s => s.streak >= 20 },
        new TitleDef { Id = "t_ach_a11", Buff = "buffXinTitleAchA11", Label = "血月百夜", Gain = "生命 +12", Meet = s => s.survivedCount >= 100 },
        new TitleDef { Id = "t_ach_b1", Buff = "buffXinTitleAchB1", Label = "三百尸", Gain = "伤害 +1%", Meet = s => ST(s).killsTotal >= 300 },
        new TitleDef { Id = "t_ach_b2", Buff = "buffXinTitleAchB2", Label = "五百尸", Gain = "伤害 +1%", Meet = s => ST(s).killsTotal >= 500 },
        new TitleDef { Id = "t_ach_b3", Buff = "buffXinTitleAchB3", Label = "千五百尸", Gain = "伤害 +1%", Meet = s => ST(s).killsTotal >= 1500 },
        new TitleDef { Id = "t_ach_b4", Buff = "buffXinTitleAchB4", Label = "两千尸", Gain = "伤害 +1%", Meet = s => ST(s).killsTotal >= 2000 },
        new TitleDef { Id = "t_ach_b5", Buff = "buffXinTitleAchB5", Label = "三千尸", Gain = "伤害 +1%", Meet = s => ST(s).killsTotal >= 3000 },
        new TitleDef { Id = "t_ach_b6", Buff = "buffXinTitleAchB6", Label = "五千尸", Gain = "伤害 +2%", Meet = s => ST(s).killsTotal >= 5000 },
        new TitleDef { Id = "t_ach_b7", Buff = "buffXinTitleAchB7", Label = "七千五", Gain = "伤害 +2%", Meet = s => ST(s).killsTotal >= 7500 },
        new TitleDef { Id = "t_ach_b8", Buff = "buffXinTitleAchB8", Label = "万尸整", Gain = "伤害 +2%", Meet = s => ST(s).killsTotal >= 10000 },
        new TitleDef { Id = "t_ach_b9", Buff = "buffXinTitleAchB9", Label = "一万五", Gain = "伤害 +2%", Meet = s => ST(s).killsTotal >= 15000 },
        new TitleDef { Id = "t_ach_b10", Buff = "buffXinTitleAchB10", Label = "两万五", Gain = "伤害 +3%", Meet = s => ST(s).killsTotal >= 25000 },
        new TitleDef { Id = "t_ach_b11", Buff = "buffXinTitleAchB11", Label = "三万五", Gain = "伤害 +3%", Meet = s => ST(s).killsTotal >= 35000 },
        new TitleDef { Id = "t_ach_b12", Buff = "buffXinTitleAchB12", Label = "五万尸", Gain = "伤害 +4%", Meet = s => ST(s).killsTotal >= 50000 },
        new TitleDef { Id = "t_ach_b13", Buff = "buffXinTitleAchB13", Label = "七万五", Gain = "伤害 +5%", Meet = s => ST(s).killsTotal >= 75000 },
        new TitleDef { Id = "t_ach_b14", Buff = "buffXinTitleAchB14", Label = "十杀一日", Gain = "伤害 +1%", Meet = s => ST(s).dayKillsBest >= 10 },
        new TitleDef { Id = "t_ach_b15", Buff = "buffXinTitleAchB15", Label = "五十杀一日", Gain = "伤害 +1%", Meet = s => ST(s).dayKillsBest >= 50 },
        new TitleDef { Id = "t_ach_b16", Buff = "buffXinTitleAchB16", Label = "百杀一日", Gain = "伤害 +2%", Meet = s => ST(s).dayKillsBest >= 100 },
        new TitleDef { Id = "t_ach_b17", Buff = "buffXinTitleAchB17", Label = "两百杀一日", Gain = "伤害 +3%", Meet = s => ST(s).dayKillsBest >= 200 },
        new TitleDef { Id = "t_ach_b18", Buff = "buffXinTitleAchB18", Label = "图鉴五", Gain = "搜刮 +1%", Meet = s => ST(s).SpeciesCount >= 5 },
        new TitleDef { Id = "t_ach_b19", Buff = "buffXinTitleAchB19", Label = "图鉴十五", Gain = "搜刮 +2%", Meet = s => ST(s).SpeciesCount >= 15 },
        new TitleDef { Id = "t_ach_b20", Buff = "buffXinTitleAchB20", Label = "图鉴二十", Gain = "搜刮 +3%", Meet = s => ST(s).SpeciesCount >= 20 },
        new TitleDef { Id = "t_ach_b21", Buff = "buffXinTitleAchB21", Label = "图鉴三十", Gain = "搜刮 +5%", Meet = s => ST(s).SpeciesCount >= 30 },
        new TitleDef { Id = "t_ach_b22", Buff = "buffXinTitleAchB22", Label = "图鉴四十", Gain = "搜刮 +6%", Meet = s => ST(s).SpeciesCount >= 40 },
        new TitleDef { Id = "t_ach_b23", Buff = "buffXinTitleAchB23", Label = "图鉴六十", Gain = "搜刮 +7%", Meet = s => ST(s).SpeciesCount >= 60 },
        new TitleDef { Id = "t_ach_b24", Buff = "buffXinTitleAchB24", Label = "双修猎手", Gain = "伤害 +2%", Meet = s => ST(s).meleeKills >= 1000 && ST(s).rangedKills >= 1000 },
        new TitleDef { Id = "t_ach_c1", Buff = "buffXinTitleAchC1", Label = "近战百杀", Gain = "伤害 +1%", Meet = s => ST(s).meleeKills >= 100 },
        new TitleDef { Id = "t_ach_c2", Buff = "buffXinTitleAchC2", Label = "近战千杀", Gain = "伤害 +2%", Meet = s => ST(s).meleeKills >= 1000 },
        new TitleDef { Id = "t_ach_c3", Buff = "buffXinTitleAchC3", Label = "近战五千", Gain = "伤害 +3%", Meet = s => ST(s).meleeKills >= 5000 },
        new TitleDef { Id = "t_ach_c4", Buff = "buffXinTitleAchC4", Label = "远程百杀", Gain = "伤害 +1%", Meet = s => ST(s).rangedKills >= 100 },
        new TitleDef { Id = "t_ach_c5", Buff = "buffXinTitleAchC5", Label = "远程千杀", Gain = "伤害 +2%", Meet = s => ST(s).rangedKills >= 1000 },
        new TitleDef { Id = "t_ach_c6", Buff = "buffXinTitleAchC6", Label = "远程五千", Gain = "伤害 +3%", Meet = s => ST(s).rangedKills >= 5000 },
        new TitleDef { Id = "t_ach_c7", Buff = "buffXinTitleAchC7", Label = "大主顾", Gain = "买价 -2%", Meet = s => ST(s).buyDukes >= 20000 },
        new TitleDef { Id = "t_ach_c8", Buff = "buffXinTitleAchC8", Label = "金主", Gain = "买价 -3%", Meet = s => ST(s).buyDukes >= 50000 },
        new TitleDef { Id = "t_ach_c9", Buff = "buffXinTitleAchC9", Label = "供货商二", Gain = "卖价 +2%", Meet = s => ST(s).sellDukes >= 5000 },
        new TitleDef { Id = "t_ach_c10", Buff = "buffXinTitleAchC10", Label = "供货商三", Gain = "卖价 +3%", Meet = s => ST(s).sellDukes >= 20000 },
        new TitleDef { Id = "t_ach_d1", Buff = "buffXinTitleAchD1", Label = "供货商四", Gain = "卖价 +4%", Meet = s => ST(s).sellDukes >= 50000 },
        new TitleDef { Id = "t_ach_d2", Buff = "buffXinTitleAchD2", Label = "银行家", Gain = "买价 -2%", Meet = s => ST(s).bankBalance >= 50000 },
        new TitleDef { Id = "t_ach_d3", Buff = "buffXinTitleAchD3", Label = "银行巨头", Gain = "买价 -3%", Meet = s => ST(s).bankBalance >= 200000 },
        new TitleDef { Id = "t_ach_d4", Buff = "buffXinTitleAchD4", Label = "盲盒十", Gain = "搜刮 +1%", Meet = s => ST(s).boxesOpened >= 10 },
        new TitleDef { Id = "t_ach_d5", Buff = "buffXinTitleAchD5", Label = "盲盒五十", Gain = "搜刮 +2%", Meet = s => ST(s).boxesOpened >= 50 },
        new TitleDef { Id = "t_ach_d6", Buff = "buffXinTitleAchD6", Label = "盲盒二百", Gain = "搜刮 +3%", Meet = s => ST(s).boxesOpened >= 200 },
        new TitleDef { Id = "t_ach_d7", Buff = "buffXinTitleAchD7", Label = "工匠三", Gain = "造速 +5%", Meet = s => ST(s).craftCount >= 500 },
        new TitleDef { Id = "t_ach_d8", Buff = "buffXinTitleAchD8", Label = "工匠四", Gain = "造速 +8%", Meet = s => ST(s).craftCount >= 1000 },
        new TitleDef { Id = "t_ach_d9", Buff = "buffXinTitleAchD9", Label = "建筑二", Gain = "负重 +3", Meet = s => ST(s).placeCount >= 1000 },
        new TitleDef { Id = "t_ach_d10", Buff = "buffXinTitleAchD10", Label = "建筑三", Gain = "负重 +5", Meet = s => ST(s).placeCount >= 5000 },
        new TitleDef { Id = "t_ach_d11", Buff = "buffXinTitleAchD11", Label = "矿工二", Gain = "采集 +3%", Meet = s => ST(s).destroyCount >= 1000 },
        new TitleDef { Id = "t_ach_e1", Buff = "buffXinTitleAchE1", Label = "矿工三", Gain = "采集 +5%", Meet = s => ST(s).destroyCount >= 5000 },
        new TitleDef { Id = "t_ach_e2", Buff = "buffXinTitleAchE2", Label = "维修二", Gain = "耐久 +5%", Meet = s => ST(s).repairCount >= 50 },
        new TitleDef { Id = "t_ach_e3", Buff = "buffXinTitleAchE3", Label = "维修三", Gain = "耐久 +8%", Meet = s => ST(s).repairCount >= 200 },
        new TitleDef { Id = "t_ach_e4", Buff = "buffXinTitleAchE4", Label = "采集二", Gain = "采集 +3%", Meet = s => ST(s).harvestCount >= 1000 },
        new TitleDef { Id = "t_ach_e5", Buff = "buffXinTitleAchE5", Label = "采集三", Gain = "采集 +5%", Meet = s => ST(s).harvestCount >= 5000 },
        new TitleDef { Id = "t_ach_e6", Buff = "buffXinTitleAchE6", Label = "全能匠", Gain = "造速 +5%", Meet = s => ST(s).craftCount >= 1000 && ST(s).placeCount >= 1000 && ST(s).destroyCount >= 1000 },
        new TitleDef { Id = "t_ach_e7", Buff = "buffXinTitleAchE7", Label = "老油条二", Gain = "生命 +5", Meet = s => ST(s).daysSurvived >= 15 },
        new TitleDef { Id = "t_ach_e8", Buff = "buffXinTitleAchE8", Label = "老油条三", Gain = "生命 +8", Meet = s => ST(s).daysSurvived >= 30 },
        new TitleDef { Id = "t_ach_e9", Buff = "buffXinTitleAchE9", Label = "老油条四", Gain = "生命 +10", Meet = s => ST(s).daysSurvived >= 60 },
        new TitleDef { Id = "t_ach_e10", Buff = "buffXinTitleAchE10", Label = "老油条五", Gain = "生命 +12", Meet = s => ST(s).daysSurvived >= 100 },
        new TitleDef { Id = "t_ach_e11", Buff = "buffXinTitleAchE11", Label = "长征二", Gain = "移速 +2%", Meet = s => ST(s).distanceMoved >= 10000 },
        new TitleDef { Id = "t_ach_f1", Buff = "buffXinTitleAchF1", Label = "长征三", Gain = "移速 +3%", Meet = s => ST(s).distanceMoved >= 50000 },
        new TitleDef { Id = "t_ach_f2", Buff = "buffXinTitleAchF2", Label = "长征四", Gain = "移速 +4%", Meet = s => ST(s).distanceMoved >= 100000 },
        new TitleDef { Id = "t_ach_f3", Buff = "buffXinTitleAchF3", Label = "驯兽二", Gain = "生命 +2", Meet = s => ST(s).petsTamedTotal >= 3 },
        new TitleDef { Id = "t_ach_f4", Buff = "buffXinTitleAchF4", Label = "驯兽三", Gain = "生命 +3", Meet = s => ST(s).petsTamedTotal >= 5 },
        new TitleDef { Id = "t_ach_f5", Buff = "buffXinTitleAchF5", Label = "驯兽四", Gain = "生命 +4", Meet = s => ST(s).petsTamedTotal >= 10 },
        new TitleDef { Id = "t_ach_f6", Buff = "buffXinTitleAchF6", Label = "驯兽五", Gain = "生命 +5", Meet = s => ST(s).petsTamedTotal >= 20 },
        new TitleDef { Id = "t_ach_f7", Buff = "buffXinTitleAchF7", Label = "近战专精三", Gain = "伤害 +2%", Meet = s => SpecLevel(s, "melee", 3) },
        new TitleDef { Id = "t_ach_f8", Buff = "buffXinTitleAchF8", Label = "远程专精三", Gain = "伤害 +2%", Meet = s => SpecLevel(s, "ranged", 3) },
        new TitleDef { Id = "t_ach_f9", Buff = "buffXinTitleAchF9", Label = "弓箭专精三", Gain = "伤害 +2%", Meet = s => SpecLevel(s, "bow", 3) },
        new TitleDef { Id = "t_ach_g1", Buff = "buffXinTitleAchG1", Label = "三修专精", Gain = "伤害 +2%", Meet = s => SpecLevel(s, "melee", 1) && SpecLevel(s, "ranged", 1) && SpecLevel(s, "bow", 1) },
        new TitleDef { Id = "t_ach_g2", Buff = "buffXinTitleAchG2", Label = "三修大师", Gain = "伤害 +4%", Meet = s => SpecLevel(s, "melee", 3) && SpecLevel(s, "ranged", 3) && SpecLevel(s, "bow", 3) },
        new TitleDef { Id = "t_ach_g3", Buff = "buffXinTitleAchG3", Label = "不死之身", Gain = "生命 +5", Meet = s => ST(s).deathsTotal == 0 && ST(s).daysSurvived >= 10 },
        new TitleDef { Id = "t_ach_g4", Buff = "buffXinTitleAchG4", Label = "血月五百", Gain = "伤害 +2%", Meet = s => s.career != null && s.career.worstNightKills >= 500 },
        new TitleDef { Id = "t_ach_g5", Buff = "buffXinTitleAchG5", Label = "血月八百", Gain = "伤害 +4%", Meet = s => s.career != null && s.career.worstNightKills >= 800 },
        new TitleDef { Id = "t_ach_g6", Buff = "buffXinTitleAchG6", Label = "血月千五", Gain = "伤害 +5%", Meet = s => s.career != null && s.career.worstNightKills >= 1500 },
        new TitleDef { Id = "t_ach_g7", Buff = "buffXinTitleAchG7", Label = "采集者二", Gain = "采集 +2%", Meet = s => ST(s).harvestCount >= 300 },
        new TitleDef { Id = "t_ach_g8", Buff = "buffXinTitleAchG8", Label = "初学者", Gain = "造速 +3%", Meet = s => ST(s).craftCount >= 50 },
        new TitleDef { Id = "t_ach_g9", Buff = "buffXinTitleAchG9", Label = "建筑师二", Gain = "负重 +2", Meet = s => ST(s).placeCount >= 300 },
        new TitleDef { Id = "t_ach_g10", Buff = "buffXinTitleAchG10", Label = "矿工一", Gain = "采集 +2%", Meet = s => ST(s).destroyCount >= 500 },
        new TitleDef { Id = "t_ach_g11", Buff = "buffXinTitleAchG11", Label = "维修一", Gain = "耐久 +3%", Meet = s => ST(s).repairCount >= 20 },
        new TitleDef { Id = "t_ach_g12", Buff = "buffXinTitleAchG12", Label = "采集一", Gain = "采集 +1%", Meet = s => ST(s).harvestCount >= 100 },
        new TitleDef { Id = "t_ach_g13", Buff = "buffXinTitleAchG13", Label = "工匠一", Gain = "造速 +2%", Meet = s => ST(s).craftCount >= 20 },
        new TitleDef { Id = "t_ach_g14", Buff = "buffXinTitleAchG14", Label = "十夜无死", Gain = "生命 +6", Meet = s => ST(s).nightZeroDeath >= 10 },
    };

    public void ApplyTitles(EntityPlayerLocal player)
    {
        if (!Config.TitlesEnabled)
        {
            foreach (var t in TitleDefs) RemoveIfPresent(player, t.Buff);
            return;
        }

        // 解锁（幂等，达条件即记一次）。多条同时达成时合并成一条 toast，避免刷屏。
        List<string> justUnlocked = null;
        foreach (var t in TitleDefs)
        {
            if (State.titles.Contains(t.Id)) continue;
            if (!t.Meet(State)) continue;
            State.titles.Add(t.Id);
            SaveState();
            XinLog.Info($"称号达成：{t.Label}（{t.Id}）—— 条件已满足，可在控制中心·生涯页佩戴");
            if (justUnlocked == null) justUnlocked = new List<string>();
            justUnlocked.Add(t.Label);
        }
        if (justUnlocked != null)
        {
            string names = string.Join("、", justUnlocked);
            string msg = justUnlocked.Count == 1
                ? $"★ 称号达成：{names}　条件已满足，可在控制中心·生涯页佩戴"
                : $"★ 达成 {justUnlocked.Count} 个称号：{names}　可在控制中心·生涯页佩戴";
            Toast(player, msg);
            XinLog.Info($"称号提示已弹出：{msg}");
        }

        // 佩戴：可同时佩戴多个（2026-11-08 改）；同组互斥由 ToggleTitle 保证
        var eq = State.equippedTitles;
        if (eq == null) eq = State.equippedTitles = new List<string>();
        foreach (var t in TitleDefs)
        {
            if (eq.Contains(t.Id)) EnsureBuff(player, t.Buff);
            else RemoveIfPresent(player, t.Buff);
        }

        // 状态栏只留一个「称号增益」图标：文字说明由这里动态刷新
        RefreshTitleSummary(player, eq);
    }


    // ================= 称号汇总（状态栏只显示 1 个图标） =================
    //
    // 2026-11-08 用户要求：状态栏不再铺开全部称号图标，只留一个「称号增益」图标，
    // 图标说明里列出当前已佩戴的称号及各自增益，布局紧凑。
    // 做法：30 个称号 buff 在 buffs.xml 里设为 hidden="true"（效果照常生效、只是不显示），
    // 只留 buffXinTitleSummary 一个显示项；它的说明直接改 BuffClass.Description
    // （UI 读的是这个字段，见 assembly_csharp_full.txt:360813），角标显示佩戴数量。

    const string TitleSummaryBuff = "buffXinTitleSummary";

    void RefreshTitleSummary(EntityPlayerLocal player, List<string> eq)
    {
        if (player == null) return;
        try
        {
            int count = eq != null ? eq.Count : 0;
            string desc;
            if (count == 0)
            {
                desc = "称号增益：当前未佩戴称号（在控制中心·生涯页佩戴）";
            }
            else
            {
                var parts = new List<string>();
                foreach (string id in eq)
                {
                    var def = FindTitle(id);
                    if (def == null) continue;
                    parts.Add(string.IsNullOrEmpty(def.Gain)
                        ? def.Label
                        : def.Label + "（" + def.Gain + "）");
                }
                desc = "已佩戴 " + count + " 个称号：" + string.Join("、", parts);
            }

            // 说明文字：BuffClass.Description 是实例字段，改写后 UI 立即读到新值
            // BuffClass 本身没有查找方法，静态入口是 BuffManager.GetBuff（反编译 :190561）
            var bc = BuffManager.GetBuff(TitleSummaryBuff);
            if (bc != null && bc.Description != desc) bc.Description = desc;

            // 角标数字 = 佩戴数量（紧凑，避免长文本占状态栏）
            SetVar(player, "$xinTitleCount", count);
            EnsureBuff(player, TitleSummaryBuff);
        }
        catch (Exception e)
        {
            XinLog.Warn($"刷新称号汇总失败: {e.Message}");
        }
    }

    // ================= 称号佩戴（多选 + 同组只留最高档） =================
    //
    // 组与档位用查表维护（不改 30 条 TitleDef 定义）：
    //   同组的称号是"递进档位"（百杀/千杀/万杀），只能戴最高档；
    //   不在表里的称号各自独档（group = id 本身），互不影响、可全部佩戴。

    static readonly Dictionary<string, string> TitleGroup = new Dictionary<string, string>
    {
        { "t_survivor", "nights" }, { "t_three", "nights" }, { "t_ten", "nights" }, { "t_master", "nights" },
        { "t_streakfire", "streak" }, { "t_eternalflame", "streak" },
        { "t_bmbutcher", "nightkill" }, { "t_hordeking", "nightkill" },
        { "t_hunter", "kills" }, { "t_hundred", "kills" }, { "t_threehundred", "kills" },
        { "t_bestiary1", "bestiary" }, { "t_bestiary2", "bestiary" }, { "t_bestiary3", "bestiary" },
        { "t_regular", "buy" }, { "t_bigbuyer", "buy" },
        { "t_crafter", "craft" }, { "t_mastercraft", "craft" },
        { "t_ach_c7", "g_buy" },
        { "t_ach_d2", "g_buy" },
        { "t_ach_c8", "g_buy" },
        { "t_ach_d3", "g_buy" },
        { "t_ach_g9", "g_carry" },
        { "t_ach_d9", "g_carry" },
        { "t_ach_d10", "g_carry" },
        { "t_ach_g13", "g_craft" },
        { "t_ach_g8", "g_craft" },
        { "t_ach_d7", "g_craft" },
        { "t_ach_e6", "g_craft" },
        { "t_ach_d8", "g_craft" },
        { "t_ach_b1", "g_damage" },
        { "t_ach_b14", "g_damage" },
        { "t_ach_b15", "g_damage" },
        { "t_ach_b2", "g_damage" },
        { "t_ach_b3", "g_damage" },
        { "t_ach_b4", "g_damage" },
        { "t_ach_b5", "g_damage" },
        { "t_ach_c1", "g_damage" },
        { "t_ach_c4", "g_damage" },
        { "t_ach_b16", "g_damage" },
        { "t_ach_b24", "g_damage" },
        { "t_ach_b6", "g_damage" },
        { "t_ach_b7", "g_damage" },
        { "t_ach_b8", "g_damage" },
        { "t_ach_b9", "g_damage" },
        { "t_ach_c2", "g_damage" },
        { "t_ach_c5", "g_damage" },
        { "t_ach_f7", "g_damage" },
        { "t_ach_f8", "g_damage" },
        { "t_ach_f9", "g_damage" },
        { "t_ach_g1", "g_damage" },
        { "t_ach_g4", "g_damage" },
        { "t_ach_b10", "g_damage" },
        { "t_ach_b11", "g_damage" },
        { "t_ach_b17", "g_damage" },
        { "t_ach_c3", "g_damage" },
        { "t_ach_c6", "g_damage" },
        { "t_ach_b12", "g_damage" },
        { "t_ach_g2", "g_damage" },
        { "t_ach_g5", "g_damage" },
        { "t_ach_b13", "g_damage" },
        { "t_ach_g6", "g_damage" },
        { "t_ach_g11", "g_degrade" },
        { "t_ach_e2", "g_degrade" },
        { "t_ach_e3", "g_degrade" },
        { "t_ach_g12", "g_harvest" },
        { "t_ach_g10", "g_harvest" },
        { "t_ach_g7", "g_harvest" },
        { "t_ach_d11", "g_harvest" },
        { "t_ach_e4", "g_harvest" },
        { "t_ach_e1", "g_harvest" },
        { "t_ach_e5", "g_harvest" },
        { "t_ach_f3", "g_health" },
        { "t_ach_a6", "g_health" },
        { "t_ach_a7", "g_health" },
        { "t_ach_f4", "g_health" },
        { "t_ach_f5", "g_health" },
        { "t_ach_a8", "g_health" },
        { "t_ach_a9", "g_health" },
        { "t_ach_e7", "g_health" },
        { "t_ach_f6", "g_health" },
        { "t_ach_g3", "g_health" },
        { "t_ach_a1", "g_health" },
        { "t_ach_a2", "g_health" },
        { "t_ach_g14", "g_health" },
        { "t_ach_a3", "g_health" },
        { "t_ach_e8", "g_health" },
        { "t_ach_a10", "g_health" },
        { "t_ach_e9", "g_health" },
        { "t_ach_a11", "g_health" },
        { "t_ach_e10", "g_health" },
        { "t_ach_b18", "g_loot" },
        { "t_ach_d4", "g_loot" },
        { "t_ach_b19", "g_loot" },
        { "t_ach_d5", "g_loot" },
        { "t_ach_b20", "g_loot" },
        { "t_ach_d6", "g_loot" },
        { "t_ach_b21", "g_loot" },
        { "t_ach_b22", "g_loot" },
        { "t_ach_b23", "g_loot" },
        { "t_ach_a4", "g_resist" },
        { "t_ach_a5", "g_resist" },
        { "t_ach_e11", "g_run" },
        { "t_ach_f1", "g_run" },
        { "t_ach_f2", "g_run" },
        { "t_ach_c9", "g_sell" },
        { "t_ach_c10", "g_sell" },
        { "t_ach_d1", "g_sell" },
    };

    static readonly Dictionary<string, int> TitleTier = new Dictionary<string, int>
    {
        { "t_survivor", 1 }, { "t_three", 2 }, { "t_ten", 3 }, { "t_master", 4 },
        { "t_streakfire", 1 }, { "t_eternalflame", 2 },
        { "t_bmbutcher", 1 }, { "t_hordeking", 2 },
        { "t_hunter", 1 }, { "t_hundred", 2 }, { "t_threehundred", 3 },
        { "t_bestiary1", 1 }, { "t_bestiary2", 2 }, { "t_bestiary3", 3 },
        { "t_regular", 1 }, { "t_bigbuyer", 2 },
        { "t_crafter", 1 }, { "t_mastercraft", 2 },
        { "t_ach_c7", 1 },
        { "t_ach_d2", 2 },
        { "t_ach_c8", 3 },
        { "t_ach_d3", 4 },
        { "t_ach_g9", 1 },
        { "t_ach_d9", 2 },
        { "t_ach_d10", 3 },
        { "t_ach_g13", 1 },
        { "t_ach_g8", 2 },
        { "t_ach_d7", 3 },
        { "t_ach_e6", 4 },
        { "t_ach_d8", 5 },
        { "t_ach_b1", 1 },
        { "t_ach_b14", 2 },
        { "t_ach_b15", 3 },
        { "t_ach_b2", 4 },
        { "t_ach_b3", 5 },
        { "t_ach_b4", 6 },
        { "t_ach_b5", 7 },
        { "t_ach_c1", 8 },
        { "t_ach_c4", 9 },
        { "t_ach_b16", 10 },
        { "t_ach_b24", 11 },
        { "t_ach_b6", 12 },
        { "t_ach_b7", 13 },
        { "t_ach_b8", 14 },
        { "t_ach_b9", 15 },
        { "t_ach_c2", 16 },
        { "t_ach_c5", 17 },
        { "t_ach_f7", 18 },
        { "t_ach_f8", 19 },
        { "t_ach_f9", 20 },
        { "t_ach_g1", 21 },
        { "t_ach_g4", 22 },
        { "t_ach_b10", 23 },
        { "t_ach_b11", 24 },
        { "t_ach_b17", 25 },
        { "t_ach_c3", 26 },
        { "t_ach_c6", 27 },
        { "t_ach_b12", 28 },
        { "t_ach_g2", 29 },
        { "t_ach_g5", 30 },
        { "t_ach_b13", 31 },
        { "t_ach_g6", 32 },
        { "t_ach_g11", 1 },
        { "t_ach_e2", 2 },
        { "t_ach_e3", 3 },
        { "t_ach_g12", 1 },
        { "t_ach_g10", 2 },
        { "t_ach_g7", 3 },
        { "t_ach_d11", 4 },
        { "t_ach_e4", 5 },
        { "t_ach_e1", 6 },
        { "t_ach_e5", 7 },
        { "t_ach_f3", 1 },
        { "t_ach_a6", 2 },
        { "t_ach_a7", 3 },
        { "t_ach_f4", 4 },
        { "t_ach_f5", 5 },
        { "t_ach_a8", 6 },
        { "t_ach_a9", 7 },
        { "t_ach_e7", 8 },
        { "t_ach_f6", 9 },
        { "t_ach_g3", 10 },
        { "t_ach_a1", 11 },
        { "t_ach_a2", 12 },
        { "t_ach_g14", 13 },
        { "t_ach_a3", 14 },
        { "t_ach_e8", 15 },
        { "t_ach_a10", 16 },
        { "t_ach_e9", 17 },
        { "t_ach_a11", 18 },
        { "t_ach_e10", 19 },
        { "t_ach_b18", 1 },
        { "t_ach_d4", 2 },
        { "t_ach_b19", 3 },
        { "t_ach_d5", 4 },
        { "t_ach_b20", 5 },
        { "t_ach_d6", 6 },
        { "t_ach_b21", 7 },
        { "t_ach_b22", 8 },
        { "t_ach_b23", 9 },
        { "t_ach_a4", 1 },
        { "t_ach_a5", 2 },
        { "t_ach_e11", 1 },
        { "t_ach_f1", 2 },
        { "t_ach_f2", 3 },
        { "t_ach_c9", 1 },
        { "t_ach_c10", 2 },
        { "t_ach_d1", 3 },
    };

    public static string TitleGroupOf(string id)
    {
        string g;
        return TitleGroup.TryGetValue(id, out g) ? g : id;
    }

    public static int TitleTierOf(string id)
    {
        int t;
        return TitleTier.TryGetValue(id, out t) ? t : 1;
    }

    public static TitleDef FindTitle(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var t in TitleDefs) if (t.Id == id) return t;
        return null;
    }

    /// <summary>该组内「已解锁」的最高档称号 id（没有则 null）。</summary>
    public string HighestTierInGroup(string group)
    {
        string best = null;
        int bestTier = -1;
        foreach (var t in TitleDefs)
        {
            if (TitleGroupOf(t.Id) != group) continue;
            if (!State.titles.Contains(t.Id)) continue;
            int tier = TitleTierOf(t.Id);
            if (tier > bestTier) { bestTier = tier; best = t.Id; }
        }
        return best;
    }

    public bool IsTitleEquipped(string id)
    {
        return State.equippedTitles != null && State.equippedTitles.Contains(id);
    }

    /// <summary>
    /// 同组里是否有「更高档且**正处于佩戴状态**」——界面用来显示"已佩戴更高等级称号"。
    /// 注意判据是 equipped 而不是 unlocked：只解锁了更高档但没戴，低档依然是正常可佩戴项。
    /// </summary>
    public bool HasHigherTierEquipped(string id)
    {
        if (State.equippedTitles == null) return false;
        string group = TitleGroupOf(id);
        int tier = TitleTierOf(id);
        foreach (string eq in State.equippedTitles)
        {
            if (string.IsNullOrEmpty(eq) || eq == id) continue;
            if (TitleGroupOf(eq) != group) continue;
            if (TitleTierOf(eq) > tier) return true;
        }
        return false;
    }

    public List<string> EquippedTitleIds()
    {
        return State.equippedTitles ?? (State.equippedTitles = new List<string>());
    }

    /// <summary>
    /// 切换佩戴：已佩戴则卸下；未佩戴则戴上。
    /// 同组互斥（只能戴一个），但**不再强制升档** —— 玩家可以把高档换成低档（界面上低档按钮显示
    /// "已佩戴更高等级"作为提示，点了仍然照做，只是会用 toast 说明替换了哪个）。
    /// 兼容旧调用：id 传空串 = 全部卸下。
    /// </summary>
    public bool EquipTitle(string id)
    {
        if (string.IsNullOrEmpty(id)) return ClearTitles();

        var def = FindTitle(id);
        if (def == null) return false;
        if (!State.titles.Contains(id)) return false;      // 未解锁
        if (!Config.TitlesEnabled) return false;
        if (State.equippedTitles == null) State.equippedTitles = new List<string>();

        var p = LocalPlayer();

        // 已佩戴 → 卸下
        if (State.equippedTitles.Contains(id))
        {
            State.equippedTitles.Remove(id);
            SaveState();
            if (p != null) ApplyTitles(p);
            XinLog.Info($"卸下称号：{def.Label}（剩余佩戴 {State.equippedTitles.Count} 个）");
            Toast(p, $"已卸下称号：{def.Label}");
            return true;
        }

        // 同组互斥：把同组其它档位摘掉（不判断高低档，尊重玩家选择）
        string group = TitleGroupOf(id);
        string removed = null;
        for (int i = State.equippedTitles.Count - 1; i >= 0; i--)
        {
            string other = State.equippedTitles[i];
            if (other == id || TitleGroupOf(other) != group) continue;
            var od = FindTitle(other);
            removed = od != null ? od.Label : other;
            State.equippedTitles.RemoveAt(i);
        }

        State.equippedTitles.Add(id);
        SaveState();
        if (p != null) ApplyTitles(p);

        string msg = removed != null
            ? $"已佩戴「{def.Label}」（替换了同类的「{removed}」）"
            : $"已佩戴称号：{def.Label}";
        XinLog.Info($"{msg}（共佩戴 {State.equippedTitles.Count} 个）");
        Toast(p, msg);
        return true;
    }

    public bool ClearTitles()
    {
        if (State.equippedTitles != null) State.equippedTitles.Clear();
        SaveState();
        var p = LocalPlayer();
        if (p != null) ApplyTitles(p);
        XinLog.Info($"已卸下全部称号");
        Toast(p, "已卸下全部称号");
        return true;
    }

    // ================= 三、专精（F 模块） =================

    public static readonly string[] SpecKeys = { "melee", "ranged", "bow" };

    public static string SpecLabel(string key)
    {
        switch (key)
        {
            case "melee": return "近战";
            case "ranged": return "枪械";
            case "bow": return "弓弩";
            default: return key;
        }
    }

    public static string SpecBuff(string key) => "buffXinSpec" + (key == "melee" ? "Melee" : key == "ranged" ? "Ranged" : "Bow");

    static float SpecBase(string key)
    {
        switch (key)
        {
            case "melee": return 5f;
            case "ranged": return 3f;
            case "bow": return 5f;
            default: return 0f;
        }
    }

    // 每层收益按 1.2 衰减，累计封顶 SpecBuffCap
    public float SpecBonus(string key)
    {
        var s = State.specs.TryGetValue(key, out var d) ? d : null;
        if (s == null || s.level <= 0) return 0f;
        double baseV = SpecBase(key);
        double total = 0, step = baseV;
        for (int i = 0; i < s.level; i++)
        {
            total += step;
            step /= 1.2;
        }
        return (float)Math.Min(total, Config.SpecBuffCap);
    }

    // 专精伤害倍率（枪/弓/近战各自加成，走 DamageEntity Prefix 施加）
    public float SpecDamageMult(EntityPlayer p)
    {
        if (!Config.SpecEnabled) return 1f;
        string cls = ClassifyWeapon(p);
        if (cls == null) return 1f;
        float bonus = SpecBonus(cls);
        return 1f + bonus / 100f;
    }

    // 专精宣布按键：无 → 近战 → 枪械 → 弓弩 → 无 循环（血月进行中才生效）
    public void HandleSpecKey(EntityPlayerLocal player)
    {
        if (!Config.SpecEnabled) return;
        if (!Input.GetKeyDown(Config.SpecKey)) return;

        if (!State.pendingActive)
        {
            Toast(player, $"今天不是血月，无法宣布专精（血月开始后按 {Config.SpecKey} 循环选择）");
            return;
        }

        string cur = State.pendingSpec;
        string next;
        if (cur == null) next = "melee";
        else if (cur == "melee") next = "ranged";
        else if (cur == "ranged") next = "bow";
        else next = null;

        if (next == null)
        {
            State.pendingSpec = null;
            State.pendingSpecKills = 0;
            State.pendingForeignKills = 0;
            SaveState();
            Toast(player, "已取消本夜专精宣布");
            return;
        }
        AnnounceSpec(next);
    }

    public bool AnnounceSpec(string key)
    {
        if (!Config.SpecEnabled) return false;
        if (Array.IndexOf(SpecKeys, key) < 0) return false;
        if (!State.pendingActive) return false;
        State.pendingSpec = key;
        State.pendingSpecKills = 0;
        State.pendingForeignKills = 0;
        SaveState();
        XinLog.Info($"专精宣布：{SpecLabel(key)}（达标 {Config.SpecKillReq} 杀，违规上限 {Config.SpecViolationKills}）");
        Toast(LocalPlayer(), $"本夜专精：{SpecLabel(key)}——用该类武器击杀 {Config.SpecKillReq} 只即可永久强化");
        return true;
    }

    public void ApplySpecBuffs(EntityPlayerLocal player)
    {
        if (!Config.SpecEnabled)
        {
            foreach (var k in SpecKeys) RemoveIfPresent(player, SpecBuff(k));
            return;
        }
        foreach (var k in SpecKeys)
        {
            float bonus = SpecBonus(k);
            if (bonus <= 0f) { RemoveIfPresent(player, SpecBuff(k)); continue; }
            SetVar(player, "$xinSpec" + k + "Show", bonus);
            EnsureBuff(player, SpecBuff(k));
        }
    }

    // 武器归类：on 原版命名规则（gun* / melee* / 含 Bow）
    public static string ClassifyWeapon(EntityPlayer p)
    {
        try
        {
            var iv = p.inventory.holdingItemItemValue;
            if (iv == null || iv.IsEmpty()) return null;
            var cls = iv.ItemClass;
            if (cls == null) return null;
            string n = cls.Name ?? "";
            if (n.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0) return "bow";
            if (n.StartsWith("gun")) return "ranged";
            if (n.StartsWith("melee")) return "melee";
            return null;
        }
        catch { return null; }
    }
}
