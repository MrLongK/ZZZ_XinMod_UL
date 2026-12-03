using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>UI 文案（优先 Localization，缺键回退内置中文）。</summary>
    internal static class SnText
    {
        internal static string Get(string key, string fallback)
        {
            try
            {
                string v = Localization.Get(key);
                if (!string.IsNullOrEmpty(v) && v != key) return v;
            }
            catch { }
            return fallback;
        }
    }

    /// <summary>承载 IMGUI 绘制与每帧输入锁的宿主组件。</summary>
    internal sealed class StorageNetUiBehaviour : MonoBehaviour
    {
        private void OnGUI() { StorageNetUi.Draw(); }
        private void Update()
        {
            StorageNetUi.Tick();
        }
        private void LateUpdate() { StorageNetUi.Tick(); }
        private void OnDestroy() { StorageNetUi.OnHostDestroyed(); }
    }

    /// <summary>
    /// 仓库网络的两个窗口（搜索窗 / 标签选择器）全部用 IMGUI 自绘。
    /// 选 IMGUI 而不是 XUi 自定义窗口，是因为本模组已有成熟先例（传送石碑 v3.0.0），
    /// 且「实时过滤 + 可拖动缩放 + 多针状态」都在同一层里闭环，不必再写 controller 与 XML 注册。
    /// 战利品窗口只注入一个「网络」按钮，点它开这个窗。
    /// </summary>
    internal static class StorageNetUi
    {
        private const float RowH = 26f;
        private const float Pad = 10f;

        private static GameObject s_host;
        private static bool s_tagOpen;
        private static Vector3i s_tagPos;
        private static Rect s_searchRect = new Rect(0f, 0f, 640f, 470f);
        private static Rect s_tagRect = new Rect(0f, 0f, 480f, 330f);
        private static bool s_rectInit;
        private static string s_status = "";
        private static float s_statusTime = -99f;
        private static string s_tagCurrent = null;

        // 战利品窗「网络」按钮与它当前代表的箱子坐标：按钮文案/图标要按这个坐标查挂签状态。
        private static Vector3i s_tagBtnPos;
        // 贴图名实证：ui_game_symbol_store_similar_up / _down 均出现在原版 Data\Config\XUi\windows.xml
        // （L340 与 L893，btnMoveFillAndSmart 用），不是猜的。
        private const string SpriteTagged = "ui_game_symbol_store_similar_up";
        private const string SpriteNoTag = "ui_game_symbol_store_similar_down";

        // 标题栏拖动：GUI.DragWindow(Rect) 只在 GUI.Window 回调里有意义，普通 OnGUI 里调用是空操作，
        // 所以这里用 Event.current 手动算偏移（b38 修为真正可拖）。
        private static bool s_dragTitle;
        private static Vector2 s_dragOffset;

        // 打开前的 playerInput.Enabled 状态：XUi 窗口开着时它本来就是 false，
        // 关弹窗必须还原成「打开前」的值，不能一律置 true（否则箱子窗还开着人却能跑）。
        private static bool s_inputSaved;
        private static bool s_inputWasEnabled;

        // v1.0.5：光标状态同样要记原值 —— 「点挂签卡住、ESC 才恢复」的根因就在这里。
        private static bool s_cursorSaved;
        private static CursorLockMode s_cursorLockSaved;
        private static bool s_cursorVisibleSaved;

        private static int s_layoutW;
        private static int s_layoutH;

        private static Texture2D s_white;
        private static GUIStyle s_title;
        private static GUIStyle s_label;
        private static GUIStyle s_labelDim;
        private static GUIStyle s_small;
        private static GUIStyle s_btn;
        private static readonly Color s_btnBase = new Color(0.26f, 0.28f, 0.33f, 1f);   // v3 UI：圆角按钮底色（沿用原有按钮灰蓝，不引入新令牌）
        private static bool s_assets;

        // ===== v1.2.5：提示改走引擎/UL 原生提示条（window "toolTipPopups" / XUiC_PopupToolTip）=====
        // 用户要求用 UL 自带的那一条小提示，所以整套「自绘提示块」（字段 / GUIStyle / 绘制 / 过期清理）已全部删除。
        // 本地只保留两件状态：上一块文案的键 + 时间戳（相同整块 0.6 秒内不重复），
        // 以及 v1.2.6 的单行预算：最多 TipCatCap 个类目、整行不超过 TipMaxChars 个字符。
        private static string s_tipKey = null;
        private static double s_tipAt = -999.0;
        private const double TipDedupe = 0.6;
        // ShowTooltip 的 _timeout **不是**显示时长：显示节拍由引擎 CountdownTimer(5f) 固定（XUiC_PopupToolTip L412033），
        // _timeout 只在出队时做过期判据（L412231：队列里等了 >= Timeout 秒就丢弃）。
        // 传 0 = 永不过期，保证「整块最后一行」不会被前一行挡住 5 秒后被判过期扔掉。
        private const float TipTimeout = 0f;
        // v1.2.6：整块只发一条，类目最多 5 个，整行不超过 120 字符。
        private const int TipCatCap = 5;
        private const int TipMaxChars = 120;

        internal static bool IsOpen { get { return s_tagOpen; } }

        // lifecycle

        internal static void EnsureHost()
        {
            if (s_host != null) return;
            s_host = new GameObject("XinStorageNetUiHost");
            UnityEngine.Object.DontDestroyOnLoad(s_host);
            s_host.hideFlags = HideFlags.DontSave;
            s_host.AddComponent<StorageNetUiBehaviour>();
            SnLog.Info("UI 宿主已创建");
        }

        internal static void OnHostDestroyed()
        {
            if (IsOpen) CloseAll();
            s_host = null;
        }

        // 战利品窗按钮

        private static ITileEntityLootable s_lootTe;
        private static XUiController s_tagBtn;
        private static bool s_btnMissingLogged;
        // v1.0.5：按钮旁排的文案控件（button 与 label 平级，label 进 button 会挡点击）
        private static XUiController s_btnLabel;
        private static XUiV_Label s_btnLabelView;
        private static XUiController s_btnLabelOwner;   // v1.2.17：s_btnLabelView 属于哪个按钮实例
        private static bool s_btnLabelMissingLogged;
        private static int s_lastHotkeyFrame = -1;
        private static bool s_warnedSkills;

        /// <summary>
        /// 由 Harmony 补丁 XUiC_LootWindow.SetTileEntityChest 的 Postfix 调用。
        /// 时机：玩家每次打开箱子、TE 就绪之后；te == null 表示窗口关闭。
        /// 按钮控件来自 Config\XUi\windows.xml 的 conditional 补丁（UL 与原版各一套挂点）。
        /// </summary>
        internal static void OnLootWindowChest(XUiC_LootWindow win, ITileEntityLootable te)
        {
            s_lootTe = te;
            if (win == null || te == null)
            {
                // v1.0.6 关键修复：箱子窗口一关，下拉面板必须跟着消失。
                // 下拉面板是「跟随这个箱子的上下文动作」——箱子没了它不该还挂在屏幕上。
                // 原来这里直接 return，于是玩家按 ESC（或任何方式关掉箱子）之后，
                // 面板还留在屏幕上、而且此时 s_tagPos 指向一个已经关掉的箱子。
                // v1.0.7：改调 HostGone 版 —— 宿主没了必须把输入强制还回游戏态，
                // 否则「打开前的值」是 UI 态（Enabled=false），玩家走开后会永久卡住。
                if (s_tagOpen) CloseTagPickerHostGone();
                // v1.2.14：窗口关闭 / 没有容器时**也要把按钮收起来**。
                // 原来这里直接 return，按钮就停在上一次的可见状态 —— 商人窗、载具窗这些
                // 也走同一个 windowLooting 的窗口于是会带着上一只箱子的按钮露出来。
                if (win != null) SetNetworkButtonVisible(win.GetChildById("btnSnNetTag"), false);
                ResetTagContext();
                return;
            }

            XUiController btn = win.GetChildById("btnSnNetTag");
            if (btn == null)
            {
                if (!s_btnMissingLogged)
                {
                    s_btnMissingLogged = true;
                    SnLog.Warn("未找到战利品窗按钮 btnSnNetTag：Config\\XUi\\windows.xml 补丁可能未生效（UL 需清 XmlCache 后重启）。");
                }
                return;
            }

            if (!ReferenceEquals(btn, s_tagBtn))
            {
                if (s_tagBtn != null)
                {
                    s_tagBtn.OnPress -= OnTagButtonPressed;
                    s_tagBtn.OnRightPress -= OnTagButtonRightPressed;
                }
                s_tagBtn = btn;

                // v1.1.13（对照参照模组 Smart Network 的注入方式后补上）：
                // 它的 UI_Container_Button_Patch 在拿到控件后**第一件事就是**
                //   childById.ViewComponent.IsVisible = true;
                // 然后才绑 OnPress。本模组此前只绑事件、从没设过 IsVisible ——
                // 结果就是文字（独立的 label 控件）能正常显示，按钮本体却可能一直不可见，
                // 于是鼠标永远打不中它的 BoxCollider，表现成「点了完全没反应」。
                try
                {
                    if (btn.ViewComponent != null)
                    {
                        btn.ViewComponent.IsVisible = true;
                        btn.ViewComponent.Enabled = true;
                    }
                }
                catch (Exception e)
                {
                    SnLog.Warn("设置按钮可见性失败：" + e.Message);
                }

                s_tagBtn.OnPress -= OnTagButtonPressed;
                s_tagBtn.OnPress += OnTagButtonPressed;
                // v1.0.8：右键走独立通道（XUiController.OnPressed 的 case -2 → OnRightPress）
                s_tagBtn.OnRightPress -= OnTagButtonRightPressed;
                s_tagBtn.OnRightPress += OnTagButtonRightPressed;
                // v1.0.5：按钮旁排的文案 label（不是 button 子元素，label 会挡点击）
                s_btnLabel = null;
                s_btnLabelView = null;
                s_btnLabelOwner = null;
                try
                {
                    // <ulmButton> 内部的 label 名固定为 btnLabel，与 button 同属一层 rect，
                    // 所以从按钮的父控件里找才精准（直接全窗口找会命中别的 ulmButton）。
                    XUiController parent = (s_tagBtn != null) ? s_tagBtn.Parent : null;
                    XUiController lb = (parent != null) ? parent.GetChildById("btnLabel") : null;
                    if (lb != null)
                    {
                        s_btnLabel = lb;
                        s_btnLabelView = lb.ViewComponent as XUiV_Label;
                        s_btnLabelOwner = btn;
                    }
                    else if (!s_btnLabelMissingLogged)
                    {
                        s_btnLabelMissingLogged = true;
                        SnLog.Warn("未找到 ulmButton 内部 label（btnLabel），按钮文字将不可更新。");
                    }
                }
                catch { }
                SnLog.Info("战利品窗「网络」按钮已绑定。");
            }
            // 控件实例可能是同一个，但玩家换了一个容器 —— 每次 SetTileEntityChest 都要重刷按钮态。
            // v1.1.33：工作台 / 改件台 / 回收机 / 载具储物等也会走到这里（它们实现 ITileEntityLootable），
            // 但不是仓库网络箱 —— 按钮必须直接隐藏，而不是无脑显示（旧版无脑 true 是误挂签的入口之一）。
            bool isNetChest = SnContainers.IsNetworkChest(te);
            s_tagBtnPos = isNetChest ? te.ToWorldPos() : default(Vector3i);
            SetNetworkButtonVisible(btn, isNetChest);

            if (isNetChest) RefreshTagButton();
        }

        /// <summary>
        /// 统一设置挂签按钮（含旁排 label）显隐 —— **全局唯一收口点**。
        ///
        /// v1.2.17 三处硬化（和准星标签 v1.2.16 同一类根因）：
        ///   ① **读实时值再写**：XUiController.OnOpen()（XUiController.cs:436-455）会递归把
        ///      IsVisible==false 的子节点强行置 true，所以「写一次就不管」必然被翻回来；
        ///   ② **label 惰性解析 + 归属校验**：<ulmButton> 的文字是父级里的独立 label，
        ///      不跟着 button 一起隐藏。窗口重建后 s_btnLabelView 可能还捏着上一份实例，
        ///      直接用就漏收 —— 这里按 s_btnLabelOwner 校验，不符就当场重找；
        ///      原版分支的 snBtnLabel 是另一套节点名，一并兜住；
        ///   ③ 三个调用点（SetTileEntityChest / ContainerStandardControls.Init / .OnOpen）
        ///      全部走这里，禁止再各写一份「只设 button」的代码 —— 那正是本轮要修的漏网处。
        /// </summary>
        internal static void SetNetworkButtonVisible(XUiController btn, bool visible)
        {
            try
            {
                if (btn != null && btn.ViewComponent != null)
                {
                    if (btn.ViewComponent.IsVisible != visible) btn.ViewComponent.IsVisible = visible;
                    if (btn.ViewComponent.Enabled != visible) btn.ViewComponent.Enabled = visible;
                }
            }
            catch { }

            try
            {
                // 归属不符（换了按钮实例）→ 重找旁排 label：UL 是 ulmButton 内部的 btnLabel，
                // 原版分支是 header 里的 snBtnLabel，两个名字都试。
                if (btn != null && (s_btnLabelView == null || !ReferenceEquals(s_btnLabelOwner, btn)))
                {
                    XUiController parent = btn.Parent;
                    XUiController lb = (parent != null) ? parent.GetChildById("btnLabel") : null;
                    if (lb == null && parent != null) lb = parent.GetChildById("snBtnLabel");
                    s_btnLabel = lb;
                    s_btnLabelView = (lb != null) ? lb.ViewComponent as XUiV_Label : null;
                    s_btnLabelOwner = btn;
                }
                if (s_btnLabelView != null && s_btnLabelView.IsVisible != visible)
                    s_btnLabelView.IsVisible = visible;
            }
            catch { }
        }

        /// <summary>当前容器窗的宿主是不是仓库网络箱（给 ContainerStandardControls 补丁做显隐用）。</summary>
        internal static bool CurrentHostIsNetworkChest
        {
            get { return SnContainers.IsNetworkChest(s_lootTe); }
        }

        /// <summary>
        /// v1.2.14：从**窗口上下文**解析「这次打开的是哪个容器」。
        /// 为什么不再只看 s_lootTe：windowLooting 是商人 / 载具 / 工作台 / POI 箱子 / 自家箱子**共用**的窗口，
        /// 而 s_lootTe 只在 SetTileEntityChest 被调用时更新；商人窗这类不经过它的窗口会让按钮
        /// 停在上一次的可见状态 —— 用户看到的「商人身上还有标签记号」就是这么来的。
        /// 取法：从控件沿 Parent 往上找战利品窗口控制器，读它自己的 te（反编译 XUiC_LootWindow:
        /// `public ITileEntityLootable te;`，SetTileEntityChest 里赋值、关窗时置 null）。
        /// **解析不到一律返回 null**（按「不是」处理，宁可不显示）。
        /// </summary>
        internal static ITileEntityLootable ResolveOpenContainer(XUiController inst)
        {
            try
            {
                XUiController c = inst;
                for (int depth = 0; c != null && depth < 8; depth++)
                {
                    XUiC_LootWindow lw = c as XUiC_LootWindow;
                    if (lw != null) return lw.te;          // 可能是 null（关窗 / 非战利品窗）→ 由调用方按「不是」处理
                    c = c.Parent;
                }
            }
            catch { }
            return null;
        }

        /// <summary>v1.2.14：这次打开的容器是不是「自有的、且在自己 LCB 内的储物箱」——复用 SnContainers 同一套判定。</summary>
        internal static bool IsOpenContainerNetworkChest(XUiController inst)
        {
            try { return SnContainers.IsNetworkChest(ResolveOpenContainer(inst)); }
            catch { return false; }
        }

        /// <summary>
        /// 把「当前箱子挂的标签」同步到战利品窗按钮上：色块底色 + 旁排文案。
        /// v1.0.5 起由「换图标」改成「色块随标签变色 + 文案写标签名」，
        /// 配色复用 TagColorTable（与准星提示同一份表，不另起炉灶）。
        /// </summary>
        private static void RefreshTagButton()
        {
            RefreshTagButtonFor(ChestTagRegistry.GetFor(s_lootTe as TileEntityLootContainer, s_tagBtnPos));
        }

        /// <summary>
        /// 按指定标签刷新按钮。联机时应传服务端回包里的 tagId ——
        /// 客户端本地缓存要等随后的 TagSync 才更新，直接读缓存会闪一下旧值。
        /// </summary>
        private static void RefreshTagButtonFor(string tagId)
        {
            if (s_tagBtn == null || s_tagBtn.ViewComponent == null) return;
            try
            {
                SnTagDef def = TagCatalog.Find(tagId);
                Color32 c = TagColorTable.Of(def != null ? def.Id : null);
                string text = (def == null)
                    ? SnText.Get("storagenet_btn_none", "标签：无 ▼")
                    : SnText.Get("storagenet_btn_prefix", "标签：") + def.Display + " ▼";
                string tip = def == null
                    ? SnText.Get("storagenet_btn_tag_none", "标签：给这个箱子贴个标签")
                    : SnText.Get("storagenet_btn_tag_set", "标签：当前=") + def.Display;

                var v = s_tagBtn.ViewComponent as XUiV_Button;
                if (v != null)
                {
                    // 赋值前先比一次：这些 setter 都会置 isDirty，本函数每次开箱都跑
                    if (v.ToolTip != tip) v.ToolTip = tip;
                    // v1.1.20：<ulmButton> 的 button 用 ui_empty 做点击底（本就透明），
                    // 外观完全由内部的 texture + label 承担，这里不再动它的颜色。
                }
                if (s_btnLabelView != null)
                {
                    if (s_btnLabelView.Text != text) s_btnLabelView.Text = text;
                    if (s_btnLabelView.Color != c) s_btnLabelView.Color = c;
                    if (!s_btnLabelView.IsVisible) s_btnLabelView.IsVisible = true;
                }
            }
            catch (Exception e)
            {
                SnLog.Warn("刷新挂签按钮状态失败: " + e.Message);
            }
        }

        internal static void OnTagButtonPressed(XUiController sender, int mouseButton)
        {
            try
            {
                // v1.1.12 诊断：确认点击是否真的进到回调。
                // 如果日志里连这行都没有，说明是「鼠标没打中按钮」（collider 问题），
                // 而不是逻辑问题 —— 这两种情况的修法完全不同。
                SnLog.Info("网络按钮左键回调，mouseButton=" + mouseButton);
                // === 2026-10-28 实证（反编译 Assembly-CSharp，见 _decomp\full）===
                //   XUiView.OnClick()  →  controller.Pressed(UICamera.currentTouchID)
                //   NGUI 里鼠标左键的 currentTouchID = -1（右键才是 -2）
                //   XUiController.OnPressed(int)（_decomp\full\XUiController.cs:387-398）：
                //       case -1: this.OnPress?.Invoke(this, -1);      ← 订阅者拿到的就是 -1
                //       case -2: this.OnRightPress?.Invoke(this, -2);
                //   所以 OnPress 事件的第二参数**恒为 -1**，永远不会是 0。
                //   历史上这里写成 `mouseButton != 0`，导致每次左键点击都在第一行被静默吞掉 ——
                //   这正是「按钮已绑定日志有、但点击后既无反应也无报错」的根因（b38 修复）。
                if (mouseButton != -1) return; // 只认左键：-1；右键走 OnRightPress

                ITileEntityLootable te = s_lootTe;
                if (te == null)
                {
                    Status(SnText.Get("sn_msg_no_chest", "请先打开一个箱子"));
                    return;
                }
                // v1.2.14：与显隐同一个判定源（窗口上下文），不在点击路径里另写一套
                if (!IsOpenContainerNetworkChest(sender))
                {
                    Status(SnText.Get("sn_msg_not_player_storage", "只有储物箱能贴标签（工作台/载具不行）"));
                    return;
                }

                // v1.1.4 对照参照模组 Smart Network v2.4.2 的 Localization 修正交互方向：
                //   sn_tooltip_change_category = "[L-Click] Category Palette | [Shift+L-Click] Next Category"
                //   即 **左键 = 打开分类面板**、**Shift+左键 = 下一个分类**。
                //   本模组此前是「左键循环 / 右键面板」，方向正好相反 —— 现改为与 SN 一致。
                //   右键保留为「反向切上一个」的额外便利（SN 没有这个方向）。
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (shift)
                {
                    CycleTag(1);          // Shift+左键 = 下一个（对齐 SN）
                    return;
                }
                if (IsOpen)
                {
                    CloseTagPicker();     // 左键再点 = 收起面板
                    return;
                }
                OpenTagPicker(te.ToWorldPos());   // 左键 = 打开分类面板（对齐 SN）
            }
            catch (Exception e)
            {
                SnLog.Err("网络按钮异常：" + e.Message);
            }
        }

        /// <summary>
        /// 右键「网络」按钮 = 打开 / 收起下拉面板（精确选择）。
        /// 右键在 XUiController.OnPressed 里走 case -2 → OnRightPress 事件，与左键的 OnPress 分开。
        /// 这正好解释了参考截图里为什么既有「循环切换」又有「下拉面板」两种形态 —— 两条通道。
        /// </summary>
        internal static void OnTagButtonRightPressed(XUiController sender, int mouseButton)
        {
            try
            {
                if (mouseButton != -2) return;

                // v1.1.4：左键已改成「打开分类面板」（对齐 SN），右键改为 **反向切上一个分类**。
                // 这是本模组比 SN 多的一个方向（SN 只提供 Shift+左键 向后，没有反向）。
                ITileEntityLootable te = s_lootTe;
                if (te == null)
                {
                    Status(SnText.Get("sn_msg_no_chest", "请先打开一个箱子"));
                    return;
                }
                // v1.2.14：与显隐同一个判定源（窗口上下文），不在点击路径里另写一套
                if (!IsOpenContainerNetworkChest(sender))
                {
                    Status(SnText.Get("sn_msg_not_player_storage", "只有储物箱能贴标签（工作台/载具不行）"));
                    return;
                }
                if (IsOpen) CloseTagPicker();
                CycleTag(-1);
            }
            catch (Exception e)
            {
                SnLog.Err("网络按钮右键异常：" + e.Message);
            }
        }

        /// <summary>
        /// 循环切换当前箱子的分类。dir = +1 顺向、-1 逆向。
        /// 索引空间是「禁用 + 13 个标签」共 14 个位置：0 = 禁用，1..N = TagCatalog.All[i-1]。
        /// 走的是本地权威写入（ApplyTagNow），所以切换即刻生效、按钮文案与颜色同步刷新。
        /// </summary>
        private static void CycleTag(int dir)
        {
            int n = TagCatalog.All.Length + 1;              // +1 = 首项「禁用」
            if (n <= 1) return;

            SnTagDef curDef = TagCatalog.Find(ChestTagRegistry.GetFor(s_lootTe as TileEntityLootContainer, s_tagBtnPos));
            int idx = (curDef == null) ? 0 : (TagCatalog.IndexOf(curDef.Id) + 1);
            if (idx < 0 || idx >= n) idx = 0;

            int next = ((idx + dir) % n + n) % n;           // 负数也安全
            int tagIndex = (next == 0) ? -1 : (next - 1);   // 0 → 清除挂签

            string name = (tagIndex < 0)
                ? SnText.Get("storagenet_tag_disable", "禁用")
                : TagCatalog.At(tagIndex).Display;
            SnLog.Info("按钮循环切换分类：" + (curDef != null ? curDef.Display : "禁用")
                       + " → " + name + "（" + (dir > 0 ? "顺向" : "逆向") + "）");

            ApplyTagNow(tagIndex);
        }

        // 热键

        /// <summary>
        /// 热键轮询。Tick 会被 Update 与 LateUpdate 各调一次，用帧号去重，否则一次按键触发两遍。
        /// 组合键必须拆成 GetKey(修饰) + GetKeyDown(主键)：Input.GetKeyDown("Alt+N")
        /// 会每帧抛 "Input Key named: Alt+N is unknown"（规范铁律 1d）。
        /// </summary>
        /// <summary>
        /// Hub 控制中心（HubKeys 热键总线）接管本功能热键后置 true。
        /// 置 true 后本 DLL 不再自己判键 —— 否则一次按键会被 Hub 与本文件各处理一遍，
        /// 搜索窗开了又关（翻两下就回到原点），倾倒会连发。Hub 缺席时保持 false 走自带轮询。
        /// </summary>
        internal static bool HubDrivesHotkey;

        /// <summary>Hub 热键总线回调：一键倾倒。</summary>
        internal static void DumpFromHotkey()
        {
            try
            {
                if (!SnCfg.Loaded || !SnCfg.Enabled || IsOpen) return;
                if (LocalPlayer() == null) return;
                StorageNetShell.RequestDump();
            }
            catch (Exception e)
            {
                SnLog.Err("倾倒热键异常：" + e.Message);
            }
        }

        // v2.3.0 架构修订：ToggleFromHotkey（搜索窗热键回调）已删除 ——
        // 搜索 UI 并入 Hub「仓库网络」页签，本功能不再有独立搜索窗热键。

        private static void PollHotkeys()
        {
            int frame = Time.frameCount;
            if (frame == s_lastHotkeyFrame) return;
            s_lastHotkeyFrame = frame;

            if (!SnCfg.Loaded || !SnCfg.Enabled || IsOpen) return;
            if (LocalPlayer() == null) return;

            // Hub 接管后由 HotkeyBus 统一驱动，这里不再判键（b27 的注释已说明原因）。
            if (HubDrivesHotkey) return;

            try
            {
                if (SnCfg.DumpKey != null && SnCfg.DumpKey.PressedDown())
                {
                    StorageNetShell.RequestDump();
                }
            }
            catch (Exception e)
            {
                SnLog.Err("热键处理异常：" + e.Message);
            }
        }

        private static EntityPlayerLocal LocalPlayer()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.World == null) return null;
                return GameManager.Instance.World.GetPrimaryPlayer();
            }
            catch { return null; }
        }

        /// <summary>
        /// 战利品窗现在是否还开着。
        /// 拿不到 UI / 抛异常时一律返回 true（「当作还开着」）——宁可面板多留一帧，
        /// 也不要在 UI 还没初始化好的瞬间把玩家刚打开的面板误关掉。
        /// </summary>
        private static bool IsLootWindowOpen()
        {
            // v1.1.6 关键修复：**不要**用 windowManager.IsWindowOpen("windowLooting")。
            // 实测日志（v1.1.5，2026-10-28 23:24:38）：
            //   标签选择器打开 -735, 42, -557 当前=无（本地权威）
            //   标签选择器关闭（宿主已关闭，强制归还输入）     ← 只隔 4 毫秒
            // 箱子窗口明明还开着，这个 API 在 UL 环境下却返回 false，
            // 于是 Tick 里的兜底判断把刚打开的面板当场收掉 —— 玩家看到的就是「点了没反应」。
            //
            // 改用 Harmony 补丁 XUiC_LootWindow.SetTileEntityChest 维护的 s_lootTe：
            // 打开箱子时 Postfix 会传非 null、关窗时传 null，这条链路是 UL 也必须走的，
            // 比窗口名查询可靠。关窗的其它路径（ESC / 走开 / 传送）UL 同样会走它。
            return s_lootTe != null;
        }

        /// <summary>
        /// 搜索窗默认热键是 K，而原版「技能」界面也绑 K。
        /// 玩家按 K 时原版会先把 skills 窗口打开，若不处理，XUi 窗口和本面板会同时存在、
        /// 两套输入系统抢鼠标点击。所以打开搜索窗前先关掉它。
        /// 实证：GUIWindowManager.Close(string) 内部先 HasWindow 判空，窗口没开时是空操作、不抛异常
        /// （反编译 Assembly-CSharp.decompiled.cs L487375）；窗口组名 "skills" 来自原版 xui.xml。
        /// 这是辅助动作，任何异常都只记一次 WARN，绝不影响搜索窗本体。
        /// </summary>
        private static void CloseSkillsWindow()
        {
            try
            {
                EntityPlayerLocal p = LocalPlayer();
                if (p == null) return;
                LocalPlayerUI ui = p.PlayerUI;
                if (ui == null || ui.mWindowManager == null) return;
                ui.mWindowManager.Close("skills");
            }
            catch (Exception e)
            {
                if (!s_warnedSkills)
                {
                    s_warnedSkills = true;
                    SnLog.Warn("关闭技能窗失败（搜索窗不受影响）：" + e.Message);
                }
            }
        }

        /// <summary>
        /// 首次进入 / 分辨率变化时居中一次。窗口尺寸没变就保持玩家拖到过的位置，不强行甩回中间。
        /// </summary>
        private static void EnsureLayout()
        {
            int w = Screen.width;
            int h = Screen.height;
            if (s_rectInit && w == s_layoutW && h == s_layoutH) return;
            s_rectInit = true;
            s_layoutW = w;
            s_layoutH = h;
            s_searchRect.x = Mathf.Max(0f, (w - s_searchRect.width) * 0.5f);
            s_searchRect.y = Mathf.Max(0f, (h - s_searchRect.height) * 0.5f - 30f);
            s_tagRect.x = Mathf.Max(0f, (w - s_tagRect.width) * 0.5f);
            s_tagRect.y = Mathf.Max(0f, (h - s_tagRect.height) * 0.5f);
        }

        internal static void OpenTagPicker(Vector3i pos)
        {
            EnsureHost();
            LayoutDrop();
            s_tagOpen = true;
            s_tagPos = pos;
            s_tagCurrent = ChestTagRegistry.GetFor(s_lootTe as TileEntityLootContainer, pos);
            s_dragTitle = false;
            ApplyInput(true);
            SnTagDef cur = TagCatalog.Find(s_tagCurrent);
            SnLog.Info("标签选择器打开 " + pos.ToString() + " 当前="
                       + (cur != null ? cur.Display + "(" + cur.Id + ")" : "无"));
        }

        /// <summary>
        /// 只关标签弹窗：选完 / 按 ESC / 点关闭都走这里。
        /// 不碰定位针（针属于搜索与定位流程，与挂签无关），只把输入态还原成打开前的样子。
        /// </summary>
        /// <summary>收起面板（宿主仍在，比如玩家点选/ESC/点外部）。输入态还原成打开面板前的样子。</summary>
        internal static void CloseTagPicker() { CloseTagPickerCore(false); }

        /// <summary>
        /// 宿主（战利品窗）已经消失时的收起：**强制把输入还回游戏正常态**。
        /// 与 CloseTagPicker 的差别只在输入态处理 —— 宿主没了，
        /// 「打开前的值」本身就是 UI 态（Enabled=false、光标可见），照原值还原会把玩家锁死。
        /// </summary>
        internal static void CloseTagPickerHostGone() { CloseTagPickerCore(true); }

        internal static bool CloseTagPickerIfOpen()
        {
            if (!s_tagOpen) return false;
            CloseTagPickerCore(false);
            return true;
        }

        private static void CloseTagPickerCore(bool hostGone)
        {
            if (!s_tagOpen) return;
            s_tagOpen = false;
            s_dragTitle = false;
            s_tagPos = default(Vector3i);
            s_tagCurrent = null;
            ApplyInput(false, hostGone);
            SnLog.Info(hostGone
                ? "标签选择器关闭（宿主已关闭，强制归还输入）"
                : "标签选择器关闭");
            ModalRelease();
        }

        internal static void CloseAll()
        {
            if (!IsOpen) return;
            s_tagOpen = false;
            s_dragTitle = false;
            ResetTagContext();
            ApplyInput(false);
            SnLog.Info("窗口关闭");
            ModalRelease();
        }

        private static void ResetTagContext()
        {
            s_lootTe = null;
            s_tagPos = default(Vector3i);
            s_tagBtnPos = default(Vector3i);
            s_tagCurrent = null;
        }

        internal static void OnChestIdentityChanged(Vector3i pos)
        {
            if (s_tagBtnPos == pos)
            {
                RefreshTagButtonFor(null);
                s_tagCurrent = null;
            }
            if (s_tagOpen && s_tagPos == pos) CloseTagPickerHostGone();
        }

        // ===== v3 UI：ModalUiRegistry 接入（只读反射调用，Hub 缺席时退化为旧行为） =====
        private const string ModalId = "storage.panel";
        private static bool s_modalProbed;
        private static bool s_modalOk;
        private static System.Reflection.MethodInfo s_modalTouch;
        private static System.Reflection.MethodInfo s_modalRelease;
        private static System.Reflection.MethodInfo s_modalClaim;

        private static void ModalProbe()
        {
            if (s_modalProbed) return;
            s_modalProbed = true;
            System.Type t = null;
            foreach (System.Reflection.Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                t = asm.GetType("ModalUiRegistry", false);
                if (t != null) break;
            }
            if (t == null) return;
            System.Reflection.BindingFlags sbf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            s_modalTouch = t.GetMethod("Touch", sbf);
            s_modalRelease = t.GetMethod("Release", sbf);
            s_modalClaim = t.GetMethod("ClaimEsc", sbf);
            s_modalOk = (s_modalTouch != null) && (s_modalRelease != null);
        }

        private static void ModalTouch()
        {
            ModalProbe();
            if (!s_modalOk) return;
            try { s_modalTouch.Invoke(null, new object[] { ModalId }); }
            catch (Exception) { }
        }

        private static void ModalRelease()
        {
            ModalProbe();
            if (!s_modalOk) return;
            try { s_modalRelease.Invoke(null, new object[] { ModalId }); }
            catch (Exception) { }
        }

        /// <summary>ESC 归属仲裁：表缺席时返回 true（回到旧版「自己关」的行为）。</summary>
        private static bool ClaimEsc()
        {
            ModalProbe();
            if (s_modalClaim == null) return true;
            try { return (bool)s_modalClaim.Invoke(null, new object[] { ModalId }); }
            catch (Exception) { return true; }
        }

        // input / cursor
        // input / cursor

        internal static void Tick()
        {
            PollHotkeys();
            if (!IsOpen) return;
            // v3 UI：弹窗打开期间每帧登记模态表，ESC 归属仲裁靠它识别「有自绘弹窗在最上层」
            if (s_tagOpen) ModalTouch(); else ModalRelease();
            try
            {
                // v1.0.6 双保险：箱子窗口如果已经不在了，面板跟着收。
                // 关窗不一定都经过 SetTileEntityChest(null)（比如某些走 windowManager 的路径），
                // 光靠 OnLootWindowChest 兜不住，所以每帧再看一眼窗口是否还开着。
                if (!IsLootWindowOpen())
                {
                    // v1.0.7：HostGone 版 —— 宿主没了要把输入强制还回游戏态
                    CloseTagPickerHostGone();
                    return;
                }
                TileEntityLootContainer live = s_lootTe as TileEntityLootContainer;
                if (live == null || live.ToWorldPos() != s_tagPos)
                {
                    CloseTagPickerHostGone();
                    return;
                }
                // 标签面板绑定的是箱体而不是坐标；拆除/换新后旧选择不得落到新箱上。
                s_tagCurrent = ChestTagRegistry.GetFor(live, s_tagPos);
                // ESC 关闭弹窗。放 Tick 而不是 OnGUI：OnGUI 只在有输入事件时跑，
                // 而 Tick 每帧执行，且弹窗打开时 playerInput 已禁用，不会漏给游戏本体。
                // 另有 Patch_SwallowEscOnDrop 保证 ESC 只收面板、不关箱子窗。
                if (Input.GetKeyDown(KeyCode.Escape) && ClaimEsc())
                {
                    CloseTagPicker();
                    return;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                var p = LocalPlayer();
                if (p != null)
                {
                    var input = p.playerInput;
                    if (input != null && input.Enabled)
                    {
                        input.Enabled = false;
                        if (input.Look != null) input.Look.ClearInputState();
                        if (input.Move != null) input.Move.ClearInputState();
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// 接管 / 归还输入态。
        ///
        /// v1.0.7 关键补丁：新增 <paramref name="hostGone"/>。
        /// 「还原到打开前的值」这条规则只在**宿主还活着**时成立。
        /// 如果宿主（战利品窗）已经关了——比如玩家走开、传送、被别的窗口顶掉——
        /// 打开前的那个值本身就是「箱子窗开着时的 UI 态」（Enabled=false、光标可见），
        /// 照原值还原会把玩家**永久锁在不能动、看不到鼠标**的状态里。
        /// 所以宿主没了就必须回到**游戏内正常态**：Enabled=true、光标锁定隐藏。
        /// </summary>
        private static void ApplyInput(bool open, bool hostGone = false)
        {
            try
            {
                var p = LocalPlayer();
                if (open)
                {
                    // 记下打开前的状态：XUi 箱子窗开着时它本来就是 false，
                    // 关闭时必须还原成原值，一律置 true 会让玩家在箱子窗还开着时能跑动。
                    if (!s_inputSaved && p != null && p.playerInput != null)
                    {
                        s_inputSaved = true;
                        s_inputWasEnabled = p.playerInput.Enabled;
                    }
                    // v1.0.5 关键修复：光标状态也要记原值。
                    // 旧代码关闭时无条件 `Locked + visible=false`，而「点挂签保存」是从战利品窗
                    // （XUi 界面）里点的——那时游戏本该保持光标可见。无条件锁回去的结果是：
                    // 面板关了、箱子窗还开着，但鼠标不见了、点不动任何东西 ⇒ 玩家体感「卡住」，
                    // 按 ESC 让游戏自己关掉箱子窗才把光标还回来 ⇒ 体感「ESC 后才恢复」。
                    if (!s_cursorSaved)
                    {
                        s_cursorSaved = true;
                        s_cursorLockSaved = Cursor.lockState;
                        s_cursorVisibleSaved = Cursor.visible;
                    }
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    if (p != null && p.playerInput != null)
                    {
                        p.playerInput.Enabled = false;
                        if (p.playerInput.Look != null) p.playerInput.Look.ClearInputState();
                        if (p.playerInput.Move != null) p.playerInput.Move.ClearInputState();
                    }
                }
                else if (hostGone)
                {
                    // 宿主已经关掉：回到游戏内正常态，而不是「面板打开前」那个 UI 态。
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    if (p != null && p.playerInput != null)
                    {
                        p.playerInput.Enabled = true;
                        if (p.playerInput.Look != null) p.playerInput.Look.ClearInputState();
                        if (p.playerInput.Move != null) p.playerInput.Move.ClearInputState();
                    }
                    s_cursorSaved = false;
                    s_inputSaved = false;
                }
                else
                {
                    // 归还光标：有原值就还原原值，没有才回到「游戏内」的锁定态。
                    if (s_cursorSaved)
                    {
                        Cursor.lockState = s_cursorLockSaved;
                        Cursor.visible = s_cursorVisibleSaved;
                        s_cursorSaved = false;
                    }
                    else
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                    if (p != null && p.playerInput != null)
                    {
                        p.playerInput.Enabled = s_inputSaved ? s_inputWasEnabled : true;
                    }
                    s_inputSaved = false;
                }
                // 诊断（任务书要求留日志）：一次挂签点完看这两行就能判断是不是输入态没还回去。
                SnLog.Info("输入态" + (open ? "接管" : "归还")
                    + (hostGone && !open ? "（宿主已关闭→恢复游戏态）" : "")
                    + "：playerInput.Enabled=" + ((p != null && p.playerInput != null) ? p.playerInput.Enabled.ToString() : "n/a")
                    + " cursor=" + Cursor.lockState + "/visible=" + Cursor.visible
                    + (open ? ("（原值 " + (s_inputSaved ? s_inputWasEnabled.ToString() : "n/a")
                               + "，光标 " + s_cursorLockSaved + "/" + s_cursorVisibleSaved + "）")
                            : ""));
            }
            catch (Exception e) { SnLog.Err("输入切换失败: " + e.Message); }
        }

        // resources

        private static void EnsureAssets()
        {
            float scale = Screen.height / 1080f;
            if (scale < 1f) scale = 1f;
            if (scale > 2.2f) scale = 2.2f;
            bool rescale = !Mathf.Approximately(scale, s_appliedScale);
            if (s_assets && s_white != null && !rescale) return;
            s_appliedScale = scale;
            s_scale = scale;
            DropW = 300f * scale;
            DropRowH = 32f * scale;
            DropTitleH = 36f * scale;
            s_assets = true;
            if (s_white == null)
            {
                s_white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                s_white.hideFlags = HideFlags.HideAndDontSave;
                s_white.SetPixel(0, 0, Color.white);
                s_white.Apply();
            }
            // 九宫格圆角样式：纹理按档重建（scale 变化时 Assure 会重跑，旧纹理随 GUIStyle 一起换掉）
            s_texR4 = RoundTex(4);
            s_texR8 = RoundTex(8);
            s_texR13 = RoundTex(13);
            s_box4 = RoundStyle(s_texR4, 4);
            s_box8 = RoundStyle(s_texR8, 8);
            s_box13 = RoundStyle(s_texR13, 13);
            s_title = new GUIStyle(GUI.skin.label);
            s_title.fontSize = Mathf.RoundToInt(20f * s_scale);
            s_title.fontStyle = FontStyle.Bold;
            s_title.alignment = TextAnchor.MiddleLeft;
            s_title.normal.textColor = new Color(1f, 0.86f, 0.45f);

            s_label = new GUIStyle(GUI.skin.label);
            s_label.fontSize = Mathf.RoundToInt(18f * s_scale);
            s_label.alignment = TextAnchor.MiddleLeft;
            s_label.clipping = TextClipping.Clip;
            s_label.normal.textColor = new Color(0.92f, 0.92f, 0.92f);

            s_labelDim = new GUIStyle(s_label);
            s_labelDim.normal.textColor = new Color(0.55f, 0.55f, 0.55f);

            s_small = new GUIStyle(GUI.skin.label);
            s_small.fontSize = Mathf.RoundToInt(16f * s_scale);
            s_small.alignment = TextAnchor.MiddleLeft;
            s_small.normal.textColor = new Color(0.72f, 0.72f, 0.72f);

            s_btn = new GUIStyle(GUI.skin.button);
            s_btn.fontSize = Mathf.RoundToInt(16f * s_scale);
            s_btn.padding = new RectOffset(6, 6, 3, 3);

            // v3 UI：标签弹窗的 × 改为圆角自绘 —— 底色由 RoundButton 的 Round 独占，
            // s_btn 只负责文字（不再挂 border/background：否则 6 半径白纹理叠在 8 半径底上，
            // 盖掉 hover/down 的 fill，四角还会双套 AA）。
            if (s_texBtn == null) s_texBtn = RoundTex(6);
            s_btn.alignment = TextAnchor.MiddleCenter;
            s_btn.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
            s_btn.hover.textColor = new Color(1f, 1f, 1f);
            s_btn.active.textColor = new Color(1f, 1f, 1f);
        }

        /// <summary>九宫格样式：border = radius + 1（= 纹理实心直边宽度，与 HubUi v2.9.0 同构）。</summary>
        private static GUIStyle RoundStyle(Texture2D tex, int radius)
        {
            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.border = new RectOffset(radius + 1, radius + 1, radius + 1, radius + 1);
            style.margin = new RectOffset(0, 0, 0, 0);
            style.padding = new RectOffset(0, 0, 0, 0);
            style.normal.background = tex;
            style.hover.background = tex;
            style.active.background = tex;
            style.focused.background = tex;
            style.overflow = new RectOffset(0, 0, 0, 0);
            return style;
        }

        private static readonly Texture2D[] s_ringTex = new Texture2D[32];
        private static readonly GUIStyle[] s_ringStyle = new GUIStyle[32];

        /// <summary>环形纹理：内径 wi、外径 wo，环内 alpha=0（不盖已画文字），边长 wo*2+4（同 RoundTex）。</summary>
        private static Texture2D RingTex(int wi, int wo)
        {
            int size = wo * 2 + 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = size * 0.5f;
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float dx = Mathf.Abs((float)px + 0.5f - half);
                    float dy = Mathf.Abs((float)py + 0.5f - half);
                    float out_ = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dy * dy) - (float)wi);
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - out_)));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>环样式：border = wo+1，纹理边长恒为 (wo+1)*2，九宫格零拉伸。</summary>
        private static GUIStyle RingStyle(Texture2D tex, int wo)
        {
            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.border = new RectOffset(wo + 1, wo + 1, wo + 1, wo + 1);
            style.margin = new RectOffset(0, 0, 0, 0);
            style.padding = new RectOffset(0, 0, 0, 0);
            style.overflow = new RectOffset(0, 0, 0, 0);
            style.normal.background = tex;
            style.hover.background = tex;
            style.active.background = tex;
            style.focused.background = tex;
            return style;
        }

        /// <summary>同心环取档：内径夹到 [0, wo-1]；纹理按外径缓存，每档只建一次。</summary>
        private static GUIStyle PickRingStyle(int wo, int wi)
        {
            if (wo < 1 || wo > 29) return null;
            int inner = Mathf.Clamp(wi, 0, wo - 1);
            if (s_ringTex[wo] == null)
            {
                s_ringTex[wo] = RingTex(inner, wo);
                s_ringStyle[wo] = RingStyle(s_ringTex[wo], wo);
            }
            return s_ringStyle[wo];
        }

        /// <summary>同心圆角环：外圈 wo、内圈 wi 的装饰描边，环内透明，画在文字之后也不会盖住文字。</summary>
        private static void RoundRing(Rect r, int wo, int wi, Color c)
        {
            if (r.width <= 0f || r.height <= 0f || c.a <= 0f) return;
            int outer = ClampRadius(r, wo);
            GUIStyle style = ((outer <= 0) ? null : PickRingStyle(outer, wi));
            if (style == null)
            {
                Round(r, outer, c);
                return;
            }
            var old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none, style);
            GUI.color = old;
        }

        private static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, s_white);
            GUI.color = old;
        }

        private static Texture2D s_texBtn;
        private static Texture2D s_texR4;
        private static Texture2D s_texR8;
        private static Texture2D s_texR13;
        private static GUIStyle s_box4;
        private static GUIStyle s_box8;
        private static GUIStyle s_box13;

        /// <summary>圆角贴图：四角按 GEOMETRY-CORNERS 求覆盖度，border+1 一圈为实心直边。</summary>
        private static Texture2D RoundTex(int _radius)
        {
            int size = Mathf.Max(4, _radius * 2 + 4);
            Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float r = _radius;
            float half = size * 0.5f;
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    // 右下侧原本近全透明（角区之外），这里强制置透明只为消除 GUI 纹理
                    // 尺寸/9-slice 警告；可见效果与原先近似不变，待游戏内确认。
                    if (!((float)px + 0.5f > half) && !((float)py + 0.5f > half))
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs((float)px + 0.5f - half) - (half - r));
                        float dy = Mathf.Max(0f, Mathf.Abs((float)py + 0.5f - half) - (half - r));
                        float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                        tex.SetPixel(px, py, new Color(1f, 1f, 1f, a));
                    }
                    else
                    {
                        tex.SetPixel(px, py, new Color(1f, 1f, 1f, 0f));
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>圆角按钮：只按鼠标左键命中判定，不走原生按钮的键盘/焦点语义。</summary>
        private static bool RoundButton(Rect r, string text, Color bg)
        {
            return RoundButton(r, text, bg, 8);
        }

        /// <summary>圆角按钮：radius 由调用方给（× 用 6，与 26×26 的比例更贴），ClampRadius 会自动降档。</summary>
        private static bool RoundButton(Rect r, string text, Color bg, int radius)
        {
            Event e = Event.current;
            bool hot = (e != null) && r.Contains(e.mousePosition);
            bool down = hot && (e != null) && e.type == EventType.MouseDown && e.button == 0;
            Color fill = bg;
            if (down) fill = new Color(bg.r * 0.8f, bg.g * 0.8f, bg.b * 0.8f, bg.a);
            else if (hot) fill = new Color(bg.r * 1.12f, bg.g * 1.12f, bg.b * 1.12f, bg.a);
            // 九宫格：原 GUI.DrawTexture(StretchToFill) 会把整幅圆角纹理拉成椭圆。
            Round(r, radius, fill);
            // s_btn 已无 background，GUI.Label 不碰 GUI.color；这里仍显式给定并还原，
            // 保证后续绘制不被本控件留下的 tint 污染。
            Color oldLabel = GUI.color;
            GUI.color = Color.white;
            GUI.Label(r, text, s_btn);
            GUI.color = oldLabel;
            if (down)
            {
                e.Use();
                return true;
            }
            return false;
        }

        private static void Box(Rect r, Color bg, Color border)
        {
            Box(r, 13, bg, border);
        }

        /// <summary>九宫格圆角底 + 1px 圆角描边（描边靠外层圆角底，四角同心内缩）。</summary>
        private static void Box(Rect r, int radius, Color bg, Color border)
        {
            int outer = ClampRadius(r, radius);
            // 同心环：外圈为边框、环内为填充，两层半径同夹紧、同椭圆，文字后画也不被盖住。
            RoundRing(r, outer, Mathf.Max(0, outer - 1), border);
            if (bg.a > 0f)
            {
                Rect r2 = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
                Round(r2, ClampRadius(r2, Mathf.Max(0, outer - 1)), bg);
            }
        }

        /// <summary>九宫格半径夹紧：2*radius+2 ≤ min(w,h) 才放得下（对齐 HubUi v2.9.0 ClampRadius）。</summary>
        private static int ClampRadius(Rect r, int radius)
        {
            if (r.width <= 0f || r.height <= 0f)
            {
                return 0;
            }
            int cap = Mathf.FloorToInt((Mathf.Min(r.width, r.height) - 2f) * 0.5f);
            return Mathf.Clamp(radius, 0, Mathf.Max(0, cap));
        }

        /// <summary>按夹紧后半径与矩形尺寸取档（4/8/13），尺寸不够则降档。</summary>
        private static GUIStyle PickRoundStyle(Rect r, int effectiveRadius)
        {
            if (effectiveRadius >= 13 && Mathf.Min(r.width, r.height) >= 30f)
            {
                return s_box13;
            }
            if (effectiveRadius >= 8 && Mathf.Min(r.width, r.height) >= 20f)
            {
                return s_box8;
            }
            if (Mathf.Min(r.width, r.height) >= 10f)
            {
                return s_box4;
            }
            return null;
        }

        /// <summary>九宫格圆角填充：走 GUI.Box + GUIStyle.border，四角保持纹理原始像素。</summary>
        private static void Round(Rect r, int radius, Color c)
        {
            if (r.width <= 0f || r.height <= 0f)
            {
                return;
            }
            int effectiveRadius = ClampRadius(r, radius);
            GUIStyle style = ((effectiveRadius <= 0) ? null : PickRoundStyle(r, effectiveRadius));
            if (style == null)
            {
                Fill(r, c);
                return;
            }
            var old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none, style);
            GUI.color = old;
        }

        // ===== v1.2.5：改走引擎/UL 原生提示条 =====

        /// <summary>
        /// 把一行文本交给引擎原生提示条（window "toolTipPopups" / XUiC_PopupToolTip，
        /// anchor CenterBottom、自动淡出）。
        /// 判空：必须能转成 EntityPlayerLocal；服务端 / 未进世界时安全跳过，只 INFO 一次。
        /// </summary>
        private static void Tip(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            EntityPlayerLocal local = null;
            try
            {
                World w = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                local = (w != null) ? (w.GetPrimaryPlayer() as EntityPlayerLocal) : null;
            }
            catch { local = null; }
            if (local == null)
            {
                if (SnLog.Once("tip-no-local"))
                    SnLog.Info("提示条跳过：没有本地玩家（服务端/未进世界）：" + line);
                return;
            }
            try
            {
                // GameManager.ShowTooltip(EntityPlayerLocal _player, string _text,
                //     bool _showImmediately = false, bool _pinTooltip = false, float _timeout = 0f)
                // _showImmediately 必须传 false：传 true 会走 immediateTip 分支（L412207-412211）**直接顶掉**当前那条，
                // 多行只会剩最后一行可见；false 才是入队（L412177-412180）、由 Update 逐条出队（L412100）。
                GameManager.ShowTooltip(local, line, false, false, TipTimeout);
            }
            catch (Exception e)
            {
                if (SnLog.Once("tip-err")) SnLog.Warn("提示条输出失败（后续不再刷屏）：" + e.Message);
            }
        }

        /// <summary>
        /// 一整块提示：逐行交给原生提示条（引擎是队列语义，会一条接一条依次出现，不叠在同一屏）。
        /// 相同整块文案 TipDedupe 秒内不重复（连点同一个动作不刷屏）。
        /// </summary>
        private static void ShowTipBlock(List<string> lines)
        {
            if (lines == null || lines.Count == 0) return;
            try
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < lines.Count; i++)
                {
                    if (string.IsNullOrEmpty(lines[i])) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(lines[i]);
                }
                string key = sb.ToString();
                if (key.Length == 0) return;

                double now = Time.unscaledTimeAsDouble;
                if (s_tipKey != null && string.Equals(s_tipKey, key, StringComparison.Ordinal)
                    && now - s_tipAt < TipDedupe) return;

                s_tipKey = key;
                s_tipAt = now;
                for (int i = 0; i < lines.Count; i++) Tip(lines[i]);
                SnLog.Info("提示条已输出 " + lines.Count + " 行：" + key.Replace("\n", " / "));
            }
            catch (Exception e)
            {
                if (SnLog.Once("tip-block-err")) SnLog.Warn("提示输出异常：" + e.Message);
            }
        }

        // ----- 文案构造 -----

        /// <summary>类目名一律取 SnTagDef.Display（自带本地化回退），不自己拼中文。</summary>
        private static string CatName(string tagId)
        {
            if (string.IsNullOrEmpty(tagId)) return null;
            SnTagDef d = TagCatalog.Find(tagId);
            return d != null ? d.Display : tagId;
        }

        /// <summary>「剩 N 件未存入：…」的原因措辞（只写件数最大的那一种）。</summary>
        private static string LeftText(DumpResult r)
        {
            // 领地里连一只贴了标签的箱子都没有：比点名某个类目更准确的说法。
            if (r.LeftReason == "no_valid_tagged_chest")
                return "挂签箱身份已失效，请重新贴标签";
            if (r.TaggedChests <= 0) return "领地里没有贴标签的箱子";
            string cat = CatName(r.LeftTag);
            return StorageRouteLogic.LeftMessage(r.LeftReason, cat);
        }

        /// <summary>
        /// 取出成功的提示（一次只取一种物品，保留物品名）。走原生提示条。
        /// v1.3.6：新增 chests 参数（缺省 0 = 旧行为）。跨箱凑数取出在循环结束后只调**一次**本方法，
        /// 跨了多个箱就点明箱数，避免十几条提示排队刷屏。
        /// </summary>
        internal static void ToastWithdraw(string itemName, int moved, bool partial, int chests = 0)
        {
            if (moved <= 0) return;                                    // 没真取到东西就不弹
            var one = new List<string>(1);
            if (chests > 1) one.Add("已取出 " + moved + " 件 " + itemName + "（来自 " + chests + " 个箱）");
            else one.Add((partial ? "已取出 " : "已整槽取出 ") + moved + " 件 " + itemName);
            ShowTipBlock(one);
        }

        /// <summary>
        /// 倾倒/分类结果的提示块。
        /// v1.2.6：分类完成只发**一条**（原生提示条是队列 + 每条固定 5 秒，多行会拖到十几秒）：
        ///   已存入 67 件：饮料37 / 食物16 / 资源14（另 12 件未存入：领地内没有「杂项」箱）
        /// v1.2.20：不再有「无标签箱」那一项 —— 倾倒已改为严格按标签路由，
        ///   无法分类的物品只进杂项签箱；没有杂项箱或杂项箱满就留在背包并进「未存入」括号。
        /// </summary>
        internal static void ToastForDump(DumpResult r, string onlyTag)
        {
            if (r == null) return;
            if (r.Throttled) return;                                  // 节流中：不弹（连点防刷屏）
            List<string> lines = BuildDumpLines(r, onlyTag);
            if (lines == null || lines.Count == 0) return;
            ShowTipBlock(lines);                                      // v1.2.5：逐行进原生提示条
        }

        /// <summary>
        /// 纯文本构造（不碰 Unity/GUI，便于离线直接调出来核对文案）。v1.2.6 起**恒返回只含 1 条**的列表，
        /// 这样 ShowTipBlock 与所有调用方零改动。返回 null = 不该弹（异常由调用方处理）。
        ///
        /// 目标格式：已存入 67 件：饮料37 / 食物16 / 资源14（另 12 件未存入：领地内没有「杂项」箱）
        ///   · 类目按件数降序；最多 TipCatCap 个，超出追加「 …等N类」
        ///   · 未存入 >0 用全角括号挂在行尾
        ///   · 整行超过 TipMaxChars 就减少类目数重算，最低保 2 个类目（之后不再缩）
        /// 总件数 = 各类之和（v1.2.20 起不再有「无标签箱」类目）。
        /// </summary>
        internal static List<string> BuildDumpLines(DumpResult r, string onlyTag)
        {
            if (r == null) return null;
            if (r.NoClaim) return One("没有土地征用块，仓库网络不可用");
            if (r.OutOfZone) return One("你不在自己的领地内，无法分类");
            if (!string.IsNullOrEmpty(r.Error)) return null;           // 异常只进日志，不打扰玩家

            var cats = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in r.ByTag)
                if (kv.Value > 0) cats.Add(kv);
            cats.Sort(delegate (KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });

            int total = 0;                                           // v1.2.20：已存入总数 = 各类之和
            for (int i = 0; i < cats.Count; i++) total += cats[i].Value;

            // v1.2.19（Bug5）：货币不进箱、全量倾倒时自动存银行。先单独构造银行那一行。
            string bankLine = BuildBankLine(r);

            if (cats.Count == 0 && r.Left <= 0)
            {
                // 背包里没有可入箱的物品：若货币确实被存进银行（或银行缺席而货币留包），
                // 就报银行那一行，而不是干巴巴说"没有可存入的物品"。
                if (!string.IsNullOrEmpty(bankLine)) return One(bankLine);
                return One("背包里没有可存入的物品");
            }

            string tail = (r.Left > 0) ? ("（另 " + r.Left + " 件未存入：" + LeftText(r) + "）") : "";
            int show = Math.Min(cats.Count, TipCatCap);
            string line = ComposeTipLine(r, cats, show, total, tail);
            while (line.Length > TipMaxChars && show > 2)
            {
                show--;
                line = ComposeTipLine(r, cats, show, total, tail);
            }

            var result = new List<string>(2);
            result.Add(line);
            if (!string.IsNullOrEmpty(bankLine)) result.Add(bankLine);
            return result;
        }

        /// <summary>
        /// v1.2.19（Bug5）：倾倒联动银行的那一行提示。
        ///   存成功   → 「公爵币 +1,234 已存入银行（余额 5,678）」
        ///   银行缺席 → 「公爵币 1,234 枚保留在背包（未启用银行）」
        /// 局部倾倒 / 无货币 / 不该提示时返回空串。
        /// </summary>
        private static string BuildBankLine(DumpResult r)
        {
            if (r == null) return "";
            try
            {
                string coinName = CoinDisplayName();
                if (r.Banked > 0L)
                {
                    long bal = -1L;
                    try
                    {
                        EntityPlayerLocal p = GameManager.Instance != null && GameManager.Instance.World != null
                            ? GameManager.Instance.World.GetPrimaryPlayer() : null;
                        if (p != null) bal = BankBridge.GetBalance(p.entityId);
                    }
                    catch { bal = -1L; }
                    return bal >= 0L
                        ? coinName + " +" + r.Banked.ToString("N0") + " 已存入银行（余额 " + bal.ToString("N0") + "）"
                        : coinName + " +" + r.Banked.ToString("N0") + " 已存入银行";
                }
                if (r.BankUnavailable && r.CoinLeft > 0L)
                {
                    return coinName + " " + r.CoinLeft.ToString("N0") + " 枚保留在背包（银行未启用，未丢失）";
                }
            }
            catch { }
            return "";
        }

        /// <summary>货币显示名：优先物品本地化名称，取不到退回「公爵币」。</summary>
        private static string CoinDisplayName()
        {
            try
            {
                int t = BankBridge.CoinType;
                if (t >= 0)
                {
                    ItemClass ic = ItemClass.GetForId(t);
                    if (ic != null)
                    {
                        string n = ic.GetLocalizedItemName();
                        if (!string.IsNullOrEmpty(n)) return n;
                    }
                }
            }
            catch { }
            return "公爵币";
        }

        private static List<string> One(string s)
        {
            var one = new List<string>(1);
            one.Add(s);
            return one;
        }

        /// <summary>拼那一整行（不含换行；调用方只发这一条）。</summary>
        private static string ComposeTipLine(DumpResult r, List<KeyValuePair<string, int>> cats,
            int show, int total, string tail)
        {
            var sb = new System.Text.StringBuilder(64);
            sb.Append(total > 0 ? "已存入 " : "本次未存入，").Append(total > 0 ? total.ToString() + " 件：" : "");
            for (int i = 0; i < show; i++)
            {
                if (i > 0) sb.Append(" / ");
                sb.Append(CatName(cats[i].Key)).Append(cats[i].Value);
            }
            if (cats.Count > show) sb.Append(" …等").Append(cats.Count - show).Append("类");
            sb.Append(tail);
            return sb.ToString();
        }

        // draw

        internal static void Draw()
        {
            EnsureAssets();
            try
            {
                if (s_tagOpen) DrawTagDrop();
            }
            catch (Exception e)
            {
                SnLog.Err("UI 绘制异常: " + e);
            }
        }

        private static void DrawResizeGrip(ref Rect rect)
        {
            var grip = new Rect(rect.x + rect.width - 16f, rect.y + rect.height - 16f, 14f, 14f);
            Fill(grip, new Color(0.5f, 0.42f, 0.2f, 0.6f));
        }

        // v1.0.5 下拉式标签面板

        // 面板几何与字号统一按「1080p 基准 × 屏幕高比」缩放。
        // 高分屏下 IMGUI 不跟游戏 UI 一起放大，写死 px 会把字号缩到看不清。
        private static float s_scale = 1f;
        private static float s_appliedScale = -1f;
        private static float DropW = 210f;
        private static float DropRowH = 22f;
        private static float DropTitleH = 26f;

        private static float S(float v) { return v * s_scale; }
        private static Rect s_dropRect;

        /// <summary>
        /// 把下拉面板摆到战利品窗「网络」按钮的正下方。
        /// 拿不到按钮屏幕坐标时退化为屏幕中上方固定位置 —— 宁可位置不完美，也不要画到屏幕外。
        /// </summary>
        private static void LayoutDrop()
        {
            int rows = TagCatalog.All.Length + 1;      // +1 = 首项「禁用」（清除挂签）
            float h = DropTitleH + DropRowH * rows + 8f;
            float x, y, bsx, bsy;
            if (TryGetButtonScreen(out bsx, out bsy))
            {
                x = bsx - DropW * 0.5f;
                y = bsy + 6f;
            }
            else
            {
                x = (Screen.width - DropW) * 0.5f;
                y = Screen.height * 0.32f;
            }
            x = Mathf.Clamp(x, 4f, Mathf.Max(4f, Screen.width - DropW - 4f));
            y = Mathf.Clamp(y, 4f, Mathf.Max(4f, Screen.height - h - 4f));
            s_dropRect = new Rect(x, y, DropW, h);
        }

        /// <summary>取按钮在屏幕上的像素坐标（换成 IMGUI 的「顶原点」）。失败返回 false。</summary>
        private static bool TryGetButtonScreen(out float sx, out float sy)
        {
            sx = 0f; sy = 0f;
            try
            {
                if (s_tagBtn == null || s_tagBtn.ViewComponent == null) return false;
                Transform tr = s_tagBtn.ViewComponent.UiTransform;
                if (tr == null) return false;
                Camera cam = UICamera.currentCamera;
                if (cam == null) return false;
                Vector3 sp = cam.WorldToScreenPoint(tr.position);
                if (sp.z < 0f) return false;                 // 在相机背后
                sx = sp.x;
                sy = Screen.height - sp.y;                   // 屏幕底原点 → IMGUI 顶原点
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 下拉面板：标题行「选择标签」+ X；每行 = 色块 + 标签名；当前项整行高亮 + 行尾 ✓；
        /// 首项「禁用」= 清除挂签。点选用本地权威路径立即生效并收起。
        /// </summary>
        private static void DrawTagDrop()
        {
            Rect r = s_dropRect;
            Event e = Event.current;

            // 点面板外 = 收起。放在所有控件之前判，面板内的点击不会误触这里
            // （面板内坐标一定落在 r 里面，直接跳过）。
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && !r.Contains(e.mousePosition))
            {
                CloseTagPicker();
                return;
            }

            // 面板圆角 13：方角直边改为九宫格圆角底 + 圆角描边
            Box(r, 13, new Color(0.07f, 0.08f, 0.10f, 0.98f), new Color(0.45f, 0.38f, 0.18f, 0.95f));

            // —— 标题行 ——
            GUI.Label(new Rect(r.x + S(8f), r.y + S(4f), r.width - S(40f), S(24f)),
                SnText.Get("storagenet_tag_title", "选择标签"), s_title);
            if (RoundButton(new Rect(r.x + r.width - S(30f), r.y + S(4f), S(26f), S(26f)), "×", s_btnBase, 6))
            {
                CloseTagPicker();
                return;
            }
            Fill(new Rect(r.x + 2f, r.y + DropTitleH - 3f, r.width - 4f, 1f), new Color(1f, 1f, 1f, 0.14f));

            SnTagDef curDef = TagCatalog.Find(s_tagCurrent);
            Vector2 mp = (e != null) ? e.mousePosition : new Vector2(-1f, -1f);

            float y = r.y + DropTitleH;
            for (int i = -1; i < TagCatalog.All.Length; i++)
            {
                SnTagDef d = (i < 0) ? null : TagCatalog.All[i];
                bool sel = (d == null) ? (curDef == null) : (curDef != null && curDef.Id == d.Id);
                var row = new Rect(r.x + 2f, y, r.width - 4f, DropRowH);

                // 行圆角 8（高度 32*scale，ClampRadius 会自动降档）
                if (sel) Round(row, 8, new Color(0.30f, 0.52f, 0.78f, 0.55f));
                else if (row.Contains(mp)) Round(row, 8, new Color(1f, 1f, 1f, 0.10f));

                // 色块：与准星提示共用 TagColorTable，不另起一套颜色
                Color32 c = TagColorTable.Of(d != null ? d.Id : null);
                float sw = S(18f);
                // 色块圆角 4（18*scale，夹紧后多为 4 档）
                Round(new Rect(row.x + S(6f), row.y + (DropRowH - sw) * 0.5f, sw, sw), 4, c);

                GUI.Label(new Rect(row.x + S(30f), row.y, row.width - S(58f), DropRowH),
                    (d == null) ? SnText.Get("storagenet_tag_disable", "禁用") : d.Display, s_label);

                if (sel)
                    GUI.Label(new Rect(row.x + row.width - S(26f), row.y, S(24f), DropRowH),
                        SnText.Get("storagenet_tag_check", "✓"), s_label);

                // 行点击：i = -1 表示「禁用」即清除挂签
                if (e != null && e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition))
                {
                    e.Use();
                    ApplyTagNow(i);
                    return;
                }
                y += DropRowH;
            }
        }

        /// <summary>
        /// 标题栏手动拖动。GUI.DragWindow(Rect) 只在 GUI.Window 的回调里有效，
        /// 本弹窗是裸 OnGUI 画的，直接调它是空操作（所以旧版「可拖动标题栏」其实拖不动）。
        /// 这里自己算：按下记偏移 → 拖动跟手 → 松手结束。
        /// </summary>
        private static void HandleTitleDrag(Rect titleBar)
        {
            Event e = Event.current;
            if (e == null) return;
            if (e.type == EventType.MouseDown && e.button == 0 && titleBar.Contains(e.mousePosition))
            {
                s_dragTitle = true;
                s_dragOffset = e.mousePosition - new Vector2(s_tagRect.x, s_tagRect.y);
                e.Use();
            }
            else if (s_dragTitle && e.type == EventType.MouseDrag)
            {
                s_tagRect.x = e.mousePosition.x - s_dragOffset.x;
                s_tagRect.y = e.mousePosition.y - s_dragOffset.y;
                ClampTagRect();
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                s_dragTitle = false;
            }
        }

        /// <summary>把弹窗夹在屏幕内，避免拖出边界找不回来。</summary>
        private static void ClampTagRect()
        {
            s_tagRect.x = Mathf.Clamp(s_tagRect.x, 0f, Mathf.Max(0f, Screen.width - s_tagRect.width));
            s_tagRect.y = Mathf.Clamp(s_tagRect.y, 0f, Mathf.Max(0f, Screen.height - s_tagRect.height));
        }

        /// <summary>
        /// 挂签 / 清签的唯一入口（纯客户端，全本地执行）。
        ///
        /// 直接复用 AssignService.Apply 做校验（目标是不是储物箱 / 是不是玩家存储箱 /
        /// 是否被队友锁住），校验通过就写进本地 ChestTagRegistry —— 它内部会立刻把
        /// &lt;存档目录&gt;\storage_net_chesttags.xml 落盘。不发网络包、不等回执，
        /// 写完就地刷新弹窗与战利品窗按钮，然后关窗。
        /// </summary>
        private static void ApplyTagNow(int tagIndex)
        {
            int code;
            try
            {
                World w = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                EntityPlayer p = (w != null) ? w.GetPrimaryPlayer() : null;
                code = AssignService.Apply(w, p, s_tagPos, tagIndex);
            }
            catch (Exception e)
            {
                SnLog.Err("本地挂签异常: " + e.Message);
                Status(SnText.Get("storagenet_error", "操作失败"));
                return;
            }

            if (code != AssignService.Ok)
            {
                // 校验没过（不是储物箱 / 不是玩家箱 / 被锁）——留在弹窗里显示原因，不关窗。
                Status(AssignErrText(code));
                return;
            }

            SnTagDef def = (tagIndex >= 0) ? TagCatalog.At(tagIndex) : null;
            s_tagCurrent = (def != null) ? def.Id : null;
            Status(def != null
                ? SnText.Get("storagenet_tag_set", "标签已设置") + "：" + def.Display
                : SnText.Get("storagenet_tag_cleared", "标签已清除"));
            RefreshTagButtonFor(s_tagCurrent);
            CrosshairTagHud.Invalidate();   // 准星提示那边强制重算一次，不必等下一次换目标
            CloseTagPicker();
        }

        // data

        internal static void Status(string msg)
        {
            s_status = msg ?? "";
            s_statusTime = Time.unscaledTime;
        }

        private static string StatusText()
        {
            if (string.IsNullOrEmpty(s_status)) return "";
            if (Time.unscaledTime - s_statusTime > 4f) return "";
            return s_status;
        }


        private static string AssignErrText(int code)
        {
            if (code == AssignService.ErrNoChest) return SnText.Get("storagenet_err_not_chest", "目标不是储物箱");
            if (code == AssignService.ErrNotStorage) return SnText.Get("storagenet_err_not_storage", "不是玩家存储箱");
            if (code == AssignService.ErrLocked) return SnText.Get("storagenet_locked", "已锁定");
            if (code == AssignService.ErrBadTag) return SnText.Get("storagenet_err_bad_tag", "标签无效");
            return SnText.Get("storagenet_error", "操作失败");
        }

        private static string TagIdByDisplay(string display)
        {
            for (int i = 0; i < TagCatalog.All.Length; i++)
            {
                if (TagCatalog.All[i].Display == display) return TagCatalog.All[i].Id;
            }
            return display;
        }
    }

    /// <summary>给别处（热键、XUi 按钮）用的薄壳，避免它们直接碰 UI 内部状态。</summary>
    internal static class StorageNetShell
    {

        internal static void RequestDump()
        {
            if (!SnCfg.Loaded) return;
            if (!SnLocal.Ready)
            {
                SnLog.Info("倾倒跳过：世界或玩家尚未就绪");
                return;
            }
            try
            {
                DumpResult r = DumpService.Dump(SnLocal.World(), SnLocal.Player(), null);
                if (r != null)
                {
                    if (r.Throttled) SnLog.Info("倾倒：节流中，已忽略");
                    else if (r.NoClaim) SnLog.Info("倾倒：未找到土地征用块");
                    else if (r.OutOfZone) SnLog.Info("倾倒：玩家不在自己的领地内");
                    else if (!string.IsNullOrEmpty(r.Error)) SnLog.Err("倾倒失败：" + r.Error);
                }
            }
            catch (Exception e)
            {
                SnLog.Err("倾倒异常：" + e);
            }
        }

        internal static void OpenTagPicker(Vector3i pos)
        {
            if (!SnCfg.Loaded) return;
            StorageNetUi.OpenTagPicker(pos);
        }

        internal static void CloseWindows()
        {
            StorageNetUi.CloseAll();
        }
    }

    /// <summary>
    /// v1.0.5：下拉面板打开时，ESC 只收面板，**不关箱子窗口**。
    ///
    /// 游戏 ESC 的实际链路（反编译 Assembly-CSharp）：`PlayerMoveController` 注册
    /// `NGuiAction("Menu")` → 点击委托里 `windowManager.CloseAllOpenWindows()`，
    /// 有窗口开着就关掉、否则才打开暂停菜单。所以拦这个方法就等于拦了 ESC 的关窗行为。
    ///
    /// 语义：面板开着 → 收回面板并返回 false（原方法不执行，箱子窗留着）；
    /// 面板没开 → 返回 true，游戏行为与不用本模组时完全一致。
    /// </summary>
    // v1.1.5 修复：目标方法签名错了。
    // 反编译实证（_decomp\full\GUIWindowManager.cs）：
    //   L329  public bool CloseAllOpenWindows(GUIWindow _exceptThis = null, bool _fromEsc = false)
    //   L353  public bool CloseAllOpenWindows(string _windowName)
    // 根本没有无参重载 —— 之前的 new Type[0] 匹配不到任何方法，
    // 日志表现为 "Undefined target method for patch method ... Patch_SwallowEscOnDrop::Prefix()"、
    // 补丁 2/3 失败。ESC 的实际调用点是 L215 `CloseAllOpenWindows(null, _fromEsc: true)`，
    // 所以这里改 patch 双参数重载，并且只在 _fromEsc == true 时才考虑吞掉，
    // 避免误伤「关窗但不该拦」的其它调用（比如打开别的窗口时顺带关窗）。
    [HarmonyPatch(typeof(GUIWindowManager), "CloseAllOpenWindows", new Type[] { typeof(GUIWindow), typeof(bool) })]
    internal static class Patch_SwallowEscOnDrop
    {
        private static bool Prefix(GUIWindow _exceptThis, bool _fromEsc)
        {
            try
            {
                if (!_fromEsc) return true;                        // 非 ESC 触发：原样放行
                return !StorageNetUi.CloseTagPickerIfOpen();       // ESC + 面板开着：只收面板
            }
            catch { return true; }
        }
    }

    /// <summary>
    /// v1.1.15：**照搬参照模组 Smart Network 的注入路径**。
    ///
    /// 它的做法（反编译 `XUiC_ContainerStdControls_Init_Patch` 实证）：
    ///   [HarmonyPatch(typeof(XUiC_ContainerStandardControls), "Init")]
    ///   Postfix(__instance) {
    ///       parent = __instance.Parent;
    ///       btn = parent.GetChildById("btnSmartNetworkCategory");
    ///       if (btn == null) return;
    ///       btn.OnPress -= NetworkButton_OnPress;
    ///       btn.OnPress += NetworkButton_OnPress;
    ///   }
    ///
    /// UL 的窗口结构正好支持这条路径（`Mods\UndeadLegacy\Config\XUi\windows.xml`）：
    ///   windowLooting
    ///     └ rect[@name='content']
    ///         ├ grid[controller=ContainerStandardControls]   ← __instance 就是这个 grid
    ///         └ button[id=btnSnNetTag]                        ← 本模组注入的按钮，同级
    /// 所以 __instance.Parent 就是 content，GetChildById 能直接找到按钮。
    ///
    /// 本模组此前只在 `XUiC_LootWindow.SetTileEntityChest` 的 Postfix 里绑事件，
    /// 而 `ContainerStandardControls.OnOpen` 一类的窗口流转可能会重置子控件的事件订阅
    /// —— 这解释了「按钮对象找得到、日志也打了『已绑定』，但点击毫无反应」。
    /// 现在在**控件初始化**这个更早、更稳定的时机再绑一次（`-=` 再 `+=` 幂等）。
    /// </summary>
    [HarmonyPatch(typeof(XUiC_ContainerStandardControls), "Init")]
    internal static class Patch_ContainerControlsInit
    {
        private static void Postfix(XUiC_ContainerStandardControls __instance)
        {
            try
            {
                XUiController parent = (__instance != null) ? __instance.Parent : null;
                if (parent == null)
                {
                    SnLog.Warn("ContainerStandardControls.Init：parent 为空，跳过绑定");
                    return;
                }

                XUiController btn = parent.GetChildById("btnSnNetTag");
                if (btn == null)
                {
                    SnLog.Warn("ContainerStandardControls.Init：parent 里找不到 btnSnNetTag"
                        + "（windows.xml 补丁可能没生效，或 XmlCache 未清）");
                    return;
                }

                // v1.1.33：可见性交给统一闸门（SetTileEntityChest 每次开箱也会再设一遍）。
                // Init 可能首次构建控件、晚于那次 Postfix，所以这里按当前宿主同步一次，
                // 避免工作站窗口首次打开时按钮闪出来。
                try
                {
                    // v1.2.14：改从**窗口上下文**判定（商人/载具/工作台/POI 箱一律不是 → 按钮完全不可见）
                    // v1.2.17：统一走 SetNetworkButtonVisible —— 上一版这里只设 button、漏了旁排 label
                    StorageNetUi.SetNetworkButtonVisible(btn, StorageNetUi.IsOpenContainerNetworkChest(__instance));
                }
                catch { }

                btn.OnPress -= StorageNetUi.OnTagButtonPressed;
                btn.OnPress += StorageNetUi.OnTagButtonPressed;
                btn.OnRightPress -= StorageNetUi.OnTagButtonRightPressed;
                btn.OnRightPress += StorageNetUi.OnTagButtonRightPressed;

                SnLog.Info("按钮事件已在 ContainerStandardControls.Init 上绑定（parent="
                    + parent.GetType().Name + "）");
            }
            catch (Exception e)
            {
                SnLog.Err("ContainerStandardControls.Init 绑定失败：" + e);
            }
        }
    }

    /// <summary>
    /// v1.1.33：容器窗 OnOpen 时再按统一闸门收一次按钮显隐。
    /// 参照 SmartNetwork 的 ContainerStandardControls_OnOpen_VisibilityPatch —— UL 的窗口流转
    /// 可能在 OnOpen 把控件可见性重置回 XML 默认（visible），不在这一步收口，工作站窗口
    /// 仍会短暂/持续露出「网络」按钮。SetTileEntityChest 先于 Open 执行，此刻 s_lootTe 已是新宿主。
    /// </summary>
    [HarmonyPatch(typeof(XUiC_ContainerStandardControls), "OnOpen")]
    internal static class Patch_ContainerControlsOpen
    {
        private static void Postfix(XUiC_ContainerStandardControls __instance)
        {
            try
            {
                XUiController parent = (__instance != null) ? __instance.Parent : null;
                XUiController btn = (parent != null) ? parent.GetChildById("btnSnNetTag") : null;
                // v1.2.14：同样从窗口上下文判定（每次打开容器都重算，不用上次的缓存）
                // v1.2.17：这一处原来只设 button，旁排 label（「网络：未挂签」）没跟着收 ——
                // 引擎 OnOpen 递归又把它强行点亮，于是商人/载具/工作台窗口会露出一行孤零零的文字。
                bool vis = StorageNetUi.IsOpenContainerNetworkChest(__instance);
                StorageNetUi.SetNetworkButtonVisible(btn, vis);
                // 工作台/载具窗口误开分类面板时一并关掉
                if (!vis) StorageNetUi.CloseTagPickerIfOpen();
            }
            catch { }
        }
    }
}
