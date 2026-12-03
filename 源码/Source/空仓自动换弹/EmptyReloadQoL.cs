using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · EmptyReloadQoL v1.0.0（空仓自动换弹 · 静默版）
// 作者：Xinyu莘禹
// 落盘日期：2026-11-08
// ============================================================================
//
// 【需求】
//   弹匣打空后点击开火：
//     · 有备用弹药 → 自动换弹，并且【不要】播"咔嗒"空仓声；
//     · 备用弹药为 0 → 不自动换弹，保持原有反馈（"咔嗒"声）。
//
// 【一、反编译实证：这段逻辑在哪、原来怎么走】
//   基类 ItemActionRanged.ExecuteAction(ItemActionData, bool _bReleased)：
//     L982-991  _bReleased == true 的分支 = "松手这一帧"（triggerReleased），直接 return；
//     L993-1004 把字段 bReleased 取出后清零（即"松手后再按下"这一帧 bReleased 为 true）；
//     L1064     if (!checkAmmo(...))  → 走空仓分支；
//     L1066-1081 if (bReleased) {
//                   L1068 holdingEntity.PlayOneShot(soundEmpty);      ← 就是玩家听到的"咔嗒"
//                   L1074 if (CanReload(...)) requestReload(...);     ← 自动换弹请求（原版已有）
//               } return;
//   结论：**原版在"有备弹"时本来就会请求换弹**，问题只在于同一分支先响了空仓声。
//   另外 UL 的 ItemActionULM_Ranged 只 override StartHolding / ExecuteAction / ReloadGun /
//   ConsumeAmmo，且 ExecuteAction 只有 base.ExecuteAction(...) + SetTrigger("Idle")
//   ⇒ UL 枪、原版枪、弓（ItemActionCatapult）全部走同一条基类分支。
//
// 【二、CanReload 自带"有没有备弹"判定，所以不必自己造判据】
//   ItemActionRanged.CanReload（L737-758）：
//     NotReloading(actionData)                                    // 不在换弹/已请求装填
//     && (isJammed(iv) || iv.Meta < MagazineSize)                 // 需要换弹（空仓必然成立）
//     && (inventory.GetItemCount(ammo) > 0 || bag.GetItemCount(ammo) > 0    // 背包或腰带有备弹
//         || HasInfiniteAmmo())                                   // 或无限弹药属性
//   所以：CanReload == true 恰好等价于"这一枪原版会 requestReload"。
//
// 【三、为什么用"标记 + 精确吞声"而不是"Prefix 拦截 return false"】
//   若在 ExecuteAction 的 Prefix 里直接 return false 跳过原方法，会连带跳过：
//     · L1022 isJammed / L1031 DisableItem / L1040 水下 / L1048 耐久为 0 四条前置检查的反馈；
//     · L1007、L1019 的 m_LastShotTime 节流；
//     · L1063 的 curBurstCount++；
//   而且 requestReload 是同步调用链（ItemReloadServer → ItemReloadClient → ReloadGun，
//   见 GameManager.cs:4727-4753），ReloadGun 第一行就把 isReloadRequested 置回 false，
//   外部无法幂等判断"原版是否已经请求过" ⇒ 自己再补一次会重复 SetTrigger("Reload")。
//   ⇒ 因此本模组**永不改变原方法的控制流**，只做两件事：
//      ① ExecuteAction Prefix：当"弹匣已空 + CanReload 为真"时，记下
//         (该实体, 该枪的 soundEmpty 字符串) 这一对靶标；
//      ② Entity.PlayOneShot Prefix：只有当"实体 + 音效名"同时与靶标精确相等时吞掉这一次播放。
//   因为按名字精确匹配，即使同一帧还播了别的音效（卡壳 FireEvent、维修复位提示等）也不会误吞。
//   无备弹时 CanReload 为 false ⇒ 不设靶标 ⇒ 咔嗒声照响，完全保持原版反馈。
//
// 【四、与已有武器补丁的共存（Harmony 多 Prefix 冲突排查）】
//   同目录下还有三个 DLL 也打在 ItemActionRanged.ExecuteAction 上：
//     · 4_TriggerSemantics.dll（Default/400）：霰弹枪半自动"本组打满仍按住"时 return false；
//     · 4_WeaponQoL.dll（Priority.Last/0）：记录并回写 UseTimes（抵消每发磨损）。
//   本补丁的 Prefix 用 [HarmonyPriority(Priority.High)] = 600，**先执行且永远 return true**，
//   两个原有补丁的执行条件与顺序不受影响；即它们之后 return false 跳过原方法时，
//   靶标会由本类的 Postfix 清空，不会跨调用残留。
//
// 【开关】4_EmptyReloadQoL.cfg（Enabled=true/false），改键即生效，无需重编译。
// ============================================================================

internal static class EmptyReloadCfg
{
    private static string _path;
    internal static bool Enabled = true;

    internal static void Init(string modPath)
    {
        _path = Path.Combine(modPath ?? string.Empty, "4_EmptyReloadQoL.cfg");
        try
        {
            if (!File.Exists(_path)) return;
            string text = File.ReadAllText(_path).Trim();
            string body = text.StartsWith("Enabled=", StringComparison.OrdinalIgnoreCase)
                ? text.Substring(8).Trim()
                : text;
            bool v;
            if (bool.TryParse(body, out v)) Enabled = v;
        }
        catch (Exception e)
        {
            XinLog.Warn("读取 4_EmptyReloadQoL.cfg 失败，按默认开启运行：" + e.Message);
        }
    }
}

internal static class EmptyReloadLog
{
    private const float Interval = 2f;
    private static float _lastSilent = -999f;
    private static float _lastKeepClick = -999f;
    private static bool _firstSilentLogged;

    internal static int SilentCount;
    internal static int KeepClickCount;

    // 生效日志：真正吞掉空仓声的那一刻打（首次必打，之后限流 2 秒一条）
    internal static void OnSilentReload(int reserve, int magSize)
    {
        SilentCount++;
        float now = Time.realtimeSinceStartup;
        bool first = !_firstSilentLogged;
        if (!first && now - _lastSilent < Interval) return;
        _firstSilentLogged = true;
        _lastSilent = now;
        XinLog.Info("" + (first ? "首次生效：" : "")
            + "弹匣 0 + 备弹 " + reserve + "（容量 " + magSize + "）→ 已静默自动换弹，跳过咔嗒声。累计 "
            + SilentCount + " 次。");
    }

    // 诊断日志：弹匣空但没有备弹（或正在换弹）时打出，方便排查"为什么还是咔嗒"
    internal static void OnKeepClick(int reserve, int meta, string reason)
    {
        KeepClickCount++;
        float now = Time.realtimeSinceStartup;
        if (now - _lastKeepClick < Interval) return;
        _lastKeepClick = now;
        XinLog.Info("弹匣 " + meta + " / 备弹 " + reserve + " → 保留原版咔嗒声，不自动换弹（原因："
            + reason + "）。累计 " + KeepClickCount + " 次。");
    }
}

[HarmonyPatch(typeof(ItemActionRanged), "ExecuteAction")]
internal static class Patch_ExecuteAction_ArmEmptyClickSuppress
{
    internal static Entity ArmedEntity;
    internal static string ArmedClip;
    private static int _armedReserve;
    private static int _armedMagSize;

    [HarmonyPriority(Priority.High)]
    private static void Prefix(ItemActionRanged __instance, ItemActionData _actionData, bool _bReleased)
    {
        ArmedEntity = null;
        ArmedClip = null;
        _armedReserve = 0;
        _armedMagSize = 0;

        try
        {
            if (!EmptyReloadCfg.Enabled) return;
            if (_bReleased) return;                     // 松手那一帧不涉及空仓声
            if (__instance == null || _actionData == null) return;

            ItemInventoryData inv = _actionData.invData;
            if (inv == null || inv.itemValue == null || inv.holdingEntity == null) return;

            // 弹匣里还有子弹 → 原版根本不会进空仓分支，直接放行
            if (inv.itemValue.Meta > 0) return;

            int reserve = CountReserve(__instance, inv);
            int magSize = 0;
            try
            {
                magSize = (int)EffectManager.GetValue(PassiveEffects.MagazineSize, inv.itemValue, 0f, inv.holdingEntity);
            }
            catch { }

            bool canReload = false;
            try
            {
                canReload = __instance.CanReload(_actionData);
            }
            catch (Exception e)
            {
                Log.Exception(e);
                return;
            }

            if (canReload)
            {
                // 记下靶标：原始方法马上会在 L1068 播 soundEmpty，届时由 PlayOneShot 补丁吞掉
                ArmedEntity = inv.holdingEntity;
                ArmedClip = __instance.soundEmpty;
                _armedReserve = reserve;
                _armedMagSize = magSize;
            }
            else
            {
                // 无备弹 / 正在换弹 / 背包操作中 → 保持原版咔嗒反馈
                string reason = reserve <= 0 ? "背包与腰带均无该弹种" : "换弹流程进行中或背包操作被取消";
                EmptyReloadLog.OnKeepClick(reserve, inv.itemValue.Meta, reason);
            }
        }
        catch (Exception e)
        {
            Log.Exception(e);
            ArmedEntity = null;
            ArmedClip = null;
        }
    }

    private static void Postfix()
    {
        // 无论原方法中途 return 还是被其它补丁跳过，都不让靶标跨调用残留
        ArmedEntity = null;
        ArmedClip = null;
    }

    internal static void ConsumeArm()
    {
        int reserve = _armedReserve;
        int magSize = _armedMagSize;
        ArmedEntity = null;
        ArmedClip = null;
        _armedReserve = 0;
        _armedMagSize = 0;
        EmptyReloadLog.OnSilentReload(reserve, magSize);
    }

    // 与 CanReload 同口径统计备弹（背包 + 腰带），仅用于日志与"无备弹"归因，不参与判定
    private static int CountReserve(ItemActionRanged gun, ItemInventoryData inv)
    {
        try
        {
            string[] names = gun.MagazineItemNames;
            if (names == null || names.Length == 0) return 0;
            int idx = inv.itemValue.SelectedAmmoTypeIndex;
            if (idx < 0 || idx >= names.Length) idx = 0;
            string ammoName = names[idx];
            if (string.IsNullOrEmpty(ammoName)) return 0;
            ItemValue ammo = ItemClass.GetItem(ammoName);
            if (ammo == null) return 0;
            EntityAlive ent = inv.holdingEntity;
            int n = 0;
            if (ent.inventory != null) n += ent.inventory.GetItemCount(ammo);
            if (ent.bag != null) n += ent.bag.GetItemCount(ammo);
            return n;
        }
        catch
        {
            return -1;
        }
    }
}

[HarmonyPatch(typeof(Entity), "PlayOneShot", new Type[]
{
    typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(AnimationEvent)
})]
internal static class Patch_PlayOneShot_SuppressEmptyClick
{
    [HarmonyPriority(Priority.High)]
    private static bool Prefix(Entity __instance, string clipName)
    {
        try
        {
            if (!EmptyReloadCfg.Enabled) return true;

            Entity armed = Patch_ExecuteAction_ArmEmptyClickSuppress.ArmedEntity;
            if (armed == null || __instance == null) return true;
            if (!ReferenceEquals(armed, __instance)) return true;                       // 不是同一实体
            if (!string.Equals(clipName, Patch_ExecuteAction_ArmEmptyClickSuppress.ArmedClip,
                    StringComparison.Ordinal)) return true;                             // 不是空仓音效

            Patch_ExecuteAction_ArmEmptyClickSuppress.ConsumeArm();
            return false;   // 吞掉这一次空仓声；换弹请求由原版 L1074 照常发出
        }
        catch (Exception e)
        {
            Log.Exception(e);
            return true;
        }
    }
}

public class EmptyReloadQoLInit : IModApi
{
    public const string Version = "1.0.0";

    public void InitMod(Mod _modInstance)
    {
        EmptyReloadCfg.Init(_modInstance == null ? null : _modInstance.Path);
        Log.Out("[ZZZ_XinMod_UL] EmptyReloadQoL v" + Version
            + " 开始加载（空仓自动换弹·静默；开关=" + (EmptyReloadCfg.Enabled ? "开启" : "关闭") + "）...");

        Harmony harmony = new Harmony("ZZZ_XinMod_UL.EmptyReloadQoL");

        // 逐个 PatchAll + 独立 try/catch：一处失配不影响另一处
        try
        {
            harmony.PatchAll(typeof(Patch_ExecuteAction_ArmEmptyClickSuppress));
            Log.Out("[ZZZ_XinMod_UL] EmptyReloadQoL：已挂载 ExecuteAction 补丁（弹匣 0 + 有备弹 → 标记跳过咔嗒声）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] EmptyReloadQoL：ExecuteAction 补丁挂载失败！");
            Log.Exception(e);
        }

        try
        {
            harmony.PatchAll(typeof(Patch_PlayOneShot_SuppressEmptyClick));
            Log.Out("[ZZZ_XinMod_UL] EmptyReloadQoL：已挂载 PlayOneShot 补丁（实体 + 音效名精确命中时才静音）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] EmptyReloadQoL：PlayOneShot 补丁挂载失败！");
            Log.Exception(e);
        }

        Log.Out("[ZZZ_XinMod_UL] EmptyReloadQoL v" + Version + " 加载完成。");
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "EMPTYRELOAD";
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
        Log.Warning("「XinMod_EMPTYRELOAD_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

