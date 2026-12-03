//  XinDotPercent.cs —— DoT「按目标最大生命百分比」结算动作（v1.0.0）
//  作者：Xinyu莘禹
//
//  为什么需要这个 DLL：
//    XML 没有任何读取「目标最大生命」的通道（只有比较型 requirement），
//    所以「层数 × 最大生命百分比」每秒出伤只能由 C# 实现；纯 XML 只能退化成「固定点数」。
//
//  XML 调用方式（写进 buff 的 effect_group，必须用程序集限定名）：
//    <triggered_effect trigger="onSelfBuffUpdate"
//        action="MinEventActionXinDotPercent, XinDotPercent"
//        cvar="$xinBleedStacks" pct="0.5" damage="bloodloss"/>
//    · cvar  = 层数 cvar 名（由 XML 传，动作里不写死任何 buff）
//    · pct   = 每层每秒造成的百分比（0.5 = 0.5%/层/秒）
//    · damage= 伤害类型名，落到 EnumDamageTypes（bloodloss / toxic / corrosive / heat …，大小写不敏感）
//  语义：只对 params.Self 生效（params.Other 一律忽略）；每秒一次，由 buff 的 update_rate=1 驱动。
//  类必须写在**全局命名空间**：MinEventActionBase.ParseAction 的 _name 直接用
//    ReflectionHelpers.GetTypeWithPrefix("MinEventAction", action) → 失败再 Type.GetType(_name)，
//    所以 action="MinEventActionXinDotPercent, XinDotPercent" 要求类型全名就是 MinEventActionXinDotPercent。
//
//  引擎 API（行号指 artifacts\_decomp\full\*）：
//    · EntityAlive.GetMaxHealth() :3227（virtual int，含 buff/装备修正后的真实上限）
//    · EntityAlive.DamageEntity(DamageSource, int, bool, float) :4486
//    · DamageSourceEntity(EnumDamageSource, EnumDamageTypes, int ownerEntityId)（DamageSourceEntity.cs:11）
//    · MinEventParams.Instigator（MinEventParams.cs:14）→ 击杀归属；拿不到退化为 0
//    · ReflectionHelpers.GetTypeWithPrefix（ReflectionHelpers.cs:104-124）
using System;
using System.Globalization;
using System.Xml.Linq;
using BepInEx;
using UnityEngine;

[BepInPlugin("dsh.xin.dotpercent", "XinDotPercent", XinDotPercentPlugin.Version)]
public class XinDotPercentPlugin : BaseUnityPlugin
{
    internal const string Version = "1.0.0";

    void Awake()
    {
        XinLog.Bind(Logger);
        XinLog.Info("v" + Version + " 已加载：DoT 百分比结算动作已注册（MinEventActionXinDotPercent）");
    }
}

/// <summary>
/// 每秒按「目标最大生命 × pct% × 层数」结算一次伤害。
/// 只读 params.Self；层数从 cvar 取（XML 传入）；出伤走 Internal DamageSourceEntity。
/// </summary>
public class MinEventActionXinDotPercent : MinEventActionBase
{
    private string cvarName;
    private float pct;
    private EnumDamageTypes damageType = EnumDamageTypes.Toxic;
    private static bool s_firstLogged;

    public override bool ParseXmlAttribute(XAttribute _attribute)
    {
        string name = _attribute.Name.LocalName;
        if (name == "cvar") { cvarName = _attribute.Value; return true; }
        if (name == "pct") { pct = float.Parse(_attribute.Value, CultureInfo.InvariantCulture); return true; }
        if (name == "damage")
        {
            EnumDamageTypes parsed;
            if (Enum.TryParse<EnumDamageTypes>(_attribute.Value, true, out parsed)) damageType = parsed;
            return true;
        }
        return base.ParseXmlAttribute(_attribute);
    }

    public override void Execute(MinEventParams _params)
    {
        try
        {
            EntityAlive self = _params.Self;                 // 只认 Self；params.Other 一律忽略
            if (self == null || string.IsNullOrEmpty(cvarName)) return;

            float stacks = self.Buffs.GetCustomVar(cvarName);
            if (stacks <= 0f) return;

            int maxHp = self.GetMaxHealth();
            if (maxHp <= 0) return;

            float dmg = maxHp * pct / 100f * stacks;
            if (dmg <= 0f) return;

            int instigatorId = 0;                            // 击杀归属：拿不到就退化为 0（不崩）
            try { if (_params.Instigator != null) instigatorId = _params.Instigator.entityId; }
            catch (Exception) { }

            DamageSourceEntity src = new DamageSourceEntity(EnumDamageSource.Internal, damageType, instigatorId);
            self.DamageEntity(src, (int)(dmg + 0.5f), false, 0f);

            if (!s_firstLogged)
            {
                s_firstLogged = true;
                XinLog.Info("已生效：首次百分比结算 maxHP=" + maxHp
                    + " 层数=" + stacks.ToString("0.#", CultureInfo.InvariantCulture)
                    + " pct=" + pct.ToString("0.##", CultureInfo.InvariantCulture) + "%"
                    + " 伤害=" + (int)(dmg + 0.5f)
                    + " 类型=" + damageType
                    + (instigatorId == 0 ? "（击杀归属取不到，按 0 处理）" : ""));
            }
        }
        catch (Exception e)
        {
            XinLog.Err("百分比结算异常：" + e.Message);
        }
    }
}

/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "DOTPERCENT";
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
        if (s_log != null) s_log.LogWarning("「XinMod_" + Key + "_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}
