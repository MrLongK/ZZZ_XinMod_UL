//  XinAxeSemiAuto.cs —— 塔萨石斧「半自动」（v1.2.2）
//  作者：Xinyu莘禹
//
//  需求（宿主锁定口径 · v1.2.2）：
//    ① 左右击均轻击；左击 = 拆除攻击（BlockDamage 9999 由 XML 给），右击 = 修复/升级；
//    ② 右击动画照抄左键：改设 RightArmAnimationAttack = true（与 :168109 逐字同源），
//       同时吞掉原版 useItemHash 触发（Use 臂动与其内嵌音频不再播）；harvesting 路线已撤除；
//    ③ 单击 = 1 次挥击；按住不放不再连挥；连点按 AttacksPerMinute 节流（引擎自带，不另造节流器）；
//    ④ 只对 meleeToolRepairT0TazasStoneAxe 生效，其它斧/镐/锤零影响。
//
//  为什么挂在 ItemActionDynamicMelee.ExecuteAction（反编译实证，行号指 DecompileCache\Assembly-CSharp.decompiled.cs）：
//    · 起手判定链：Inventory 的 melee 分支（:178423-178444）在「没有动作在跑」时直接调
//      curAction.ExecuteAction(actionData, _bReleased) —— 按住不放时每帧/每次冷却到点都会再调一次 false ⇒ 连挥；
//    · ExecuteAction（:168061-168137）里 false 分支才是真正起手：canStartAttack(:168341) 只查 Attacking 与
//      APM 冷却，**从不查按键是否还按着** ⇒ 原版按住即自动连击，这就是宿主看到的现象；
//    · 该斧的 Action0 Class 是 ULM_MeleeAoE,UndeadLegacy，而 ItemActionULM_MeleeAoE 只重写了 ReadFrom 与 hitTarget
//      （archive\_tmp\ItemActionULM_MeleeAoE.cs:15,:38），**没有重写 ExecuteAction** ⇒ 虚拟分派最终仍落到场景里
//      这个基类方法，所以补丁挂在基类即可覆盖（不需要引用 UndeadLegacy.dll）。
//
//  状态机（只认「本次按住」）：
//    · 首次 ExecuteAction(false) 命中目标斧 → 记 _armed = 该 actionData，放行（原版起手）；
//    · 同一 actionData 再次 ExecuteAction(false) 且还没松手 → 拦（返回 false，原版不执行）；
//    · ExecuteAction(true)（松手）→ 清 _armed，原版照常收尾；
//    · 兜底：EntityPlayerLocal.Update 后置采样 playerInput.Primary.IsPressed —— 松手那一刻若引擎因为
//      「动作还在跑」而没下发 true，这里也能补清，避免下一次真按下去被误判成「同一次按住」而吞掉。
using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace XinAxeSemiAuto
{
    [BepInPlugin("dsh.xinaxesemiauto", "XinAxeSemiAuto", XinAxeSemiAutoPlugin.Version)]
    public class XinAxeSemiAutoPlugin : BaseUnityPlugin
    {
        internal const string Version = "1.2.2";
        internal const string AxeName = "meleeToolRepairT0TazasStoneAxe";

        // 本次按住已经起手过的那一份 actionData（null = 当前没在「已起手未松手」状态）
        internal static ItemActionData Armed;
        internal static long Fired;
        internal static long Blocked;
        internal static bool FirstLogged;
        internal static bool SwingLogged;

        private static float _lastSummary = -99f;

        void Awake()
        {
            XinLog.Bind(Logger);
            XinLog.Info("v" + Version + " 已加载（半自动闸门：一次按下只挥一次；右击=与左键同一套挥击（RightArmAnimationAttack 路径），修复/升级功能不变）");
            var harmony = new Harmony("dsh.xinaxesemiauto");
            try
            {
                harmony.PatchAll(typeof(Patch_MeleeSemiAuto));
                XinLog.Info("补丁 1/2 已挂：ItemActionDynamicMelee.ExecuteAction（起手闸门）");
            }
            catch (Exception e) { XinLog.Err("补丁 1 挂载失败：" + e.Message); }
            try
            {
                harmony.PatchAll(typeof(Patch_TriggerSampler));
                XinLog.Info("补丁 2/2 已挂：EntityPlayerLocal.Update（松手复位采样）");
            }
            catch (Exception e) { XinLog.Err("补丁 2 挂载失败：" + e.Message); }
            try
            {
                harmony.PatchAll(typeof(Patch_RepairSwing));
                XinLog.Info("补丁 3 已挂：AvatarMultiBodyController.StartAnimationUse（右击→与左键同源挥击）");
            }
            catch (Exception e) { XinLog.Err("补丁 3 挂载失败：" + e.ToString()); }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now - _lastSummary < 60f) return;
            _lastSummary = now;
            if (Fired <= 0 && Blocked <= 0) return;
            XinLog.Info("60 秒汇总：起手 " + Fired + " 次；按住期间的重复起手已拦 " + Blocked + " 次");
            Fired = 0;
            Blocked = 0;
        }

        /// <summary>只认这把斧头（按内部名，不是本地化名），且只认左键（Action0）。</summary>
        internal static bool IsTarget(ItemActionData _ad)
        {
            if (_ad == null) return false;
            if (_ad.indexInEntityOfAction != 0) return false;
            ItemInventoryData inv = _ad.invData;
            if (inv == null) return false;
            ItemValue iv = inv.itemValue;
            if (iv == null) return false;
            ItemClass ic = iv.ItemClass;
            return ic != null && ic.GetItemName() == AxeName;
        }

        /// <summary>本地主玩家是否正手持本斧：从控制器取实体再按 EntityPlayerLocal 复核一次。</summary>
        internal static bool IsHoldingAxe(AvatarMultiBodyController _ac)
        {
            if (_ac == null) return false;
            EntityPlayerLocal player = _ac.entity as EntityPlayerLocal;
            if (player == null) return false;
            Inventory inv = player.inventory;
            if (inv == null) return false;
            ItemValue iv = inv.holdingItemItemValue;
            if (iv == null) return false;
            ItemClass ic = iv.ItemClass;
            return ic != null && ic.GetItemName() == AxeName;
        }

    }

    /// <summary>起手闸门：一次按住只放行一次 ExecuteAction(false)。</summary>
    [HarmonyPatch(typeof(ItemActionDynamicMelee), "ExecuteAction", new Type[] { typeof(ItemActionData), typeof(bool) })]
    internal static class Patch_MeleeSemiAuto
    {
        // 只做判定：返回 false = 原版不执行（本次不挥）；返回 true = 原样执行
        private static bool Prefix(ItemActionData _actionData, bool _bReleased)
        {
            try
            {
                if (_bReleased)
                {
                    // 松手：原版负责收尾（HasReleased/HasExecuted/SetAttackFinished），这里只清自己的状态
                    if (ReferenceEquals(XinAxeSemiAutoPlugin.Armed, _actionData)) XinAxeSemiAutoPlugin.Armed = null;
                    return true;
                }

                if (!XinAxeSemiAutoPlugin.IsTarget(_actionData)) return true;   // 不是这把斧头 → 原样

                if (ReferenceEquals(XinAxeSemiAutoPlugin.Armed, _actionData))
                {
                    // 同一次按住里的后续起手 → 拦掉（这就把「按住连挥」变成「一次按住一击」）
                    XinAxeSemiAutoPlugin.Blocked++;
                    return false;
                }

                XinAxeSemiAutoPlugin.Armed = _actionData;
                XinAxeSemiAutoPlugin.Fired++;
                if (!XinAxeSemiAutoPlugin.FirstLogged)
                {
                    XinAxeSemiAutoPlugin.FirstLogged = true;
                    XinLog.Info("已生效：塔萨石斧进入半自动（一次按下只挥一次，松手后才能再挥）");
                }
                return true;
            }
            catch (Exception)
            {
                return true;   // 判定炸了宁可交还原版，绝不卡死武器
            }
        }
    }

    /// <summary>松手复位兜底：引擎在「动作还在跑」时可能不下发 ExecuteAction(true)，这里直接看按键状态。</summary>
    [HarmonyPatch(typeof(EntityPlayerLocal), "Update")]
    internal static class Patch_TriggerSampler
    {
        private static void Postfix(EntityPlayerLocal __instance)
        {
            if (XinAxeSemiAutoPlugin.Armed == null) return;          // 常态零开销
            if (__instance == null) return;
            try
            {
                PlayerActionsLocal input = __instance.playerInput;
                if (input == null || input.Primary == null) return;
                if (!input.Primary.IsPressed) XinAxeSemiAutoPlugin.Armed = null;   // 真松手了 → 复位
            }
            catch (Exception) { }
        }
    }

    //  补丁 3（v1.2.2 · 右击挥击 · 照抄左键路径）——挂 AvatarMultiBodyController.StartAnimationUse：
    //    · 右击 = ItemActionRepair.ExecuteAction，修理(:172658)/升级(:172714) 置 RightArmAnimationUse = true
    //      → set_RightArmAnimationUse(:115836-115842) → :115840 emodel.avatarController.StartAnimationUse()
    //      是 useItemHash 触发（「只有使用臂动」+ Use 切片内嵌音）的唯一调用点 ⇒ prefix 挂这里整段掐掉；
    //    · v1.2.0/1.2.1 摘错了类型：AvatarLocalPlayerController 并未声明 StartAnimationUse，HarmonyX 属性式
    //      解析只查声明(DeclaredMethod) ⇒ 返回 null、补丁从未挂上（宿主日志 WARN 为证）；:15706 的 override
    //      实际声明在 AvatarMultiBodyController(:15529 类声明)，故改挂声明类型；
    //    · 动作与左键逐字同源：ItemActionDynamicMelee.ExecuteAction(:168109) 的
    //      holdingEntity.RightArmAnimationAttack = true → set_RightArmAnimationAttack(:115817-115823)
    //      （守门 IsAnimationAttackPlaying() 在 MultiBody 恒 false :15683）→ StartAnimationAttack(:15693-15699)；
    //    · ItemActionRepair.ReadFrom 只读 6 个属性(:172444-172450)，触发硬编码 ⇒ 纯 XML 做不到。
    /// <summary>右击挥击：手持本斧时吞掉 useItemHash 触发，改走与左键同源的 RightArmAnimationAttack。</summary>
    [HarmonyPatch(typeof(AvatarMultiBodyController), "StartAnimationUse")]
    internal static class Patch_RepairSwing
    {
        private static bool Prefix(AvatarMultiBodyController __instance)
        {
            try
            {
                if (!XinAxeSemiAutoPlugin.IsHoldingAxe(__instance)) return true;   // 不是本斧 → 原版 use 臂动
                EntityPlayerLocal player = __instance.entity as EntityPlayerLocal;
                if (player == null) return true;
                player.RightArmAnimationAttack = true;    // 与左键 ExecuteAction(:168109) 逐字同源
                if (!XinAxeSemiAutoPlugin.SwingLogged)
                {
                    XinAxeSemiAutoPlugin.SwingLogged = true;
                    XinLog.Info("右击挥击已接管（同左键路径）");
                }
                return false;                              // 吞掉原版 useItemHash 触发（Use 状态机与其内嵌音频均不播）
            }
            catch (Exception e)
            {
                XinLog.Err("右击挥击接管失败，交还原版：" + e.ToString());
                return true;
            }
        }
    }

    /// <summary>
    /// 统一日志前缀：格式「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文。
    /// 版本取自模组（ZZZ_XinMod_UL）的 ModInfo&lt;Version&gt;，不显示插件自身版本号。
    /// </summary>
    internal static class XinLog
    {
        internal const string Key = "AXE";
        internal const string FallbackVersion = "2.14.0";

        private static string _prefix;
        private static BepInEx.Logging.ManualLogSource _log;

        internal static void Bind(BepInEx.Logging.ManualLogSource log) { _log = log; }

        internal static string Prefix
        {
            get
            {
                if (_prefix != null) return _prefix;
                _prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
                return _prefix;
            }
        }

        internal static void Info(string msg) { if (_log != null) _log.LogInfo(Prefix + msg); }
        internal static void Warn(string msg) { if (_log != null) _log.LogWarning(Prefix + msg); }
        internal static void Err(string msg) { if (_log != null) _log.LogError(Prefix + msg); }

        private static string WithVersion(string v) { return "「XinMod_" + Key + "_V" + v + "」"; }

        /// <summary>三级兜底：① ModManager ② ModInfo.xml ③ 编译期常量（并告警一行）。</summary>
        private static string ResolveVersion()
        {
            // ① ModManager：BepInEx Awake 早于 ModManager 就绪，故首次用到时才取并缓存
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

            // ② 直接读 ModInfo.xml（不开新引用：正则解析 <Version value="..."/>）
            try
            {
                string root = System.IO.Path.GetDirectoryName(Application.dataPath);
                string p = System.IO.Path.Combine(root, "Mods", "ZZZ_XinMod_UL", "ModInfo.xml");
                if (System.IO.File.Exists(p))
                {
                    string text = System.IO.File.ReadAllText(p);
                    System.Text.RegularExpressions.Match mm = System.Text.RegularExpressions.Regex.Match(text, "<Version\\s+value=\"([^\"]+)\"");
                    if (mm.Success) return mm.Groups[1].Value;
                }
            }
            catch (Exception) { }

            // ③ 回退编译期常量
            if (_log != null) _log.LogWarning(WithVersion("0.0.0") + "版本读取失败，回退常量");
            return FallbackVersion;
        }
    }
}
