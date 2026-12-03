// ============================================================================
// ZZZ_XinMod_UL · TraderStageProgressBoost v1.0.0（商人等级的进度加成 · 可选）
// 作者：Xinyu莘禹
// 落盘日期：2026-11-11
// ============================================================================
//
// 【需求】任务 R3：把「游戏天数 / 血月次数」作为 TraderStage 的加成项，
//   让商人上架品级不只跟着玩家等级走，也能跟着"实际活了多久"走。
//
// 【为什么必须走 DLL（方案 X 纯 XML 已被排除，实测证据）】
//   1. 商人等级公式是 C# 写死的：EntityPlayer.GetTraderStage（AC:132496）
//        TraderStage = floor( 玩家等级 × (1 + QuestTierMod[派系档-1]) + TraderStage 被动 )
//      里面没有任何天数/血月输入；XML 无法改这条公式。
//   2. 纯 XML 唯一能碰到它的入口是 passive_effect name="TraderStage"。
//      实测 EffectManager.PassiveEffect.ParsePassiveEffect（AC:196147）**只读属性**
//      （name / modifier|operation / value），**完全不读子元素**
//      ⇒ passive_effect 挂不了 requirement / condition 分支，"按区间分支加成"不成立。
//   3. passive_effect 的 value 确实支持 cvar 引用（value="@$cvar"，AC:196180 与
//      Data\Config\buffs.xml:578 实证），但**没有任何 XML 入口能读到"当前天数/血月次数"**
//      （buffs 的 ModifyCVar 只能加常数，triggered_effect 的 requirement 只有
//      PlayerLevel / CVar 这类，没有 GameDay）⇒ 天数进不了 cvar，链条断在这里。
//   ⇒ 退回方案 Y：Harmony Postfix 打到 GetTraderStage，在 __result 上叠加。
//
// 【开关纪律】EnableProgressBoost 默认 0（关闭）＝ 完全不改原版行为。
//   关闭时 Postfix 第一行就 return，连 GameUtils 都不调用。
// ============================================================================

using System;
using System.Globalization;
using System.IO;
using HarmonyLib;
using UnityEngine;

internal static class TraderBoostCfg
{
    // 默认全部为"不改行为"：Enable=false
    internal static bool Enable = false;
    internal static int DayThreshold = 14;          // 从第几天开始算加成
    internal static int DaysPerStep = 7;            // 每多少天加一档
    internal static int PointsPerDayStep = 4;       // 每档加多少 TraderStage
    internal static int BloodMoonCycleDays = 7;     // 血月周期（原版默认 7）
    internal static int PointsPerBloodMoon = 4;     // 每经过一次血月加多少
    internal static int MaxBoost = 60;              // 加成上限（防溢出）
    internal static bool VerboseLog = false;

    private static string _path;

    internal static void Init(string modPath)
    {
        _path = Path.Combine(modPath ?? string.Empty, "8_trader_stage_progress.cfg");
        try
        {
            if (!File.Exists(_path)) return;
            foreach (string raw in File.ReadAllLines(_path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                bool b; int i;
                switch (key)
                {
                    case "enableprogressboost": if (bool.TryParse(val, out b)) Enable = b; break;
                    case "daythreshold": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) DayThreshold = i; break;
                    case "daysperstep": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) DaysPerStep = i; break;
                    case "pointsperdaystep": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) PointsPerDayStep = i; break;
                    case "bloodmooncycledays": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) BloodMoonCycleDays = i; break;
                    case "pointsperbloodmoon": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) PointsPerBloodMoon = i; break;
                    case "maxboost": if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) MaxBoost = i; break;
                    case "verboselog": if (bool.TryParse(val, out b)) VerboseLog = b; break;
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning("[商人进度加成] 读取 8_trader_stage_progress.cfg 失败，按默认值运行：" + e.Message);
        }
        // 配置消毒：任何可能导致负数或除零的值都收回到合理下限
        if (DayThreshold < 0) DayThreshold = 0;
        if (DaysPerStep < 1) DaysPerStep = 1;
        if (BloodMoonCycleDays < 1) BloodMoonCycleDays = 1;
        if (MaxBoost < 0) MaxBoost = 0;
        if (PointsPerDayStep < 0) PointsPerDayStep = 0;
        if (PointsPerBloodMoon < 0) PointsPerBloodMoon = 0;
    }
}

internal static class TraderBoostCore
{
    private static int s_lastLoggedDay = -1;

    /// 按"天数 + 血月次数"算本次要叠加的 TraderStage 增量。
    /// 返回 0 表示不加成（尚未到阈值 / 关闭）。
    internal static int ComputeBoost(int day)
    {
        if (!TraderBoostCfg.Enable || day < 0) return 0;

        int byDay = 0;
        if (day >= TraderBoostCfg.DayThreshold)
            byDay = ((day - TraderBoostCfg.DayThreshold) / TraderBoostCfg.DaysPerStep + 1) * TraderBoostCfg.PointsPerDayStep;

        int bloodMoons = day / TraderBoostCfg.BloodMoonCycleDays;   // 已经经历过多少次血月夜
        int byMoon = bloodMoons * TraderBoostCfg.PointsPerBloodMoon;

        int total = byDay + byMoon;
        if (total > TraderBoostCfg.MaxBoost) total = TraderBoostCfg.MaxBoost;
        if (total < 0) total = 0;

        if (TraderBoostCfg.VerboseLog && day != s_lastLoggedDay)
        {
            s_lastLoggedDay = day;
            Log.Out(string.Format(
                "[商人进度加成] 第 {0} 天：天数加成 +{1}（阈值 {2}，每 {3} 天 +{4}）、血月加成 +{5}（{6} 次），合计 +{7}（上限 {8}）",
                day, byDay, TraderBoostCfg.DayThreshold, TraderBoostCfg.DaysPerStep,
                TraderBoostCfg.PointsPerDayStep, byMoon, bloodMoons, total, TraderBoostCfg.MaxBoost));
        }
        return total;
    }

    /// 取"世界已经过了多少天"。任何一环拿不到都返回 -1（＝本帧不加成，绝不抛异常）。
    internal static int CurrentDay()
    {
        try
        {
            if (GameManager.Instance == null) return -1;
            World world = GameManager.Instance.World;
            if (world == null) return -1;
            return GameUtils.WorldTimeToDays(world.worldTime);   // AC:484235
        }
        catch
        {
            return -1;
        }
    }
}

/// GetTraderStage 的 Postfix：只在开启时叠加，关闭时立即返回。
[HarmonyPatch(typeof(EntityPlayer), "GetTraderStage")]
internal static class Patch_GetTraderStage
{
    private static bool s_patchErrorLogged;

    [HarmonyPostfix]
    internal static void Postfix(EntityPlayer __instance, int tier, ref int __result)
    {
        if (!TraderBoostCfg.Enable) return;
        try
        {
            int day = TraderBoostCore.CurrentDay();
            int boost = TraderBoostCore.ComputeBoost(day);
            if (boost > 0) __result += boost;
        }
        catch (Exception e)
        {
            if (!s_patchErrorLogged)
            {
                s_patchErrorLogged = true;
                Log.Warning("[商人进度加成] 叠加失败（后续不再重复报错）：" + e.Message);
            }
        }
    }
}

public class TraderStageProgressBoostInit : IModApi
{
    public const string Version = "1.0.0";

    public void InitMod(Mod _modInstance)
    {
        TraderBoostCfg.Init(_modInstance == null ? null : _modInstance.Path);

        Log.Out("[ZZZ_XinMod_UL] TraderStageProgressBoost v" + Version
            + " 开始加载（商人等级的天数/血月加成；EnableProgressBoost="
            + (TraderBoostCfg.Enable ? "1 开启" : "0 关闭（不改变原版行为）") + "）...");

        if (!TraderBoostCfg.Enable)
        {
            // 关闭时不挂补丁：零开销、零风险，也不会让玩家怀疑"是不是被改了"
            Log.Out("[ZZZ_XinMod_UL] TraderStageProgressBoost：开关为 0，本次不挂载补丁（商人等级保持原版公式）。");
            Log.Out("[ZZZ_XinMod_UL] TraderStageProgressBoost v" + Version + " 加载完成（未启用）。");
            return;
        }

        Harmony harmony = new Harmony("ZZZ_XinMod_UL.TraderStageProgressBoost");
        try
        {
            harmony.PatchAll(typeof(Patch_GetTraderStage));
            Log.Out("[ZZZ_XinMod_UL] TraderStageProgressBoost：已挂载 EntityPlayer.GetTraderStage 补丁"
                + "（天数阈值 " + TraderBoostCfg.DayThreshold + "、每 " + TraderBoostCfg.DaysPerStep
                + " 天 +" + TraderBoostCfg.PointsPerDayStep + "、每 " + TraderBoostCfg.BloodMoonCycleDays
                + " 天血月 +" + TraderBoostCfg.PointsPerBloodMoon + "、上限 +" + TraderBoostCfg.MaxBoost + "）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] TraderStageProgressBoost：GetTraderStage 补丁挂载失败！");
            Log.Exception(e);
        }
        Log.Out("[ZZZ_XinMod_UL] TraderStageProgressBoost v" + Version + " 加载完成。");
    }
}
