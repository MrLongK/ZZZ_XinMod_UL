//  ModalUiRegistry.cs —— 自研自绘面板的「模态期」登记表 + 暂停菜单守卫
//  作者：Xinyu莘禹
//
//  为什么需要它（2026-11-15 用户三次反馈「面板开着按 ESC 弹游戏暂停菜单」后立项）：
//    playerInput.Enabled 在 InControl 里**不参与动作更新**，所以 CompassGui 里
//    player.playerInput.Enabled = false 挡不住 ESC。ESC 的真实路径（反编译实证，
//    行号指 DecompileCache\Assembly-CSharp.decompiled.cs）：
//      :499060-499075  NGuiAction("Menu") 的点击委托
//                      → windowManager.CloseAllOpenWindows()
//                      → 返回 false（自绘面板不是 GUIWindow，关不掉任何东西）
//                      → windowManager.SwitchVisible(XUiC_InGameMenuWindow.ID) ⇒ 暂停菜单弹出
//      :487201-487216  SwitchVisible(string) → SwitchVisible(GUIWindow, …)
//      :487271-487319  Open(string, …)       → Open(GUIWindow, …)   ← 所有 ingameMenu 打开都汇到这里
//      :487102-487105  GUIWindowManager 自己的 ESC 只在「有 modal 原生窗」时才关窗，
//                      自绘面板不在 windows 列表里，所以这里也不起作用
//    Hub 之前只拦了 vp_Input / XUi.OnUpdateInput / PlayerMoveController.Update / NGuiAction.OnClick
//    四层（NGuiAction 那层只在面板打开时生效），CompassGui / StorageNetUi 这类自绘窗口完全没有闸。
//
//  方案（用户批准的「方案 1」）：
//    自绘面板打开期间把自己登记进本表（每帧心跳，0.75 秒没心跳自动作废，
//    面板异常退出/被强关都不会留下僵尸登记）；
//    本表的 Harmony 守卫在「ingameMenu 即将打开」那一刻拒绝 ⇒ ESC 只落到面板自己的关闭逻辑。
//
//  刻意不做的两件事（都是误伤源）：
//    ① 不拦 GameManager.Pause：原生暂停（Esc 之外的暂停/回放/NetworkManager 停摆）共用它；
//    ② 不拦 XUiC_InGameMenuWindow.OnOpen：守卫在 GUIWindowManager 这一层就已经拦住了，
//       再拦控制器层只会给「窗口已 Open、控制器被拒」造出半开状态。
//
//  与原生窗口共存：背包/战利品/商人这类原生 modal 窗开着时，ESC 的
//  CloseAllOpenWindows() 会先关掉它并返回 true，暂停菜单根本不会被请求 ⇒ 本守卫
//  **不会**误伤原生窗口的 ESC；只有「屏幕上只剩自绘面板」这一种情形才会拒绝。
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 自研自绘面板登记表。面板打开期间每帧 Touch(id)，关闭时 Release(id)。
/// 计数式（同一 id 重复登记不会叠加），心跳过期自动清除。
/// </summary>
public static class ModalUiRegistry
{
    /// <summary>心跳有效期（秒）。0.75 秒足够覆盖 IMGUI 的 Layout/Repaint 两趟，又不会让僵尸登记活太久。</summary>
    private const float Ttl = 0.75f;

    /// <summary>
    /// 关闭后的「同帧竞态保护」：面板关闭与 GUIWindowManager 处理 ESC 的先后顺序在 Unity 里
    /// 是不确定的（EntityPlayerLocal.Update 与 GUIWindowManager.Update 同为默认顺序）。
    /// 若面板先关、暂停菜单后处理，此刻登记表已空 ⇒ 守卫失效 ⇒ 用户看到「关了面板又弹暂停菜单」。
    /// 所以释放不立即可用，而是保留 0.25 秒；超过这个窗口的再次 ESC 正常暂停。
    /// </summary>
    private const float GraceAfterClose = 0.25f;

    private static readonly Dictionary<string, float> _open = new Dictionary<string, float>();
    private static readonly Dictionary<string, float> _grace = new Dictionary<string, float>();
    private static readonly List<string> _tmp = new List<string>();

    /// <summary>登记 / 续期一个打开中的自绘面板。</summary>
    public static void Touch(string _id)
    {
        if (string.IsNullOrEmpty(_id)) return;
        _open[_id] = Time.unscaledTime;
        _grace.Remove(_id);          // 重新打开 = 竞态保护作废
    }

    /// <summary>注销一个已关闭的自绘面板（保留 0.25 秒的同帧竞态保护）。</summary>
    public static void Release(string _id)
    {
        if (string.IsNullOrEmpty(_id)) return;
        if (!_open.Remove(_id)) return;
        _grace[_id] = Time.unscaledTime + GraceAfterClose;
    }

    /// <summary>当前是否有自绘面板处于打开状态（过期的登记顺手清掉）。</summary>
    public static bool AnyOpen
    {
        get
        {
            Sweep();
            return _open.Count > 0 || _grace.Count > 0;
        }
    }

    // v2.8.8：ESC 归属仲裁 —— 同一帧内只有第一个认领者能处理这次 ESC（先弹窗、再面板、再其它窗口）。
    private static int _escFrame = -1;
    private static string _escOwner;

    /// <summary>
    /// v2.8.8：认领本帧的 ESC。返回 true = 这次 ESC 归调用者处理；同一帧的其它窗口会拿到 false，
    /// 从而保证「按一次 ESC 只关最上面那一层」。
    /// </summary>
    public static bool ClaimEsc(string _id)
    {
        int f = Time.frameCount;
        if (_escFrame != f) { _escFrame = f; _escOwner = null; }
        if (_escOwner != null) return false;
        _escOwner = _id;
        return true;
    }

    /// <summary>吞掉 Menu 动作时的限流日志（1 秒 1 条）。</summary>
    private static float _lastSwallowLog = -99f;
    internal static void LogSwallowOnce()
    {
        float now = Time.unscaledTime;
        if (now - _lastSwallowLog < 1f) return;
        _lastSwallowLog = now;
        XinLog.Info(" ESC 已被自绘面板吞下（未触发 Menu 动作）：打开中 = " + Describe());
    }

    /// <summary>打开中的面板 id 串（日志用）。</summary>
    public static string Describe()
    {
        Sweep();
        _tmp.Clear();
        foreach (KeyValuePair<string, float> kv in _open) _tmp.Add(kv.Key);
        foreach (KeyValuePair<string, float> kv in _grace) _tmp.Add(kv.Key + "(刚关)");
        return _tmp.Count == 0 ? "(无)" : string.Join(" / ", _tmp.ToArray());
    }

    private static void Sweep()
    {
        float now = Time.unscaledTime;
        if (_open.Count > 0)
        {
            _tmp.Clear();
            foreach (KeyValuePair<string, float> kv in _open)
            {
                if (now - kv.Value > Ttl) _tmp.Add(kv.Key);
            }
            for (int i = 0; i < _tmp.Count; i++) _open.Remove(_tmp[i]);
            _tmp.Clear();
        }
        if (_grace.Count > 0)
        {
            _tmp.Clear();
            foreach (KeyValuePair<string, float> kv in _grace)
            {
                if (now > kv.Value) _tmp.Add(kv.Key);
            }
            for (int i = 0; i < _tmp.Count; i++) _grace.Remove(_tmp[i]);
            _tmp.Clear();
        }
    }
}

/// <summary>
/// 暂停菜单守卫：自绘面板打开期间拒绝「打开 ingameMenu」。
/// 只在 GUIWindowManager 的两个 GUIWindow 重载上拦（string 重载最终都汇到这里），
/// 单点收口，不散点补。
/// </summary>
[HarmonyPatch(typeof(GUIWindowManager))]
internal static class Patch_ModalUi_PauseMenuGuard
{
    /// <summary>原版与 UL 的 ingameMenu 窗口 id 都是 "ingameMenu"（windows.xml 实证）。</summary>
    private const string IngameMenuId = "ingameMenu";

    /// <summary>拦截日志限流（1 秒 1 条，避免连按 ESC 刷屏）。</summary>
    private static float _lastLog = -99f;

    [HarmonyPatch("Open", new Type[] { typeof(GUIWindow), typeof(bool), typeof(bool), typeof(bool) })]
    [HarmonyPrefix]
    private static bool OpenPrefix(GUIWindow _w)
    {
        return !Block(_w);
    }

    [HarmonyPatch("SwitchVisible", new Type[] { typeof(GUIWindow), typeof(bool), typeof(bool) })]
    [HarmonyPrefix]
    private static bool SwitchVisiblePrefix(GUIWindow _guiWindow)
    {
        return !Block(_guiWindow);
    }

    /// <summary>该窗口是不是暂停菜单。id 取 GUIWindow.Id（publicized 版可直接读）。</summary>
    private static bool IsIngameMenu(GUIWindow _w)
    {
        if (_w == null) return false;
        string id = null;
        try { id = _w.Id; } catch (Exception) { }
        if (string.IsNullOrEmpty(id)) return false;
        if (string.Equals(id, IngameMenuId, StringComparison.OrdinalIgnoreCase)) return true;
        // UL 用 ULM_InGameMenuWindow 替换了控制器，但 windowGroup 名仍是 ingameMenu；
        // 这里再把运行期 XUiC_InGameMenuWindow.ID 并进来，防某天大修改名。
        string live = XUiC_InGameMenuWindow.ID;
        return !string.IsNullOrEmpty(live) && string.Equals(id, live, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Block(GUIWindow _w)
    {
        try
        {
            if (_w == null) return false;
            if (_w.isShowing) return false;                  // 已在显示 = 收/关路径，放行
            if (!ModalUiRegistry.AnyOpen) return false;      // 没有自绘面板 → 原版行为不变
            if (!IsIngameMenu(_w)) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return false; // 主菜单/加载中不拦
            LogOnce();
            return true;
        }
        catch (Exception)
        {
            return false;                                    // 守卫自己炸了宁可放行（原版行为）
        }
    }

    private static void LogOnce()
    {
        float now = Time.unscaledTime;
        if (now - _lastLog < 1f) return;
        _lastLog = now;
        XinLog.Info(" ESC 已被自绘面板拦下（未打开 ingameMenu）：打开中 = " + ModalUiRegistry.Describe());
    }
}

/// <summary>
/// v2.8.8：ESC 在「Menu 动作」这一层就被吞掉。
/// 为什么还要这一层（已有 GUIWindowManager 守卫）：
///   NGuiAction("Menu") 的点击委托先执行 windowManager.CloseAllOpenWindows()（:499060-499075），
///   再请求 SwitchVisible(ingameMenu)；只靠 GUIWindowManager 守卫虽然不弹菜单，但 CloseAllOpenWindows
///   那一步仍会跑（原生窗口会被连带关掉）。这里在动作入口直接返回 false，等于「这次 ESC 根本没发生」。
/// 只拦 text == "Menu" 的那一个 NGuiAction（:499072/:499076 两处构造都是 "Menu"），
/// 其它动作（背包 Tab / 地图 M / 技能 N …）一律放行，不影响指南针这类「窗口开着但游戏仍在跑」的自绘面板。
/// </summary>
[HarmonyPatch(typeof(NGuiAction), "OnClick")]
[HarmonyPriority(Priority.First)]
internal static class Patch_ModalUi_MenuSwallow
{
    private static bool Prefix(NGuiAction __instance)
    {
        try
        {
            if (__instance == null) return true;
            if (!string.Equals(__instance.text, "Menu", StringComparison.OrdinalIgnoreCase)) return true;
            if (!ModalUiRegistry.AnyOpen) return true;          // 没有自绘面板 → 原版 ESC 行为不变
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return true;    // 主菜单/加载中不拦
            ModalUiRegistry.LogSwallowOnce();
            return false;                                       // 吞掉：不 CloseAllOpenWindows、不请求 ingameMenu
        }
        catch (Exception)
        {
            return true;                                        // 自己炸了宁可放行
        }
    }
}
