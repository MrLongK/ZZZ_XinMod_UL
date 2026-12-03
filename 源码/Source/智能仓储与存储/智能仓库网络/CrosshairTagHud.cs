using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 准星提示区（UL 的 ulmInteractionPrompt 窗口）里常驻显示箱子的网络标签。
    ///
    /// 为什么挂在这里而不是自己另画一层：
    ///   玩家看到的「打开 xxx / 存放同类物品 / (图标) 链接中」那一叠就是 UL 的
    ///   window "windowGroup=toolbelt" 里的 window "ulmInteractionPrompt"
    ///   （controller = XUiC_ULM_InteractionPrompt）。UL 自己用 Harmony Prefix 接管了原版
    ///   XUiC_InteractionPrompt.SetText 并转调这个窗口，所以在这套窗口里加行 =
    ///   跟着原生提示一起显示、一起淡出、位置一致。
    ///
    /// 为什么挂 Update 而不是 SetText / UpdateActivationTexts：
    ///   XUiC_ULM_InteractionPrompt.SetText(string) 里有 `if (text == value) return;` 短路
    ///   ——  准星从一个箱子移到另一个**同类**箱子时提示文字完全相同，那一整段刷新根本不会跑，
    ///   标签就会残留成上一个箱子的。只有 Update(float) 是每帧必经的，拿它做「目标是否变了」的探测。
    ///
    /// ===== v1.2.16：修「任何可交互对象都冒出一个白点 / 彩点」 =====
    /// 三个独立缺陷叠在一起，根因全部来自**引擎把 visible="false" 当「初始隐藏」而不是「常隐」**：
    ///   ① XUiController.OnOpen()（decompiled XUiController.cs:436-455）是**递归**的：
    ///        for (i...) children[i].OnOpen();
    ///        else if (!ViewComponent.IsVisible) { ViewComponent.OnOpen(); ViewComponent.IsVisible = true; }
    ///      工具带窗口组每 OnOpen 一次，就把我们那一行（XML 里 visible="false"）强行翻回**可见**。
    ///      而 ulmInteractionPrompt 对任何可交互对象（橱柜 / 商人 / 工作台 / 箱子）都会显示，
    ///      所以那一行（深色底 + 16x16 的 ui_game_filled_circle）就变成了「到处都有的白点」。
    ///   ② OnClose() 反过来把子节点置 false，下一次 OnOpen 又置 true；可图标颜色在上一次
    ///      Show() 里已经被写成标签色（_icon.Color = c）—— 于是复活的是**染了色的**圆点。
    ///   ③ 旧的 Hide() 用 `if (!_shown) return;` 早退：一次都没 Show 过就一个 setter 都不写，
    ///      而 EnsureControls（唯一会把行收起来的地方）只在 Show() 里被调用 ——
    ///      于是「从没命中过自己的箱子」的玩家永远没有机会收起 XML 默认可见的那一行。
    ///
    /// 正解不是再加一次性收口，而是**每帧拿实时值和期望值比一次**：
    ///   引擎在 OnOpen 里偷着置 true，下一帧就被纠正回来（1 次属性读 + 结构体比较，零分配）。
    ///
    /// 性能：
    ///   Update 的 Postfix 每帧只做「读命中坐标 + 一次字典查找 + 两次结构体比较 + 一次可见性比较」，
    ///   文本拼接与颜色赋值只在 (标签 id) 真的变化时才发生，不会逐帧产生字符串。
    /// </summary>
    internal static class CrosshairTagHud
    {
        private const string RowId = "snTagRow";
        private const string LabelId = "snTagLabel";
        private const string IconId = "snTagIcon";

        private static bool _installed;
        private static XUiController _root;      // 上次绑定控件用的窗口实例（XUi 重建后会自动重找）
        private static XUiController _row;
        private static XUiV_Label _label;
        private static XUiV_Sprite _icon;

        private static string _lastTag = "\0";   // 哨兵：保证第一次一定刷新
        private static int _lastShow = -1;       // -1 未知 / 0 隐藏 / 1 显示

        private static bool _warnedRuntime;
        private static bool _warnedMissing;
        private static bool _ok;                 // 三个控件都绑上了、可以操作

        // 诊断用：当前目标容器的名字（只在开关打开时拼）
        private static string s_target = "none";

        /// <summary>当前准星是否指着一个已显示标签的箱子（给自检/日志用）。</summary>
        internal static bool IsShowing { get { return _lastShow == 1; } }

        /// <summary>挂 Harmony 补丁。UL 不在时只记一条日志，不影响本模组其它功能。</summary>
        internal static void Install(Harmony harmony)
        {
            if (_installed) return;
            try
            {
                Type prompt = AccessTools.TypeByName("XUiC_ULM_InteractionPrompt");
                if (prompt == null)
                {
                    SnLog.Info("未找到 XUiC_ULM_InteractionPrompt（纯原版环境？），准星标签提示不启用。");
                    return;
                }
                MethodInfo update = prompt.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance, null,
                                                     new Type[] { typeof(float) }, null);
                if (update == null)
                {
                    SnLog.Warn("XUiC_ULM_InteractionPrompt 里没有 Update(float)，准星标签提示不启用。");
                    return;
                }
                MethodInfo post = typeof(CrosshairTagHud).GetMethod(
                    "Postfix_Update", BindingFlags.NonPublic | BindingFlags.Static);
                if (post == null)
                {
                    SnLog.Warn("找不到 Postfix_Update，准星标签提示不启用。");
                    return;
                }
                harmony.Patch(update, postfix: new HarmonyMethod(post));
                _installed = true;
                SnLog.Info("准星提示标签已挂载（ulmInteractionPrompt.Update，每帧对齐可见性）");
            }
            catch (Exception e)
            {
                SnLog.Err("准星提示标签挂载失败：" + e.Message);
            }
        }

        /// <summary>标签数据变更（挂签/清除/联机同步）时调用，强制下一次比较重写文字与颜色。</summary>
        internal static void Invalidate()
        {
            _lastShow = -1;
            _lastTag = "\0";
        }

        // 主循环

        private static void Postfix_Update(XUiController __instance)
        {
            try
            {
                if (!_installed || __instance == null) return;

                // v1.2.16：先绑控件 —— 显示和隐藏两条路都必须能操作到那一行。
                // 旧版本只在 Show() 里绑，导致「从没命中过自己箱子」的玩家永远没机会收起默认可见的行。
                if (!EnsureControls(__instance)) return;

                if (!SnCfg.Loaded || !SnCfg.Enabled) { Hide(); return; }

                // v1.2.7：HUD 每帧都会 Get，所以走 1 秒节流版（内部只比一个 float，零分配）；
                // 保证「一进世界、还没打开任何界面」时挂签数据就已经从磁盘读进来了。
                ChestTagRegistry.EnsureLoadedThrottled();

                World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                if (world == null) { Hide(); return; }

                EntityPlayerLocal player = world.GetPrimaryPlayer();
                if (player == null) { Hide(); return; }

                WorldRayHitInfo ray = player.HitInfo;
                if (ray == null || !ray.bHitValid) { Hide(); return; }

                Vector3i pos = ray.hit.blockPos;

                TileEntity te = null;
                try { te = world.GetTileEntity(pos); } catch { te = null; }
                TileEntityLootContainer loot = te as TileEntityLootContainer;
                // 诊断用目标名：只在开关打开时拼字符串（平时零分配、零成本）
                if (SnCfg.EnableWithdrawDiag) s_target = TargetName(loot, pos);

                // 统一闸门 —— 只对「玩家自有固定储物箱 且 在自己 LCB 保护区内」显示标签，
                // 工作台 / 改件台 / 回收机 / POI 箱 / 掉落袋 / 商人物品栏 / 载具与无人机储物都不显示。
                // v1.2.17（用户 2026-11-14 明确要求）：范围外的箱子连「网络文字图样」都不能留。
                //   ChestIndex 的越界清签只在面板扫描/搜索时跑，准星这里是每帧必经路径，
                //   所以命中「仍有挂签但已判为网络外」的箱子时，就地清签（Set(pos, null) 会落盘）。
                if (!SnContainers.IsNetworkChest(loot))
                {
                    if (loot != null)
                    {
                        try
                        {
                            string stale = ChestTagRegistry.GetFor(loot, pos);
                            if (!string.IsNullOrEmpty(stale))
                            {
                                ChestTagRegistry.Set(pos, null);
                                if (SnLog.Once("hud-stale-tag"))
                                    SnLog.Info("准星命中范围外箱子，已清除其挂签（范围外不再显示任何网络字样）：" + pos.ToString());
                            }
                        }
                        catch { }
                    }
                    Hide();
                    return;
                }

                string tagId = ChestTagRegistry.GetFor(loot, pos);

                // 目标与标签都没变：文字颜色不用重写，但**行可见性仍要每帧对齐**
                // （引擎 OnOpen 会把它偷偷翻回 true，见类注释 ①）。
                if (_lastShow == 1 && string.Equals(tagId, _lastTag))
                {
                    EnsureRowVisible(true);
                    return;
                }

                _lastTag = tagId;
                Show(tagId);
            }
            catch (Exception e)
            {
                if (!_warnedRuntime)
                {
                    _warnedRuntime = true;
                    SnLog.Warn("准星标签刷新异常（后续同类异常不再刷屏）：" + e.Message);
                }
            }
        }

        private static void Hide()
        {
            _lastShow = 0;
            _lastTag = "\0";
            EnsureRowVisible(false);
        }

        private static void Show(string tagId)
        {
            SnTagDef def = TagCatalog.Find(tagId);
            // ★ 用户规则：**只标记自己的、并且贴了标签的箱子**。
            // 没贴标签（def == null）时整行一个像素都不出。
            if (def == null) { Hide(); return; }

            try
            {
                Color32 c = TagColorTable.Of(def.Id);
                string text = SnText.Get("storagenet_crosshair_tag", "标签：") + def.Display;

                if (_label != null)
                {
                    _label.Text = text;
                    _label.Color = c;
                }
                if (_icon != null)
                {
                    _icon.Color = c;
                    if (!_icon.IsVisible) _icon.IsVisible = true;
                }
                _lastShow = 1;
                EnsureRowVisible(true);
                if (SnCfg.EnableWithdrawDiag) Diag(def.Id);
            }
            catch (Exception e)
            {
                if (!_warnedRuntime)
                {
                    _warnedRuntime = true;
                    SnLog.Warn("准星标签显示失败（后续不再刷屏）：" + e.Message);
                }
            }
        }

        /// <summary>
        /// v1.2.16 核心：把「这一行该不该显示」对齐到实时值。
        ///
        /// 为什么不缓存「我上次设成了什么」：因为改这个值的不止我们 ——
        /// XUiController.OnOpen()（XUiController.cs:436-455）会递归遍历子节点，把 IsVisible==false
        /// 的节点 **强行置 true**；XUiController.OnClose() 又会置 false。
        /// 只有一个读取实时值、不一致就写的对准器，才能赢过这两条路径。
        /// 成本：1 次属性读（XUiView.IsVisible 是字段判断）+ 1 次比较，值相同时 setter 一句都不进。
        /// </summary>
        private static void EnsureRowVisible(bool show)
        {
            XUiView vc = (_row != null) ? _row.ViewComponent : null;
            if (vc == null) return;
            if (vc.IsVisible != show) vc.IsVisible = show;
        }

        /// <summary>绑定控件；窗口实例换了（XUi 重建）就重找一次。</summary>
        private static bool EnsureControls(XUiController inst)
        {
            // v1.2.16：同一个窗口实例只尝试绑定一次 —— 绑定失败时不要每帧再做三次 GetChildById 递归查找。
            if (ReferenceEquals(_root, inst)) return _ok;

            _root = inst;
            _row = null;
            _label = null;
            _icon = null;
            _ok = false;
            try
            {
                // v1.2.12：三个 id **分别**判定。缺任何一个（或类型不符）都视为「控件不可用」：
                // 后续一律 Hide（连行都不点亮），并只 WARN 一次、点名缺的是谁。
                XUiController row = inst.GetChildById(RowId);
                XUiController lb = inst.GetChildById(LabelId);
                XUiController ic = inst.GetChildById(IconId);

                string missing = null;
                if (row == null) missing = RowId;
                else if (lb == null) missing = LabelId;
                else if (ic == null) missing = IconId;
                if (missing == null)
                {
                    _label = lb.ViewComponent as XUiV_Label;
                    _icon = ic.ViewComponent as XUiV_Sprite;
                    if (_label == null || _icon == null)
                        missing = (_label == null ? LabelId : IconId) + "（类型不符：" +
                                  (_label == null ? lb.ViewComponent == null ? "ViewComponent 为空" : lb.ViewComponent.GetType().Name : "ok") + " / " +
                                  (_icon == null ? ic.ViewComponent == null ? "ViewComponent 为空" : ic.ViewComponent.GetType().Name : "ok") + "）";
                }
                if (missing != null)
                {
                    if (!_warnedMissing)
                    {
                        _warnedMissing = true;
                        SnLog.Warn("准星标签控件不可用，缺 " + missing
                            + "：Config\\XUi\\windows.xml 的补丁可能未生效（UL 环境需清 XmlCache 后重启）；这一行整体不显示。");
                    }
                    return false;
                }
                _row = row;

                // 绑定成功：**立刻**把这一行收起来（本帧随后会被 EnsureRowVisible 继续对准）。
                EnsureRowVisible(false);
                _lastShow = 0;
                _ok = true;
                if (SnCfg.EnableWithdrawDiag) Diag(null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// v1.2.4 诊断（默认关，复用 Config\1_storage_net.xml 的 withdraw_diag 开关）：
        /// 把控件在「绑定 / 显示 / 隐藏」时刻的真实可见性打到日志，用来判定
        /// 「到底是谁把那枚圆点留在提示行里的」。只在状态真的变化时调用，不逐帧刷。
        /// </summary>
        private static void Diag(string tagId)
        {
            try
            {
                XUiView vc = (_row != null) ? _row.ViewComponent : null;
                bool rv = vc != null && vc.IsVisible;
                bool iv = _icon != null && _icon.IsVisible;
                SnLog.Info("准星标签 row=" + (rv ? 1 : 0) + " icon=" + (iv ? 1 : 0)
                    + " tag=" + (string.IsNullOrEmpty(tagId) ? "none" : tagId)
                    + " 目标=" + s_target);
            }
            catch { }
        }

        /// <summary>诊断用容器名（只在开关打开时被调用，平时零分配）。</summary>
        private static string TargetName(TileEntityLootContainer loot, Vector3i pos)
        {
            try
            {
                if (loot == null) return "none";
                string n = null;
                try { n = loot.blockValue.Block.GetBlockName(); } catch { n = null; }
                if (string.IsNullOrEmpty(n)) n = loot.GetType().Name;
                return n + "@" + pos.ToString();
            }
            catch { return "?"; }
        }
    }
}
