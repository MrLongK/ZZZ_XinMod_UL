// ============================================================================
//  近战附魔书 · 血量缩放易伤（XinEnchVuln）
//  作者：Xinyu莘禹
//  形态：原生 mod DLL（IModApi），部署为 <模组根>\3_XinEnchVuln.dll
//
//  为什么需要它（XML 做不到的部分）：
//    XML 的 passive_effect 只能给固定比例（GeneralDamageResist）或固定点数，
//    引擎 requirement 里跟血量有关的只有 FullHealth（只判满血），没有「血量百分比比较」，
//    纯 XML 读不到目标最大血量 ⇒ 无法做「血越多、易伤越高」的梯度。
//
//  本 DLL 的职责边界（很小）：只做两件事
//    ① 读 CVar xinVulnBase（由 XML 侧 buff 写入：0.20/0.25/0.35/0.45/0.50）；
//    ② 按「目标最大生命 × 基数」追加固定伤害，写回本次 DamageEntity 的伤害值。
//    数值仍留在 XML 的 buff 里 ⇒ 调平衡不用重编译。
//
//  2026-11-14 判定方式修正（用户反馈"巨人杀手为什么只加 1 伤"）：
//    旧判定是「倍率放大原伤害」= 原伤害 × (1 + 基数 × 血量系数)，血量系数最低 1.0，
//    所以对低血低伤目标只有 +25% —— 3 点伤害 ×1.25 只等于 +1 点，体感几乎没有。
//    新判定与同文件里的「处决」补丁一致：「追加 = 目标最大生命 × 基数」，
//    0.35 的巨人杀手打 142 血目标追加约 50 点、打 12000 血目标追加约 4200 点。
//    基数仍由 XML 的 buff 提供，调数值不用重编译。
// ============================================================================

using System;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(EntityAlive), "DamageEntity", new Type[]
{
    typeof(DamageSource), typeof(int), typeof(bool), typeof(float)
})]
public class Patch_XinEnchVuln
{
    public const string CvarVuln = "xinVulnBase";

    // 2026-11-14：旧的「血量系数」那套常量（HpRef/PerHpScale/ScaleMax/MultMax）已弃用，
    // 改成「追加 = 目标最大生命 × 易伤基数」，与同文件处决补丁同一口径。

    static bool s_LoggedFirstHit;

    static void Prefix(EntityAlive __instance, ref int __1)
    {
        try
        {
            if ((object)__instance == null || __1 <= 0) return;

            float vuln = __instance.GetCVar(CvarVuln);
            if (vuln <= 0f) return;

            float maxHp = 0f;
            if (__instance.Stats != null && __instance.Stats.Health != null)
                maxHp = __instance.Stats.Health.Max;
            if (maxHp <= 0f) return;

            // 追加 = 目标最大生命 × 易伤基数（不再放大原伤害，避免低伤害武器几乎无感）
            int extra = (int)Mathf.Round(maxHp * vuln);
            if (extra <= 0) return;

            int before = __1;
            __1 += extra;

            if (!s_LoggedFirstHit)
            {
                s_LoggedFirstHit = true;
                XinLog.Info("已生效：目标 " + __instance.EntityName + " 最大血量 " + (int)maxHp
                        + "，易伤基数 " + vuln.ToString("0.##")
                        + "，追加 " + extra + " 点（伤害 " + before + " → " + __1 + "）");
            }
        }
        catch (Exception e)
        {
            XinLog.Err("补丁异常: " + e.Message);
        }
    }
}

public class XinEnchVulnInit : IModApi
{
    public const string Version = "1.1.0";

    public void InitMod(Mod _modInstance)
    {
        try
        {
            Harmony harmony = new Harmony("com.zzz.xinenchvuln");
            harmony.CreateClassProcessor(typeof(Patch_XinEnchVuln)).Patch();
            harmony.CreateClassProcessor(typeof(Patch_XinEnchExecute)).Patch();
            XinLog.Info("v" + Version + " 已加载：血量缩放易伤补丁已挂到 EntityAlive.DamageEntity；"
                    + "CVar 键 = " + Patch_XinEnchVuln.CvarVuln
                    + "（XML 侧 7 个易伤 buff 负责写入，未命中不出手）");
        }
        catch (Exception e)
        {
            XinLog.Err("初始化失败: " + e.Message);
        }
    }
}
[HarmonyPatch(typeof(EntityAlive), "DamageEntity", new Type[]
{
    typeof(DamageSource), typeof(int), typeof(bool), typeof(float)
})]
public class Patch_XinEnchExecute
{
    public const string MarkBuff = "xin_mark_execute";
    const float HpThreshold = 0.35f;   // 目标生命低于 35% 触发处决
    const float ExecRatio   = 0.25f;   // 追加伤害 = 最大生命 25%

    static bool s_Logged;

    static void Prefix(EntityAlive __instance, ref int __1)
    {
        try
        {
            if ((object)__instance == null || __1 <= 0) return;
            if (!__instance.Buffs.HasBuff(MarkBuff)) return;
            if (__instance.Stats == null || __instance.Stats.Health == null) return;
            if (__instance.Stats.Health.ValuePercent > HpThreshold) return;

            int maxHp = (int)__instance.Stats.Health.Max;
            int extra = (int)Mathf.Round((float)maxHp * ExecRatio);
            if (extra <= 0) return;
            __1 += extra;
            __instance.Buffs.RemoveBuff(MarkBuff);

            if (!s_Logged)
            {
                s_Logged = true;
                XinLog.Info("处决已生效：目标 " + __instance.EntityName + " 最大生命 " + maxHp
                        + "，残血 " + (int)(__instance.Stats.Health.ValuePercent * 100f) + "%，追加处决伤害 " + extra);
            }
        }
        catch (Exception e)
        {
            XinLog.Err("处决补丁异常: " + e.Message);
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "ENCHVULN";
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
        Log.Warning("「XinMod_ENCHVULN_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

