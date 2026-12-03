//  控制中心（Hub）v1.1.3
//  作者：Xinyu莘禹
//  归属：ZZ_界面优化_ULAdapt 整合包
//
//  【v1.1.3 —— 按住 Alt+O 仍会弹出「任务」界面】
//   用户报「ALT+TAB 不弹背包、ALT+M 不弹地图，但 ALT+O 会弹出 O 的画面」。
//   查证（反编译）：界面热键不走 KeyCode 直读，也不走 PlayerMoveController.Update，
//   而是 PlayerActionsPermanent.CreateDefaultKeyboardBindings()（:160342）里
//     Quests.AddDefaultBinding(Key.O);  ← 这就是 O（:160352）
//     Inventory=Tab(:160350) Skills=N(:160351) Challenges=Y(:160353)
//     Character=B(:160354) Map=M(:160355) Creative=U(:160356) Scoreboard=I(:160357)
//   这些动作被包成 NGuiAction 放进 globalActions，由 NGUI.Update 无窗口分支
//   遍历 GetHotkey().WasPressed → nGuiAction2.OnClick()（:487084-487097）触发。
//   ⇒ 与 PlayerMoveController.Update 是两条独立通路，跳过 Update 拦不住。
//   修法：新增 Patch_Hub_FreezeNGuiAction，patch 基类 NGuiAction.OnClick()（:494302），
//         面板打开或 Alt 按住时直接 return false，一网打尽所有界面热键与界面按钮误触。
////  【v1.1.2 —— 面板「热键」页签显示的清除尸体热键是错的】
//   用户报「按住 Alt+O 还是会直接输出 O」。查下来：面板硬编码写着「清除尸体 Alt+O」，
//   而 2_CorpseCleanup.cfg 实际配置是「清除热键=Alt+F12」（日志凭证：
//   `[CorpseCleanup] 热键已就绪：主键=F12 + Alt（配置值 "Alt+F12"）`）。
//   ⇒ 用户按 Alt+O 永远没有对应动作，看起来就像「O 被谁吃掉了」。
//   修法：① 2_CorpseCleanup.cfg 改成 清除热键=Alt+O（与文档/README 一致）；
//         ② HotkeyScanner 的硬编码表删掉「清除尸体」条目 —— 有 cfg 项的热键一律
//            交给 Scan() 从文件读，杜绝代码值与配置值再次分叉。
////  【v1.1.1 —— 面板打开时鼠标点击仍会触发攻击】
//   用户报：面板打开后点鼠标还是会挥武器/开枪。原因：v1.0.2/v1.1.0 只拦了
//   EntityPlayerLocal.MoveByInput（移动与视角），而攻击完全走另一条路——
//   PlayerMoveController.Update()（:499873）。
//   修法（三层，全部是"拦截"，不模拟任何输入）：
//     ① Harmony Prefix 跳过 PlayerMoveController.Update()：主/副攻击（:500506/:500507）、
//        跳跃（:500131/:500377）、蹲、交互（:500767）、换弹（:501006）、切枪（:501041）、
//        滚轮换格（:499939）、镜头切换（:499961）全部停止 —— 这是玩家输入的唯一处理入口。
//     ② 每帧调用官方 EntityPlayerLocal.ClearMovementInputs()（:139061）：同时清
//        movementInput 与 vp_FPController.Player 的 InputMoveVector / InputSmoothLook。
//        （之前只清 m_MoveVector/m_SmoothLook 是清下游镜像，压不住残留滑行。）
//     ③ 兜底把 PlayerMoveController.bAllowPlayerInput（:498518）置 false，关闭面板时还原。
//   另外 AltGuard.Block 增加"面板打开即屏蔽"，vp_Input.GetButton* 与 XUi.OnUpdateInput
//   在面板期间也一并失效，防止点击穿透到游戏 HUD 或 XUi 按钮。
//
//  【v1.1.1 追加 —— 按住 Alt 期间任何按键都不许落到游戏】
//   用户报：Alt+O 会触发"O"键本身而不是组合键 —— 因为 AltGuard 只拦了 vp_Input 与 XUi，
//   游戏里仍有大量 Input.GetKeyDown 直读。现在把两个冻结 Prefix 的条件统一成
//   AltGuard.Block（面板打开 或 Alt 独占按住），按住 Alt 时 PlayerMoveController.Update
//   与 MoveByInput 都被跳过 ⇒ 攻击/跳/蹲/交互/换弹/切枪/滚轮/移动/视角全部静止。
//   本包自己的热键（Alt+O 清除尸体、Alt+K 面板）仍用 Input 直读，不受影响。
//
//  【v1.1.0 —— 性能页签：原 ULPerfTuner 插件整体并入本面板】
//   本整合包内所有 UI 与参数调节现在只从 Alt+K 这一个面板走：
//     · 页签「性能」= 原 ULPerfTuner 的主要内容（帧率预设、帧率条位置、
//       逐项画质旋钮、恢复原始、解除限帧、持续保持）。
//     · 帧率叠加条改由本面板渲染（常驻 HUD，面板关着也显示），位置/偏移存 2_Hub.cfg。
//     · 原插件用的 LeftAlt+P（面板）与 LeftAlt+O（帧率叠加）热键取消 —— 后者本来就和
//       本包「尸体速清」的 Alt+O 撞车。
//     · 源码：perf\PerfCore.cs / PerfRuntime.cs / PerfOverlayLayout.cs /
//       PerfMiniMapSpan.cs（原样搬入，namespace 改 Hub.Perf）
//       + perf\PerfHost.cs（UI 与动作，替代原 BepInEx 插件主体）。
//     · 独立插件 ULPerfTuner.dll 已改名为 ULPerfTuner.dll.disabled_by_hub，不再加载。
//
//  【v1.0.2 修复 —— 打开面板时视角仍在转动】
//   根因（反编译实证，V2.6 b14）：
//     v1.0.1 的落点是 vp_FPInput（MouseCursorForced / AllowGameplayInput / m_MoveVector），
//     但该类在本版游戏里【不挂在玩家实体上】，全程序集只有 10 处引用且都在
//     vp_FPSDemoManager（主菜单演示场景）里 —— 玩家身上 FindObjectOfType<vp_FPInput>()
//     永远返回 null（日志里那句"vp_FPInput 未找到"就是它）。三条接管全部空转，
//     只剩 vp_Utility.LockCursor=false 生效，所以鼠标一动手腕视角照样转。
//   真实输入链路（Assembly-CSharp.decompiled.cs 行号为证）：
//     EntityPlayerLocal.MoveByInput()（:136803）
//       └ :136968 vp_FPController.Player.InputMoveVector.Set(...)   ← 移动
//       └ :136970 vp_FPController.Player.InputSmoothLook.Set(...)   ← 视角
//             └ EntityPlayerLocal.OnValue_InputSmoothLook 的 setter 存进 m_SmoothLook（:134488）
//                   └ vp_FPCamera.UpdateCamera :575693 `m_Yaw += Player.InputSmoothLook.Get().x`
//   新落点（三重，全部不依赖 vp_FPInput）：
//     ① Harmony Prefix on EntityPlayerLocal.MoveByInput：
//        面板打开时 movementInput.Clear() 后 return false —— 移动与视角的写入点被掐断，
//        关面板后不会因为输入积压而"炸"一下（同一个方法里就把输入清了）。
//     ② 每帧维持：vp_Utility.LockCursor 保持 false（游戏在切窗口/点回游戏时会把光标锁回去，
//        一次性设置会被覆盖），并把 m_SmoothLook / m_MoveVector 归零。
//     ③ 关闭时只还原光标锁定状态，movementInput 由游戏自己每帧重填。
//   这是所有自绘 UI 面板的硬规范，见 MEMORY.md 铁律 9。
//
//  【v1.0.1 修复】（历史，已被 v1.0.2 取代）
//   · 打开面板时自动释放系统光标 + 视角锁定 + 移动冻结；热键列表 ScrollView 修复。
//   · 热键列表的 ScrollView 视图/内容矩形分离，内容高度按真实行数计算 ——
//     行不再被裁掉；面板加宽到 900，来源列加宽；超长文本自动加省略号而不是硬切。
//   · 「共 N 项热键」统计从列表底部（会被刷新/关闭按钮压住）移到标题行右侧。
//
//  三个功能：
//   ① 热键扫描器：扫描 Mods\*.cfg 与 BepInEx\config\*.cfg 里声明的所有热键，
//      规范化成 (修饰键, 主键) 后做冲突检测，在控制中心里列表展示。
//   ② 控制中心面板：一个界面里同时管「热键」和「功能」两页，
//      顺便把本包三个自研功能的开关/关键参数也收进来。
//   ③ Alt 修饰键独占：按住 Alt 时，游戏本体的快捷键全部让位，
//      只有组合键生效（面板里可关）。
//
//  引擎依据（全部来自对 Assembly-CSharp.dll 的反编译实证）：
//   · 游戏动作快捷键走 vp 框架的【动作名】抽象：
//       vp_FPInput.InputJump()  ->  vp_Input.GetButtonDown("Jump")
//     真正的按键映射在 vp_Input 内部，入口是四个静态方法：
//       GetButtonAny / GetButton / GetButtonDown / GetButtonUp
//     所以只要拦住这四个，游戏动作（跳跃、冲刺、交互、翻滚…）就全部让位。
//   · 所有 XUi 界面快捷键的统一入口是 XUi.OnUpdateInput()，
//     它遍历 WindowGroups 调 Controller.UpdateInput()，拦住它界面快捷键就全灭。
//   · 第三方 mod 普遍用 Input.GetKeyDown(KeyCode) 自行检测组合键，
//     不走上面两条链路 —— 所以本模组的组合键、以及其它 mod 的组合键
//     在 Alt 独占期间【照常可用】，只有游戏本体功能被屏蔽。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

public static class HubCfg
{
    public const string FileName = "2_Hub.cfg";

    public static string ModPath;

    public static bool Enabled = true;

    // 控制中心面板的开关热键（默认 LeftAlt+K）
    public static string PanelKey = "K";

    // Alt 修饰键独占：按住 Alt 时屏蔽游戏本体快捷键
    public static bool AltExclusive = true;

    public static bool ShowPanel;

    // —— 性能页签（原 ULPerfTuner 插件的功能，整合进本 mod；独立插件已停用）——
    public static bool PerfShowOverlay = true;
    public static string PerfOverlayAnchor = "小地图上方";
    public static int PerfOverlayX;
    public static int PerfOverlayY;
    public static string PerfLastPreset = "";
    public static bool PerfKeepAlive = true;
    public static float PerfKeepAliveSeconds = 5f;
    // v2.3.27（B-53 修复）：进世界自动套用预设改为延迟执行，避开 ApplyAllOptions 重刷 FSR
    // 在「世界加载→活跃渲染」切换窗口触发的原生 GPU 崩溃。延迟到加载涌峰之后再套用。
    // PerfAutoApplyOnEnter=false 可完全关闭进世界自动套用（改用手动套用）；PerfApplyDelaySec=延迟秒数。
    public static bool PerfAutoApplyOnEnter = true;
    public static float PerfApplyDelaySec = 30f;
    // v2.5.0：帧率条显示内容勾选（每个指标独立开关）与整体透明度。默认只开最常用的几项。
    public static bool PerfShowFps = true;        // 当前帧率
    public static bool PerfShowAvgMs = true;      // 平均帧时间
    public static bool PerfShowLowFps = true;     // 1% 低帧
    public static bool PerfShowP95Ms = false;     // p95 帧时间
    public static bool PerfShowGpu = true;        // GPU 占用
    public static bool PerfShowRam = true;        // 进程内存 RSS
    public static bool PerfShowHeap = false;      // 托管堆
    public static bool PerfShowClock = true;      // 当前时间
    public static float PerfOverlayAlpha = 0.85f; // 帧率条整体透明度（0~1，1=完全不透明）

    // —— 功能页签：六个 UI 功能的统一开关（收进本面板管理）——
    public static bool UIMiniMap = true;        // 小地图
    public static bool UIBetterHit = true;      // 爆头/伤害数字
    public static bool UICombatForecast = true; // 伤害预测
    public static bool UIDurability = true;     // 精确耐久
    public static bool UITaskDots = true;       // 任务僵尸点（v1.9.5，6_XinTaskDots.dll）

    // —— 面板外观偏好（v1.8.0 新增：只追加新键，旧键名/旧默认值/旧语义一律不动）——
    public static int UiTab;                    // 上次停留的页签（显示序，v2.4.0 起：0=仓库网络 1=银行 2=性能 3=开关与热键）
    // v2.3.9.2：面板性能诊断（默认开）。开 = OnGUI 里按事件类型做整数计数、每 60 秒打一行
    // 「[PERF]」汇总（关面板时也会补一行）；关 = OnGUI 里只剩一次 bool 判断，不计数、不停表、不拼串。
    public static bool PerfDiag = true;
    // v2.8.8：界面缩放档位（auto|100|125|150|200，缺键回落 auto）。auto = 按屏幕自适应（高约 82%、宽 ≤92%）。
    public static string UiScaleMode = "auto";
    // v2.8.3：热键总开关 —— 暂停本模组全部业务热键（面板热键不在此列，见 HubKeys.PollAll 的早退位置）。
    public static bool BusinessKeys = true;
    // v2.8.3：面板冻结输入（默认开）。关掉后面板仍会钉住光标/视角，但移动/攻击/交互重新交给游戏。
    public static bool FreezeInput = true;
    // v2.3.12：Alt 连续按住超过这么多秒 ⇒ 判定为卡住并忽略（Alt+Tab 残留 GetKey 恒 true 的兜底）。
    // <=0 = 禁用这条保险；0<值<10 会被夹到 10（太小会误伤正常按住 Alt 的操作）。
    public static int AltStuckSec = 30;

    // —— 热键位（v1.9.0 新增）——
    // 尸体速清的热键实体存在 2_CorpseCleanup.cfg 的「清除热键」，本字段只是 2_Hub.cfg
    // [热键] 节里那条镜像读出来的值：非 null 表示用户在本节里写过，初始化时同步过去。
    public static string CorpseKeyOverride;

    /// <summary>v2.8.8：只接受 auto / 100 / 125 / 150 / 200，其余一律回落 auto（旧配置里没有该键也不报错）。</summary>
    private static string NormalizeScaleMode(string v)
    {
        if (string.IsNullOrEmpty(v)) return "auto";
        string s = v.Trim();
        if (s == "auto") return "auto";
        if (s == "100" || s == "125" || s == "150" || s == "200") return s;
        return "auto";
    }

    private static float ParseFloat(string v, float def)
    {
        float r;
        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out r)) return r;
        return def;
    }

    private static int ParseInt(string v, int def)
    {
        int r;
        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) return r;
        return def;
    }

    private static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "开") return true;
        if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "关") return false;
        return def;
    }

    public static void Load()
    {
        try
        {
            if (string.IsNullOrEmpty(ModPath)) return;
            string p = Path.Combine(ModPath, FileName);
            if (!File.Exists(p)) { Save(); return; }
            string section = "";
            bool sawAltStuck = false;   // v2.3.12：旧 cfg 没有「Alt卡住上限」键 → 用默认值并提示一次
            foreach (string raw in File.ReadAllLines(p))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                // v1.9.0：记录当前节名（原实现见到 '[' 直接 continue，旧键解析路径不变）
                if (line[0] == '[') { section = line.Trim('[', ']').Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                // v1.9.0：[热键] 节是键位的权威来源，优先于上面的「面板热键」单键项；
                // 旧 cfg 没有这一节 → 走上面的旧键，行为与 v1.8.1 完全一致（向后兼容）。
                if (section == "热键")
                {
                    if (v.Length == 0) continue;
                    if (k == "控制中心面板") PanelKey = v;
                        else if (k == "尸体速清·一键清除") CorpseKeyOverride = v;
                    continue;
                }
                if (k == "开启") Enabled = ParseBool(v, Enabled);
                else if (k == "面板热键") PanelKey = v;
                else if (k == "Alt独占") AltExclusive = ParseBool(v, AltExclusive);
                else if (k == "帧率条显示") PerfShowOverlay = ParseBool(v, PerfShowOverlay);
                else if (k == "帧率条位置") PerfOverlayAnchor = v;
                else if (k == "帧率条偏移X") PerfOverlayX = ParseInt(v, PerfOverlayX);
                else if (k == "帧率条偏移Y") PerfOverlayY = ParseInt(v, PerfOverlayY);
                else if (k == "帧率条帧率") PerfShowFps = ParseBool(v, PerfShowFps);
                else if (k == "帧率条帧时间") PerfShowAvgMs = ParseBool(v, PerfShowAvgMs);
                else if (k == "帧率条低帧") PerfShowLowFps = ParseBool(v, PerfShowLowFps);
                else if (k == "帧率条p95") PerfShowP95Ms = ParseBool(v, PerfShowP95Ms);
                else if (k == "帧率条GPU") PerfShowGpu = ParseBool(v, PerfShowGpu);
                else if (k == "帧率条内存") PerfShowRam = ParseBool(v, PerfShowRam);
                else if (k == "帧率条堆") PerfShowHeap = ParseBool(v, PerfShowHeap);
                else if (k == "帧率条时间") PerfShowClock = ParseBool(v, PerfShowClock);
                else if (k == "帧率条透明度") PerfOverlayAlpha = ParseFloat(v, PerfOverlayAlpha);
                else if (k == "性能上次预设") PerfLastPreset = v;
                else if (k == "性能持续保持") PerfKeepAlive = ParseBool(v, PerfKeepAlive);
                else if (k == "性能保持间隔秒") PerfKeepAliveSeconds = ParseFloat(v, PerfKeepAliveSeconds);
                else if (k == "性能进世界套用") PerfAutoApplyOnEnter = ParseBool(v, PerfAutoApplyOnEnter);
                else if (k == "性能延迟套用秒") PerfApplyDelaySec = ParseFloat(v, PerfApplyDelaySec);
                else if (k == "小地图开关") UIMiniMap = ParseBool(v, UIMiniMap);
                else if (k == "爆头伤害数字") UIBetterHit = ParseBool(v, UIBetterHit);
                else if (k == "伤害预测") UICombatForecast = ParseBool(v, UICombatForecast);
                else if (k == "精确耐久") UIDurability = ParseBool(v, UIDurability);
                else if (k == "任务僵尸点") UITaskDots = ParseBool(v, UITaskDots);
                else if (k == "面板页签") UiTab = ParseInt(v, UiTab);
                else if (k == "性能诊断") PerfDiag = ParseBool(v, PerfDiag);
                else if (k == "业务热键") BusinessKeys = ParseBool(v, BusinessKeys);      // v2.8.3（缺键回落 true）
                else if (k == "面板冻结输入") FreezeInput = ParseBool(v, FreezeInput);      // v2.8.3（缺键回落 true）
                else if (k == "界面缩放") UiScaleMode = NormalizeScaleMode(v);              // v2.8.8（缺键回落 auto）
                else if (k == "Alt卡住上限")
                {
                    AltStuckSec = ParseInt(v, AltStuckSec);
                    sawAltStuck = true;
                    if (AltStuckSec > 0 && AltStuckSec < 10)
                    {
                        XinLog.Warn(" 2_Hub.cfg「Alt卡住上限」=" + AltStuckSec + " 秒过小（会误伤正常按住 Alt 的操作），已按 10 秒处理。");
                        AltStuckSec = 10;
                    }
                }
            }
            // 旧 cfg 不会自动补新键（本项目已知坑 P113 一类）：缺键就用默认 30，并提示一次。
            if (!sawAltStuck)
                XinLog.Info(" 2_Hub.cfg 缺键「Alt卡住上限」→ 本次用默认 " + AltStuckSec
                    + " 秒（保存配置时会自动补上该键；<=0 = 禁用这条保险）");
        }
        catch (Exception e)
        {
            XinLog.Err(" 读取配置失败: " + e.Message);
        }
    }

    public static void Save()
    {
        try
        {
            if (string.IsNullOrEmpty(ModPath)) return;
            var sb = new StringBuilder();
            sb.AppendLine("# 控制中心配置 —— 面板开关与改键即时生效；各功能页注明需重启的项目除外");
            sb.AppendLine("开启=" + (Enabled ? "true" : "false"));
            sb.AppendLine("面板热键=" + PanelKey);
            sb.AppendLine("Alt独占=" + (AltExclusive ? "true" : "false"));
            sb.AppendLine();
            sb.AppendLine("# —— 性能页签（原 ULPerfTuner，已整合进本 mod）——");
            sb.AppendLine("帧率条显示=" + (PerfShowOverlay ? "true" : "false"));
            sb.AppendLine("帧率条位置=" + PerfOverlayAnchor);
            sb.AppendLine("帧率条偏移X=" + PerfOverlayX);
            sb.AppendLine("帧率条偏移Y=" + PerfOverlayY);
            sb.AppendLine("帧率条帧率=" + (PerfShowFps ? "true" : "false"));
            sb.AppendLine("帧率条帧时间=" + (PerfShowAvgMs ? "true" : "false"));
            sb.AppendLine("帧率条低帧=" + (PerfShowLowFps ? "true" : "false"));
            sb.AppendLine("帧率条p95=" + (PerfShowP95Ms ? "true" : "false"));
            sb.AppendLine("帧率条GPU=" + (PerfShowGpu ? "true" : "false"));
            sb.AppendLine("帧率条内存=" + (PerfShowRam ? "true" : "false"));
            sb.AppendLine("帧率条堆=" + (PerfShowHeap ? "true" : "false"));
            sb.AppendLine("帧率条时间=" + (PerfShowClock ? "true" : "false"));
            sb.AppendLine("帧率条透明度=" + PerfOverlayAlpha.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("性能上次预设=" + PerfLastPreset);
            sb.AppendLine("性能持续保持=" + (PerfKeepAlive ? "true" : "false"));
            sb.AppendLine("性能保持间隔秒=" + PerfKeepAliveSeconds.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("性能进世界套用=" + (PerfAutoApplyOnEnter ? "true" : "false"));
            sb.AppendLine("性能延迟套用秒=" + PerfApplyDelaySec.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();
            sb.AppendLine("# —— 功能开关（由面板即时调用目标功能；各功能自身配置为准）——");
            sb.AppendLine("小地图开关=" + (UIMiniMap ? "true" : "false"));
            sb.AppendLine("爆头伤害数字=" + (UIBetterHit ? "true" : "false"));
            sb.AppendLine("伤害预测=" + (UICombatForecast ? "true" : "false"));
            sb.AppendLine("精确耐久=" + (UIDurability ? "true" : "false"));
            sb.AppendLine("任务僵尸点=" + (UITaskDots ? "true" : "false"));
            sb.AppendLine();
            sb.AppendLine("# —— 面板外观偏好（v1.8.0 新增，可删；删了按默认值）——");
            sb.AppendLine("面板页签=" + UiTab.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("# v2.3.9.2：面板性能诊断（false = 关掉 [PERF] 计数与日志）");
            sb.AppendLine("性能诊断=" + (PerfDiag ? "true" : "false"));
            sb.AppendLine("# 业务热键（false = 暂停本模组全部业务热键，仅保留面板热键）");
            sb.AppendLine("业务热键=" + (BusinessKeys ? "true" : "false"));
            sb.AppendLine("# 面板冻结输入（false = 面板打开时不再冻结移动/攻击/交互，光标与视角仍钉住）");
            sb.AppendLine("面板冻结输入=" + (FreezeInput ? "true" : "false"));
            sb.AppendLine("# 界面缩放：auto = 按屏幕自适应；也可填 100 / 125 / 150 / 200（固定倍率，统一夹 0.5~2.0）");
            sb.AppendLine("界面缩放=" + UiScaleMode);
            sb.AppendLine("# v2.3.12：Alt 连续按住超过 N 秒判定为卡住并忽略（<=0 = 禁用；0<N<10 会被夹到 10）");
            sb.AppendLine("Alt卡住上限=" + AltStuckSec.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();
            sb.AppendLine("# —— 热键位（v1.9.0 新增，可删；删了按默认值）——");
            sb.AppendLine("# 本节是键位的权威来源，优先于上面的「面板热键」；");
            sb.AppendLine("# 三条等价于在面板「热键」页签里改键，手改本节同样生效（下次启动读到）。");
            sb.AppendLine("# 尸体速清那条同时写进 2_CorpseCleanup.cfg 的「清除热键」。");
            sb.AppendLine("[热键]");
            sb.AppendLine("控制中心面板=" + PanelKey);
            sb.AppendLine("尸体速清·一键清除=" + CorpseKeyText());
            File.WriteAllText(Path.Combine(ModPath, FileName), sb.ToString());
        }
        catch (Exception e)
        {
            XinLog.Err(" 写入配置失败: " + e.Message);
        }
    }

    /// <summary>
    /// 尸体速清热键的当前值（存在 2_CorpseCleanup.cfg 里）。读不到就返回空串，
    /// 写进 2_Hub.cfg 的是 `键名=`（空值）——Load 时空值会被忽略，不会把热键抹成空。
    /// </summary>
    private static string CorpseKeyText()
    {
        try
        {
            string s = CorpseCfg.ClearKey;
            return string.IsNullOrEmpty(s) ? "" : s;
        }
        catch { return ""; }
    }
}
/// <summary>
/// 音量混音配置（v2.7.2 · 已接声音：02-006_XinAudioMix v1.0.0）。
///
/// 落点：模组根目录 9_audio_mix.cfg（UTF-8 BOM，含中文键名）。
/// 值：0~100 的整数百分比，100 = 原音量。本类只负责读写落盘，
/// 真正把数值作用到声音的是独立插件 02-006_XinAudioMix.dll：
///   环境/音乐 → 按加载时基准乘算后写 GamePrefs（OptionsAmbientVolumeLevel / OptionsMusicVolumeLevel）；
///   爆炸/枪声/丧尸/载具/UI → Harmony 挂 Audio.Manager.PlaySource / PlayXUiSound 按音频分组名缩放。
/// 它按 mtime 轮询同一份文件做热加载，与本类不共享内存、也不做跨程序集引用。
///
/// 为什么单独一个 cfg 而不是塞进 2_Hub.cfg：
///   ① 音频拦截落地后，那份补丁只需要读这一个文件；没装 Hub 也能用同一份配置；
///   ② 2_Hub.cfg 由 HubCfg.Save() 整份重写，混进去会让「谁写的」说不清。
/// 键名用中文（与项目其它 cfg 一致），读写一律显式 UTF8（含中文的 cfg 必须带 BOM，见坑位 27）。
/// </summary>
public static class AudioMixCfg
{
    public const string FileName = "9_audio_mix.cfg";

    public static int Explosion = 100;   // 爆炸
    public static int Gunfire = 100;     // 枪声
    public static int Zombie = 100;      // 丧尸
    public static int Ambience = 100;    // 环境
    public static int Ui = 100;          // UI
    public static int Vehicle = 100;     // 载具
    public static int Music = 100;       // 音乐

    private static string PathOf()
    {
        try
        {
            if (string.IsNullOrEmpty(HubCfg.ModPath)) return null;
            return System.IO.Path.Combine(HubCfg.ModPath, FileName);
        }
        catch (Exception) { return null; }
    }

    /// <summary>读配置；文件不存在就落一份默认值（首次启动即完整可见，不必等用户改一次）。</summary>
    public static void Load()
    {
        try
        {
            string p = PathOf();
            if (p == null) return;
            if (!System.IO.File.Exists(p)) { Save(); return; }
            foreach (string raw in System.IO.File.ReadAllLines(p, new System.Text.UTF8Encoding(false)))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                int val;
                if (!int.TryParse(v, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out val)) continue;
                val = Clamp(val);
                if (k == "爆炸") Explosion = val;
                else if (k == "枪声") Gunfire = val;
                else if (k == "丧尸") Zombie = val;
                else if (k == "环境") Ambience = val;
                else if (k == "UI" || k == "界面") Ui = val;
                else if (k == "载具") Vehicle = val;
                else if (k == "音乐") Music = val;
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 读 9_audio_mix.cfg 失败（本次用默认 100）：" + e.Message);
        }
    }

    public static void Save()
    {
        try
        {
            string p = PathOf();
            if (p == null) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# 音量混音配置（v2.7.2 · Hub「音量」页签，2026-11-16）");
            sb.AppendLine("# 数值 0~100，100 = 原音量。改这里与在面板里拖滑条等价（面板改完立即写回本文件）。");
            sb.AppendLine("# 已接声音：02-006_XinAudioMix 读本文件；环境/音乐按插件加载时的基准乘算后写 GamePrefs，");
            sb.AppendLine("# 爆炸/枪声/丧尸/载具/UI 按音频分组名缩放。改完保存即生效（插件 0.5 秒内轮询 mtime 重载）。");
            sb.AppendLine("爆炸=" + Explosion.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("枪声=" + Gunfire.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("丧尸=" + Zombie.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("环境=" + Ambience.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("UI=" + Ui.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("载具=" + Vehicle.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("音乐=" + Music.ToString(System.Globalization.CultureInfo.InvariantCulture));
            System.IO.File.WriteAllText(p, sb.ToString(), new System.Text.UTF8Encoding(true));  // true = 带 BOM
        }
        catch (Exception e)
        {
            XinLog.Err(" 写 9_audio_mix.cfg 失败：" + e.Message);
        }
    }

    private static int Clamp(int v)
    {
        if (v < 0) return 0;
        if (v > 100) return 100;
        return v;
    }
}

/// <summary>一个热键条目。</summary>
public class HotkeyEntry
{
    public string Name;        // 功能名
    public string Combo;       // 原始写法，如 "LeftAlt+F9"
    public string Source;      // 来源文件
    public string Section;     // 所属配置段
    public string ModName;     // 所属模组
    public bool Conflict;      // 是否与他者冲突
    public bool Hardcoded;     // 来自内置表（代码里写死、cfg 扫不到）

    public string Display
    {
        get { return string.IsNullOrEmpty(Combo) ? "（未设置）" : Combo; }
    }
}

public static class HotkeyScanner
{
    // 键名里含这些词 → 该项很可能是热键
    private static readonly string[] KeyWords = { "键", "快捷", "hotkey", "key" };

    // 键名里含这些词 → 一定不是热键（数量、间隔、路径…）
    private static readonly string[] NotKeyWords =
    {
        "数量", "间隔", "模式", "大小", "名称", "路径", "目录", "前缀", "后缀",
        "开关", "启用", "类型", "格式", "版本", "宽度", "高度", "颜色"
    };

    // 段名里含这些词 → 该段内所有项都按热键看
    private static readonly string[] SectionWords = { "键", "hotkey", "key" };

    /// <summary>
    /// 内置的、cfg 里扫不到的热键（代码里写死的默认值）。
    /// 注意：写死在代码里的热键值一旦和 cfg 实际值不一致，面板上就会显示错误的热键，
    /// 用户按错的键永远没反应。所以这里只放"确实没有对应 cfg 项"的条目；
    /// 有 cfg 项的一律交给 Scan() 从文件读（如 2_CorpseCleanup.cfg 的「清除热键」）。
    /// 曾经在这里写死「清除尸体 Alt+O」，而实际配置是 Alt+F12 —— 用户按 Alt+O 毫无反应，
    /// 还以为是游戏把 O 吃掉了。教训记在 MEMORY P64。
    /// </summary>
    // 有真实配置或 Hub 注册项的功能不再用“无”制造伪热键；扫描只列未接管的配置项。
    private static readonly HotkeyEntry[] Hardcoded = new HotkeyEntry[0];

    public static string RegisteredAlias(HotkeyEntry e)
    {
        if (e == null || e.Source == null) return null;
        string file = e.Source.Trim();
        string key = (e.Name ?? "").Trim();
        if (file.Equals("2_Hub.cfg", StringComparison.OrdinalIgnoreCase))
        {
            if (key == "面板热键" || key == "控制中心面板") return "控制中心面板";
            if (key == "尸体速清·一键清除" || key == "尸体速清一键清除") return "corpse.clean";
        }
        if (file.Equals("2_CorpseCleanup.cfg", StringComparison.OrdinalIgnoreCase)
            && key == "清除热键") return "corpse.clean";
        return null;
    }

    public static bool IsEmptyCombo(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return true;
        string s = raw.Trim();
        return s == "无" || s == "未设置" || s == "None" || s == "未绑定";
    }

    /// <summary>规范化：把 "LeftAlt+F9" 变成 (alt, f9)。返回 null 表示不是合法热键。</summary>
    public static string Normalize(string raw)
    {
        if (IsEmptyCombo(raw)) return null;
        string[] parts = raw.Split('+');
        var mods = new List<string>();
        for (int i = 0; i < parts.Length - 1; i++)
        {
            string m = parts[i].Trim().ToLowerInvariant();
            if (m == "alt" || m == "leftalt" || m == "rightalt") mods.Add("alt");
            else if (m == "ctrl" || m == "control" || m == "leftctrl" || m == "rightctrl") mods.Add("ctrl");
            else if (m == "shift" || m == "leftshift" || m == "rightshift") mods.Add("shift");
            else return null;
        }
        string main = parts[parts.Length - 1].Trim();
        if (main.Length == 0) return null;
        if (main.Equals("true", StringComparison.OrdinalIgnoreCase) || main.Equals("false", StringComparison.OrdinalIgnoreCase)) return null;
        mods.Sort();
        return (mods.Count > 0 ? string.Join("+", mods.ToArray()) + "+" : "") + main.ToLowerInvariant();
    }

    private static bool LooksLikeHotkey(string keyName, string section)
    {
        bool inSection = false;
        foreach (string w in SectionWords) if (section.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { inSection = true; break; }
        bool inName = false;
        foreach (string w in KeyWords) if (keyName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { inName = true; break; }
        if (!inSection && !inName) return false;
        foreach (string w in NotKeyWords) if (keyName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return false;
        return true;
    }

    /// <summary>扫描所有 mod 与 BepInEx 的配置文件，找出声明的热键。</summary>
    public static List<HotkeyEntry> Scan()
    {
        var list = new List<HotkeyEntry>();
        try
        {
            foreach (string f in EnumerateCfgFiles())
            {
                string[] lines;
                try { lines = File.ReadAllLines(f); } catch { continue; }
                string section = "";
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    if (line[0] == '[') { section = line.Trim('[', ']'); continue; }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (!LooksLikeHotkey(key, section)) continue;
                    if (Normalize(val) == null) continue;
                    string mod = Path.GetFileName(Path.GetDirectoryName(f));
                    list.Add(new HotkeyEntry
                    {
                        Name = key,
                        Combo = val,
                        Source = Path.GetFileName(f),
                        Section = section,
                        ModName = mod
                    });
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 扫描热键失败: " + e.Message);
        }

        // 合并内置表（同一 Combo+Name 只留一条）
        foreach (HotkeyEntry h in Hardcoded)
        {
            bool dup = false;
            foreach (HotkeyEntry e in list)
            {
                if (e.Name == h.Name && Normalize(e.Combo) == Normalize(h.Combo)) { dup = true; break; }
            }
            if (!dup) list.Add(h);
        }

        // 展示列表只保留「未接入注册表的配置热键」；已接入（有 RegisteredAlias）的
        // 扫描项不展示，但其有效键位必须并入独立的「冲突输入集合」——
        // 冲突判定需同时覆盖「已注册键位 ↔ 未关联配置键位」与「两个已注册键位之间」，
        // 否则注册项与配置项撞键、或注册项之间撞键都会被静默吞掉。
        var conflictInputs = new List<HotkeyEntry>();
        var seenBindings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (HotkeyBinding binding in HubKeys.All)
        {
            if (!seenBindings.Add(binding.Id)) continue;            // 以 Id 为功能身份去重
            string effective = HubKeys.SafeRead(binding);
            if (IsEmptyCombo(effective)) continue;
            conflictInputs.Add(new HotkeyEntry
            {
                Name = binding.Name,
                Combo = effective,
                Source = "HubKeys",
                Section = "",
                ModName = binding.Owner ?? "控制中心"
            });
        }

        var displayList = new List<HotkeyEntry>();
        for (int i = 0; i < list.Count; i++)
        {
            HotkeyEntry e = list[i];
            if (RegisteredAlias(e) != null) continue;               // 已接入注册表 → 不展示
            string n = Normalize(e.Combo);
            if (n == null) continue;
            displayList.Add(e);
            conflictInputs.Add(e);                                  // 同一引用并入冲突集合
        }

        // 冲突判定：同一有效键位下涉及 ≥2 个不同功能身份才标记冲突。
        var conflictingCombos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = new Dictionary<string, List<HotkeyEntry>>();
        foreach (HotkeyEntry e in conflictInputs)
        {
            string n = Normalize(e.Combo);
            if (n == null) continue;
            List<HotkeyEntry> g;
            if (!groups.TryGetValue(n, out g)) { g = new List<HotkeyEntry>(); groups[n] = g; }
            g.Add(e);
        }
        foreach (KeyValuePair<string, List<HotkeyEntry>> kv in groups)
        {
            if (kv.Value.Count < 2) continue;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HotkeyEntry e in kv.Value)
                ids.Add((e.Source == "HubKeys" ? "HubKeys|" : "") + (e.ModName ?? "") + "|" + (e.Name ?? "").Trim());
            if (ids.Count < 2) continue;
            conflictingCombos.Add(kv.Key);
        }
        foreach (HotkeyEntry e in displayList)
        {
            string n = Normalize(e.Combo);
            if (n != null && conflictingCombos.Contains(n)) e.Conflict = true;
        }
        return displayList;
    }

    private static IEnumerable<string> EnumerateCfgFiles()
    {
        var outp = new List<string>();
        try
        {
            string modsBase = Path.Combine(ModManager.ModsBasePath, "..");
            modsBase = Path.GetFullPath(modsBase);
            string modsDir = Path.Combine(modsBase, "Mods");
            if (Directory.Exists(modsDir))
            {
                foreach (string d in Directory.GetDirectories(modsDir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(d, "*.cfg", SearchOption.AllDirectories))
                            outp.Add(f);
                    }
                    catch { }
                }
            }
            string bepCfg = Path.Combine(modsBase, "BepInEx", "config");
            if (Directory.Exists(bepCfg))
            {
                foreach (string f in Directory.GetFiles(bepCfg, "*.cfg", SearchOption.AllDirectories)) outp.Add(f);
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 枚举配置文件失败: " + e.Message);
        }
        return outp;
    }
}

/// <summary>
/// 统一反射开关：控制中心跨程序集调用五个 UI 功能的开关 API。
/// 全部走 try/catch + 反射，功能 DLL 缺失或接口变动都不影响 Hub 自身运行。
/// </summary>
/// <summary>
/// 开关链路诊断（v1.9.0 · 默认关闭、不落盘、零开销）。
/// 打开方式：游戏内控制台输入 `hub trace on`（`hub trace off` 关闭）。
/// 为什么做成门控而不是直接删：Bug 4「开关无效」要靠这一串日志区分
///   「没点到」/「点了但反射没找到类型」/「找到了但功能不响应」
/// 三种情况。平时关着，就不产生任何字符串拼接开销（v1.8.1 刚把帧率提上去，不能退回去）。
/// 注意：这里刻意不写进 2_Hub.cfg —— 重启即回到关闭状态，符合「临时诊断降级为默认关闭」的要求。
/// </summary>
internal static class HubDiag
{
    public static bool SwitchTrace;

    public static void Click(string title, bool before)
    {
        if (!SwitchTrace) return;
        XinLog.Info("[开关链路] ① 收到点击：" + title + "，原状态=" + (before ? "开" : "关"));
    }

    public static void Flipped(string title, bool after)
    {
        if (!SwitchTrace) return;
        XinLog.Info("[开关链路] ②③ 状态已翻转=" + (after ? "开" : "关") + "，2_Hub.cfg 已写盘：" + title);
    }

    public static void Hit(string what)
    {
        if (!SwitchTrace) return;
        XinLog.Info("[开关链路] ④ 目标 DLL 已收到指令：" + what);
    }

    public static void Miss(string what)
    {
        if (!SwitchTrace) return;
        XinLog.Info("[开关链路] ④ 目标 DLL 未收到指令：" + what);
    }

    /// <summary>异常始终记录（这是错误，不是诊断噪音）。</summary>
    public static void Err(string what, Exception e)
    {
        XinLog.Err(" " + what + " 失败: " + e.Message);
    }
}

public static class UiSwitch
{
    private static Type FindType(string assemblyName, string typeName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                if (asm.GetName().Name != assemblyName) continue;
                Type t = asm.GetType(typeName, false);
                if (t != null) return t;
            }
            catch { }
        }
        return null;
    }

    /// <summary>
    /// 小地图（2_AlwaysMiniMap.dll）。
    /// v1.9.4：首选 AlwaysMiniMap 1.9.0 新增的 MiniMapApi（Xui / Overlay 两套渲染都覆盖）；
    /// 找不到才回退老接口 MiniMapOverlay.SetEnabled（老版那套只关得掉 IMGUI 层，Xui 模式关不掉）。
    /// </summary>
    public static bool GetMiniMap()
    {
        bool on;
        return TryGetMiniMap(out on) ? on : true;  // 读不到视为"未加载"，不干预配置
    }

    /// <summary>
    /// 读小地图的真实运行时状态。返回 false = 目标 DLL 不可用（**不代表小地图是关的**）。
    /// 与 GetMiniMap 的区别：GetMiniMap 读失败返回 true（不干预），这个方法把"读不到"和"读到关"分开，
    /// 供面板打开时做反向同步用 —— 否则 DLL 没装会把 2_Hub.cfg 里的「开」误改成「关」。
    /// </summary>
    public static bool TryGetMiniMap(out bool on)
    {
        on = false;
        try
        {
            Type api = FindType("AlwaysMiniMap", "MiniMapApi");
            if (api != null)
            {
                MethodInfo m = api.GetMethod("IsEnabled", BindingFlags.Public | BindingFlags.Static);
                if (m != null) { on = (bool)m.Invoke(null, null); return true; }
            }
            Type t = FindType("AlwaysMiniMap", "AlwaysMiniMap.MiniMapOverlay");
            if (t != null)
            {
                MethodInfo m = t.GetMethod("IsOn", BindingFlags.Public | BindingFlags.Static);
                object inst = t.GetField("Instance", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
                if (m != null && inst != null) { on = (bool)m.Invoke(null, null); return true; }
            }
        }
        catch (Exception e) { HubDiag.Err("读取小地图开关", e); }
        return false;
    }

    /// <summary>
    /// 小地图目标 DLL 是否可即时控制（false = 只能写配置，装上/重启后才生效）。
    /// 结果缓存 1 秒：面板每帧都会问它（要拼描述文案），而 FindType 要遍历 AppDomain 全部程序集，
    /// 不缓存的话等于每帧扫一遍程序集表 —— 这是「关闭状态零开销」红线不允许的。
    /// </summary>
    public static bool MiniMapAvailable()
    {
        float now = Time.realtimeSinceStartup;
        if (_mmAvail >= 0 && now - _mmAvailAt < 1f) return _mmAvail == 1;
        bool ok;
        try
        {
            Type api = FindType("AlwaysMiniMap", "MiniMapApi");
            if (api != null && api.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null) != null)
            {
                ok = true;
            }
            else
            {
                Type t = FindType("AlwaysMiniMap", "AlwaysMiniMap.MiniMapOverlay");
                ok = t != null && t.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static) != null;
            }
        }
        catch { ok = false; }
        _mmAvail = ok ? 1 : 0;
        _mmAvailAt = now;
        return ok;
    }

    private static int _mmAvail = -1;
    private static float _mmAvailAt;

    public static void SetMiniMap(bool on)
    {
        try
        {
            Type api = FindType("AlwaysMiniMap", "MiniMapApi");
            if (api != null)
            {
                MethodInfo m = api.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null);
                if (m != null)
                {
                    object ret = m.Invoke(null, new object[] { on });
                    bool changed = ret is bool && (bool)ret;
                    HubDiag.Hit("AlwaysMiniMap.MiniMapApi.SetEnabled(" + (on ? "true" : "false") + ") → " + (changed ? "状态已变化" : "状态未变化，已重新同步显示层"));
                    return;
                }
                HubDiag.Miss("MiniMapApi.SetEnabled(bool) 方法未找到");
            }
            Type t = FindType("AlwaysMiniMap", "AlwaysMiniMap.MiniMapOverlay");
            if (t == null) { HubDiag.Miss("AlwaysMiniMap 未加载（2_AlwaysMiniMap.dll 不在？）"); return; }
            MethodInfo m2 = t.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static);
            if (m2 == null) { HubDiag.Miss("AlwaysMiniMap.MiniMapOverlay.SetEnabled 方法未找到"); return; }
            m2.Invoke(null, new object[] { on });
            HubDiag.Hit("旧接口 AlwaysMiniMap.MiniMapOverlay.SetEnabled(" + (on ? "true" : "false") + ")（Xui 渲染模式下可能不生效，建议升级 AlwaysMiniMap）");
        }
        catch (Exception e) { HubDiag.Err("设置小地图开关", e); }
    }

    // 任务僵尸点（6_XinTaskDots.dll，v1.9.5 新增）
    //
    // 数据流方向：6_XinTaskDots.dll 自己的 Config\6_task_dots.cfg 是**权威**，
    // 2_Hub.cfg 里的「任务僵尸点」只是镜像（面板开关点一下就写回 DLL 的 cfg）。
    // 所以 ApplyAll 里是「先读 DLL 真实状态反向同步 HubCfg」，读不到才把 HubCfg 推过去。

    private const string TaskDotsAsm = "XinTaskDots";
    private const string TaskDotsApiType = "XinMod.TaskDots.TaskDotsApi";

    /// <summary>读任务僵尸点的真实运行时状态。返回 false = DLL 不可用（不代表功能是关的）。</summary>
    public static bool TryGetTaskDots(out bool on)
    {
        on = false;
        try
        {
            Type api = FindType(TaskDotsAsm, TaskDotsApiType);
            if (api == null) return false;
            MethodInfo m = api.GetMethod("IsEnabled", BindingFlags.Public | BindingFlags.Static);
            if (m == null) return false;
            on = (bool)m.Invoke(null, null);
            return true;
        }
        catch (Exception e) { HubDiag.Err("读取任务僵尸点开关", e); }
        return false;
    }

    /// <summary>目标 DLL 是否可即时控制（false = 只能写配置，装上/重启后才生效）。结果缓存 1 秒。</summary>
    public static bool TaskDotsAvailable()
    {
        float now = Time.realtimeSinceStartup;
        if (_tdAvail >= 0 && now - _tdAvailAt < 1f) return _tdAvail == 1;
        bool ok;
        try
        {
            Type api = FindType(TaskDotsAsm, TaskDotsApiType);
            ok = api != null
                 && api.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null) != null;
        }
        catch { ok = false; }
        _tdAvail = ok ? 1 : 0;
        _tdAvailAt = now;
        return ok;
    }

    public static void SetTaskDots(bool on)
    {
        try
        {
            Type api = FindType(TaskDotsAsm, TaskDotsApiType);
            if (api == null) { HubDiag.Miss("XinTaskDots 未加载（6_XinTaskDots.dll 不在模组根目录？）"); return; }
            MethodInfo m = api.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null);
            if (m == null) { HubDiag.Miss("XinMod.TaskDots.TaskDotsApi.SetEnabled(bool) 方法未找到"); return; }
            m.Invoke(null, new object[] { on });
            HubDiag.Hit("XinTaskDots.TaskDotsApi.SetEnabled(" + (on ? "true" : "false") + ")");
        }
        catch (Exception e) { HubDiag.Err("设置任务僵尸点开关", e); }
    }

    private static int _tdAvail = -1;
    private static float _tdAvailAt;

    /// <summary>伤害预测（2_CombatForecast.Core.dll）：RuntimeState.Disabled（true=关闭）</summary>
    public static bool GetCombatForecast()
    {
        try
        {
            Type t = FindType("CombatForecast.Core", "MiBai.CombatForecast.Core.RuntimeState");
            if (t == null) return true; // 类型找不到视为未加载，不干预
            FieldInfo f = t.GetField("Disabled", BindingFlags.Public | BindingFlags.Static);
            if (f == null) return true;
            return !(bool)f.GetValue(null);
        }
        catch { return true; }
    }

    public static void SetCombatForecast(bool on)
    {
        try
        {
            Type t = FindType("CombatForecast.Core", "MiBai.CombatForecast.Core.RuntimeState");
            if (t == null) { HubDiag.Miss("MiBai.CombatForecast.Core.RuntimeState 类型未找到（2_CombatForecast.Core.dll 没加载？）"); return; }
            FieldInfo f = t.GetField("Disabled", BindingFlags.Public | BindingFlags.Static);
            if (f == null) { HubDiag.Miss("RuntimeState.Disabled 字段未找到"); return; }
            f.SetValue(null, !on);
            HubDiag.Hit("RuntimeState.Disabled=" + (on ? "false" : "true"));
        }
        catch (Exception e) { HubDiag.Err("设置伤害预测开关", e); }
    }

    /// <summary>精确耐久（2_ZZZ_UL_ExactDurabilityHUD.dll）：ExactDurabilityHUDMod.Enabled</summary>
    public static bool GetDurability()
    {
        try
        {
            Type t = FindType("ZZZ_UL_ExactDurabilityHUD", "ExactDurabilityHUDMod");
            if (t == null) return true;
            FieldInfo f = t.GetField("Enabled", BindingFlags.Public | BindingFlags.Static);
            if (f == null) return true;
            return (bool)f.GetValue(null);
        }
        catch { return true; }
    }

    public static void SetDurability(bool on)
    {
        try
        {
            Type t = FindType("ZZZ_UL_ExactDurabilityHUD", "ExactDurabilityHUDMod");
            if (t == null) { HubDiag.Miss("ExactDurabilityHUDMod 类型未找到（2_ZZZ_UL_ExactDurabilityHUD.dll 没加载？）"); return; }
            FieldInfo f = t.GetField("Enabled", BindingFlags.Public | BindingFlags.Static);
            if (f == null) { HubDiag.Miss("ExactDurabilityHUDMod.Enabled 字段未找到"); return; }
            f.SetValue(null, on);
            HubDiag.Hit("ExactDurabilityHUDMod.Enabled=" + (on ? "true" : "false"));
        }
        catch (Exception e) { HubDiag.Err("设置精确耐久开关", e); }
    }

    /// <summary>爆头/伤害数字（4_BetterHit.dll）：BetterHitFeedManager.Instance 的四个 HUD 组件</summary>
    public static bool GetBetterHit()
    {
        try
        {
            Type t = FindType("BetterHit", "BetterHit.BetterHitFeedManager");
            if (t == null) return true;
            FieldInfo inst = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            if (inst == null) return true;
            object mgr = inst.GetValue(null);
            if (mgr == null) return true;
            MethodInfo isOn = t.GetMethod("IsComponentEnabled", BindingFlags.Public | BindingFlags.Instance);
            if (isOn == null) return true;
            string[] props = { "SkullRoot", "KillInfoRoot", "GoldRoot", "FeedRoot" };
            foreach (string p in props)
            {
                PropertyInfo pi = t.GetProperty(p, BindingFlags.Public | BindingFlags.Instance);
                if (pi == null) continue;
                object root = pi.GetValue(mgr, null);
                if (root == null) continue;
                if (!(bool)isOn.Invoke(mgr, new object[] { root })) return false;
            }
            return true;
        }
        catch { return true; }
    }

    public static void SetBetterHit(bool on)
    {
        try
        {
            Type t = FindType("BetterHit", "BetterHit.BetterHitFeedManager");
            if (t == null) { HubDiag.Miss("BetterHit.BetterHitFeedManager 类型未找到（4_BetterHit.dll 没加载？）"); return; }
            FieldInfo inst = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            if (inst == null) { HubDiag.Miss("BetterHitFeedManager.Instance 字段未找到"); return; }
            object mgr = inst.GetValue(null);
            if (mgr == null) { HubDiag.Miss("BetterHitFeedManager.Instance 还是 null（HUD 尚未创建）"); return; }
            MethodInfo set = t.GetMethod("SetComponentEnabled", BindingFlags.Public | BindingFlags.Instance);
            if (set == null) { HubDiag.Miss("BetterHitFeedManager.SetComponentEnabled 方法未找到"); return; }
            string[] props = { "SkullRoot", "KillInfoRoot", "GoldRoot", "FeedRoot" };
            int done = 0;
            foreach (string p in props)
            {
                PropertyInfo pi = t.GetProperty(p, BindingFlags.Public | BindingFlags.Instance);
                if (pi == null) continue;
                object root = pi.GetValue(mgr, null);
                if (root == null) continue;
                set.Invoke(mgr, new object[] { root, on });
                done++;
            }
            if (done == 0) HubDiag.Miss("BetterHit 四个 HUD 组件都没拿到（Root 全为 null）");
            else HubDiag.Hit("BetterHitFeedManager.SetComponentEnabled(" + done + " 个组件, " + (on ? "true" : "false") + ")");
        }
        catch (Exception e) { HubDiag.Err("设置爆头伤害数字开关", e); }
    }

    /// <summary>进世界后 / 面板打开时，把 2_Hub.cfg 里持久化的开关状态应用到各功能。</summary>
    public static void ApplyAll()
    {
        SetMiniMap(HubCfg.UIMiniMap);
        SetCombatForecast(HubCfg.UICombatForecast);
        SetDurability(HubCfg.UIDurability);
        SetBetterHit(HubCfg.UIBetterHit);
        // 任务僵尸点：DLL 自己的 Config\6_task_dots.cfg 是权威来源，
        // 能读到就反向同步 HubCfg（避免面板显示与真实状态打架），读不到才推过去。
        bool dotsOn;
        if (TryGetTaskDots(out dotsOn)) HubCfg.UITaskDots = dotsOn;
        else SetTaskDots(HubCfg.UITaskDots);
    }
}

/// <summary>面板绘制用的 MonoBehaviour。</summary>
public class HubRenderer : MonoBehaviour
{
    // 面板状态

    /// <summary>面板是否打开 —— 供 EntityPlayerLocal.MoveByInput 的 Harmony Prefix 判断。</summary>
    public static bool PanelOpen { get; private set; }

    internal int _tab = -1;                    // 显示序（v2.3.4 起与页面编号解耦，映射见 TabOrder）；-1 = 还没从 HubCfg.UiTab 读
    private Vector2 _scrollFunc, _scrollPerf, _scrollKeys, _scrollBank;
    private Vector2 _scrollAudio;   // v2.7.3：音量页滚动（此前漏套 BeginScroll）
    private Vector2 _scrollCareer, _scrollTitles, _scrollPets;   // v2.6.0 生涯页三个子分区各自滚动
    private Vector2 _scrollWaystone, _scrollCompass;             // v2.9.6：传送网络 / 矿脉指南针两页滚动
    private Vector2 _scrollPetTab;                                // v2.9.9：宠物护卫页滚动
    private int _petRowCount = -1;                                // v2.9.9：本帧宠物行数（Update 里刷缓存用，滚轮那一帧不受影响）
    private float[] _petHoverT;                                   // v2.9.9：每卡 hover 淡入进度（0..1，0.15s MoveTowards，Update 推进）
    private Rect[] _petHoverRects;                                // v2.9.9：上一帧各卡矩形（Update 无 UI 坐标，命中判定用它）
    // v1.10.0：左侧竖排页签列自己的滚动偏移（页签变多时可以滚轮下滑）
    private Vector2 _scrollTabs;
    // v2.8.4：银行页重写为「方向分段 + 唯一输入栏 + 唯一执行按钮」——
    // 金额只剩一个输入栏（原 _bankDepText / _bankWdText 两框合并），方向只存内存（不写盘），切换方向不清空输入。
    private const string BankAmtCtl = "hubBankAmount";
    private int _bankDir;                 // 0 = 存入，1 = 取出
    private string _bankAmtText = "";
    // 2026-11-03：原 _bankFocus（数字键盘往哪个框里填）随数字键盘一并移除 ——
    // 它唯一的读取点就是 DigitsPad 的按键分发，现在已成只写字段，删掉避免死代码。
    private float _fade;                    // 淡入进度 0~1（关闭状态恒为 0）

    // —— v1.0.2：面板打开时释放光标 + 锁视角 + 冻结移动（V2.6 玩家身上没有 vp_FPInput，见文件头）——
    private int lastPanelState = -1;        // -1=未初始化 0=关闭 1=打开
    private bool savedCursorLocked = true;
    // v2.3.9.2：光标 override 是否由我们都打开着（幂等调用，但记下来可以少调一次、也便于排查日志）
    private static bool s_cursorOverrideOn;
    private bool savedAllowPlayerInput = true;

    private List<HotkeyEntry> cached = new List<HotkeyEntry>();
    private bool _hotkeyScanned = false;   // v2.3.26：区分"尚未扫描"与"已扫描但无未关联项"
    private float lastScanTime;

    // 性能页旋钮缓存（ReadCurrent 不宜每帧逐项调用，打开面板时读一次，拖动后就地更新）
    private int[] _knobVal;
    private bool _knobLoaded;
    private float _knobWriteAt;
    private int _knobDirty = -1;

    // —— v1.8.1 · Bug1 帧率：全部动态文本做「值不变就复用同一字符串实例」——
    // IMGUI 每帧至少跑一次 Repaint，任何 "a" + b 拼接都是新的堆分配，几十次拼接
    // 累积起来就是持续的 GC 垃圾。下面这些缓存让稳定状态下的分配量趋近于 0：
    //   · _metricText/_metricKey      —— FPS / 帧时间 / 1% 低帧 的数值文本
    //   · _knobText/_knobTextVal      —— 画质旋钮当前值
    //   · _statText/_statCount...     —— 标题栏「热键 N 项，冲突 M 项」
    //   · _footerText/_footerKey      —— 底部「面板热键 … ESC 关闭」
    //   · _presetText/_presetStamp    —— 当前画质预设
    //   · _hotkeyCells                —— 热键页整表（Refresh 时一次建好，滚动复用）
    private static readonly string TitleSub = "Xinyu莘禹 · v" + HubInit.Version;
    private readonly string[] _metricText = new string[3];
    private readonly int[] _metricKey = { -1, -1, -1 };
    private string[] _knobText;
    private int[] _knobTextVal;
    private string _statText;
    private int _statCount = -1;
    private int _statConflict = -1;
    private string _footerText;
    private string _footerKey;
    private string _presetText;
    private string _presetStamp;
    private string[][] _hotkeyCells;

    // —— v1.9.4 性能页排版实测缓存（Bug 1）——
    // 性能页原来是固定 Rect 硬塞：标签 72px、数值 66px、旋钮名 160px、旋钮单位提示 46×16px，
    // 缩放后中文放不下就被裁/被压。改为「先实测再定 Rect」，测量结果缓存在这里，值不变就不重量。
    private readonly float[] _metricLabelW = new float[3];   // 三条指标的标签列宽（实测一次）
    private readonly float[] _metricValueW = new float[3];   // 三条指标的数值列宽（字符串实例不变就不重量）
    private readonly string[] _metricValueRef = new string[3]; // 上次测量对应的数值字符串实例（引用比较用）
    private float _knobLabelW = -1f;                          // 29 个旋钮的统一标签列宽（取最宽者）
    private float _perfContentH = -1f;                        // 性能页内容实际总高（滚到底不留大片空白）

    // v2.9.4：实体降载区块 —— 两条范围滑条 + 降AI 开关（拖记静态、松手落盘一次）
    private static string s_elodDrag;
    // v2.9.11：音量子类显示序缓存（键 + 名称表 + 索引序列），只影响绘制次序
    private static string s_audioSubOrderOwner;
    private static int[] s_audioSubOrderCache;
    private static string[] s_audioSubNames;
    // v2.9.11：实体降载滑条 hover 记账 —— 轨道过窄、右值退成「Nm」时，把完整「Nm（默认 Nm）」留到帧末 tooltip
    private static string s_elodTipText;
    private static Rect s_elodTipAnchor;
    private static int s_elodTipFrame = -1;
    private static int s_elodAnim;
    private static int s_elodAi;
    private static bool s_elodLoaded;
    private float _perfBtnW = -1f;                            // v2.3.21 画质预设按钮等宽值（按最长文字实测）
    private float _anchorBtnW = -1f;                          // v2.3.21 位置按钮等宽值（按选中态「● xxx」实测）
    private string _perfErrText;                              // 「最近一次错误：xxx」拼好的串（按原值缓存）
    private string _perfErrStamp;
    private float _lastScale = -1f;                            // 上次绘制时的 HubUi.Scale（变了就作废实测列宽）

    // v1.10.0：新增「银行」页（第 4 个）。页签已改为面板左侧竖排（见 DrawTabColumn / HubUi.TabsVertical）。
    // v2.3.0：新增「仓库网络」页（第 5 个）—— 架构修订后 XinStorageNet 不再自建搜索窗，
    //         搜索/标记/取出的全部 UI 收进这一页，内容由 XinStorageNet.StorageNetApi 反射提供。
    //
    // v2.3.4：按刚需重排 —— 仓库网络置顶（玩家最高频），开关类压底（低频，配好就不动）。
    //         只改「显示顺序」，不动任何页面的绘制代码：TabOrder 把显示序翻译回下面 Draw* 分发的页面编号。
    //         以后再加页签，只要往 TabLabels 和 TabOrder 各补一项，两个数组必须等长。
    // v2.4.0：原「热键」与「功能开关」两页合并为「开关与热键」一页（两个子分区，见 DrawSwitchesAndKeys）。
    //         理由：两页都是「本模组的控制入口」，改开关和改键总是一起做；分成两个低频页反而更难找。
    //         页面编号 2（原热键页）就此空置，保留编号不变以免牵动 3/4 号页的分发分支。
    // 页面编号 2（原热键页）空置后，v2.6.0 起由「生涯」页占用（血月生涯 / 称号 / 宠物 三个子分区，
    // 见 DrawCareer）。内容全部通过反射从 XinBloodMoonCareer.dll 的 BloodMoonCareerApi 取，
    // 未装该系统时页面显示「未加载」占位而不是报错。
    // internal：HubInit 的启动日志要按这张表动态拼页签顺序（v2.3.4 起不再硬编码，避免重排后日志与实际不符）
    // v2.7.1（2026-11-15 卡 VOLUME）：新增「音量」页（页面编号 5）。
    // v2.7.2（2026-11-16）：滑条已真正接上声音 —— 插件 02-006_XinAudioMix 读同一份 9_audio_mix.cfg：
    //         环境/音乐按加载时基准写 GamePrefs，爆炸/枪声/丧尸/载具/UI 按音频分组名缩放。
    //         Hub 侧仍只负责读写落盘（插件按 mtime 轮询热加载，不做跨程序集引用）。
    internal static readonly string[] TabLabels = { "仓库网络", "银行", "生涯", "性能", "开关与热键", "音量", "日志", "传送网络", "矿脉指南针", "宠物护卫" };   // v2.9.9：第 10 项

    // 显示顺序 → 页面编号。页面编号是 OnGUI 里 if (_page == N) 那串分支的稳定索引：
    //   0=开关与热键  1=性能  2=生涯  3=银行  4=仓库网络
    // 重排页签只改这张表，分发分支一个字都不用动（任务书要求「不改各页签内部逻辑」）。
    // v2.9.6：新增「传送网络」(7) 与「矿脉指南针」(8) 两页 —— 内容全部反射自 ULWaystone / XinCompass
    //         模块的 provider（见 hubapi\HubTabBridge.cs 的契约注释），provider 缺席时整页显示占位。
    //         第三方插件可用 HubApi.RequestTab("waystone"/"compass") 直接打开本面板并切到这两页。
    private static readonly int[] TabOrder = { 4, 3, 2, 7, 9, 8, 5, 1, 6, 0 };   // v2.9.11：玩法(仓库网络/银行/生涯/传送网络/宠物护卫) → 工具(矿脉指南针/音量) → 性能(性能/日志) → 设置(开关与热键)

    // v2.9.7：页签图标序号（字符 '0'..'8' 对应 HubIcon 枚举值），与 TabLabels 等长等序：
    //   0 仓库网络（集装箱）/ 1 银行（硬币）/ 2 生涯（星）/ 3 性能（仪表）/ 4 开关与热键（拨杆）
    //   5 音量（喇叭）/ 6 日志（纸页）/ 7 传送网络（拱门）/ 8 矿脉指南针（指北针）
    private static readonly string TabIconKinds = "0123456789";   // v2.9.9：'9' = Pet（宠物护卫）

    /// <summary>把显示序翻译成页面编号（越界时夹回合法范围，避免读档里的旧 UiTab 直接抛异常）。</summary>
    private static int PageOf(int tab)
    {
        if (TabOrder.Length == 0) return 0;
        return TabOrder[Mathf.Clamp(tab, 0, TabOrder.Length - 1)];
    }

    // 帧率条锚点按钮的两种文本（预生成，避免每帧 (on ? "● " : "") + x 拼接）
    private static readonly string[] AnchorLabels = { "地图上方", "地图下方", "左上", "正上", "右上", "左下", "正下", "右下" };
    private static readonly string[] AnchorIds = { null, null, "TopLeft", "TopCenter", "TopRight", "BottomLeft", "BottomCenter", "BottomRight" };
    private static readonly string[] AnchorLabelsOn =
        { "● 地图上方", "● 地图下方", "● 左上", "● 正上", "● 右上", "● 左下", "● 正下", "● 右下" };
    private int _perfPageSeen = -1;  // 上一次画过的页面编号：切页时失效/重灌旋钮缓存

    // 生命周期

    /// <summary>v2.3.11：Alt+Tab 之后 Windows/Unity 可能持续报 Alt 按下 —— 失焦时记下来并毒化。</summary>
    private void OnApplicationFocus(bool focused)
    {
        try { AltGuard.AltFocusChanged(focused); }
        catch (Exception e) { XinLog.Warn(" 处理焦点变化失败：" + e.Message); }
    }

    /// <summary>面板显隐变化的那一刻，接管/归还鼠标光标、视角与移动输入。</summary>
    private void Update()
    {
        AltGuard.AltTick();   // v2.3.11：每帧刷新一次 Alt 缓存 + 毒化自愈（必须在任何 Block 判定之前）
        // v2.9.7：消费 RequestTab 在组件未挂载时留下的待切页签（每次 Update 取一次，取完清空）
        _tab = ConsumePendingTab(_tab);
        int state = (HubCfg.Enabled && HubCfg.ShowPanel) ? 1 : 0;
        if (state != lastPanelState)
        {
            bool opening = (state == 1);
            lastPanelState = state;
            ApplyPanelMode(opening);
            if (opening) _knobLoaded = false;   // 每次打开重读旋钮当前值
            else
            {
                _snTakeDlgOpen = false; _snTakeDlgRow = -1; _snTakeDlgFocus = false;   // v2.3.9：关面板即收弹窗
                if (HubCfg.PerfDiag) { PerfMaybeLog(true); CursorLog(true); }            // v2.3.9.2：关面板补一行 [PERF] + [CURSOR]
            }
        }
        // 面板打开期间每帧重申一次：游戏会在切窗口、点回游戏、XUi 抢焦点时
        // 把光标重新锁回去，一次性设置压不住。
        // v2.3.11：「面板没开却把输入拦了」必须留痕（限流 1 秒 1 条 / 单次会话 5 条）
        AltGuard.AltWarnMaybe();
        if (PanelOpen && HubCfg.FreezeInput) KeepInputFrozen();   // v2.8.3：冻结输入可关，关掉后不再每帧清输入
        if (HubCfg.PerfDiag) CursorLog(false);   // v2.3.9.2：每 60 秒一行 [CURSOR]

        // 淡入（关闭不淡出：ShowPanel=false 时 OnGUI 直接早退，保证零开销）
        float dt = Time.unscaledDeltaTime;
        float target = HubCfg.ShowPanel ? 1f : 0f;
        float step = dt / 0.15f;
        _fade = Mathf.MoveTowards(_fade, target, step);

        // v2.9.9：宠物卡 hover 淡入推进（风格指南 §4「展开/收起/切页 0.15s」，与 _fade 同范式）
        if (_petHoverT != null && _petHoverT.Length > 0)
        {
            Vector2 mp = HubUi.MousePos();
            for (int i = 0; i < _petHoverT.Length; i++)
            {
                float tgt = 0f;
                if (_petHoverRects != null && i < _petHoverRects.Length) { Rect hr = _petHoverRects[i]; if (hr.width > 0f && hr.Contains(mp)) tgt = 1f; }
                _petHoverT[i] = Mathf.MoveTowards(_petHoverT[i], tgt, dt / 0.15f);
            }
        }

        // —— v1.9.0：热键改键监听（必须在 ESC 关闭之前）——
        // 监听期间键盘输入全部归改键用：ESC = 取消监听，不关面板。
        // 这里先记下「本帧开始时是否在监听」，再 Tick，避免同一帧 ESC 既取消监听又关面板。
        bool wasListening = HubKeys.Listening;
        HubKeys.Tick();

        // ESC 关闭（面板期间游戏输入已全部冻结，ESC 不会落到游戏里）
        // v2.3.9：取出数量弹窗打开时 ESC 只关弹窗（弹窗在 OnGUI 的 KeyDown 里处理）
        // v2.3.20：有输入框在编辑时 ESC 只收起编辑态，不关面板（否则打字打到一半面板没了）
        // v2.8.8：ESC 归属仲裁 —— 弹窗 / 输入框编辑态 / 改键监听态的优先级保持原样，
        // 再加一层「一帧只认领一次」：同时开着多个自绘窗口时，先认领的那一层关掉，其它层不跟着一起关。
        if (HubCfg.ShowPanel && !wasListening && !_snTakeDlgOpen && !HubUi.IsEditingText
            && Input.GetKeyDown(KeyCode.Escape)
            && ModalUiRegistry.ClaimEsc("hub.panel")) HubCfg.ShowPanel = false;

        // v2.10.0：面板打开期间把自己登记进模态表 —— 暂停菜单守卫（ModalUiRegistry）据此拒绝
        // 打开 ingameMenu。这里只是补一道保险：本面板打开时 NGuiAction.OnClick 已被
        // Patch_Hub_FreezeNGuiAction 拦死，Menu 动作本来就到不了。登记同一是为了让
        // 「Hub 面板 + 其它自绘面板一起开着」时的判据统一。
        if (HubCfg.ShowPanel) ModalUiRegistry.Touch("hub.panel");
        else ModalUiRegistry.Release("hub.panel");

        // 性能页签（原 ULPerfTuner）：帧率采样、热键、进世界自动套用、持续保持
        Hub.Perf.PerfHost.Tick();
    }

    /// <summary>
    /// 面板打开期间每帧维持「光标松开 + 移动/视角归零」。
    /// 用官方现成的 EntityPlayerLocal.ClearMovementInputs()（:139061）一次性清干净：
    /// 它同时清 movementInput.moveForward/moveStrafe/rotation 与
    /// vp_FPController.Player.InputMoveVector / InputSmoothLook。
    /// 注意：InputMoveVector / InputSmoothLook 才是 vp_FPController（:576664）与
    /// vp_FPCamera.UpdateCamera（:575693）真正读的上游真源；EntityPlayerLocal.m_MoveVector /
    /// m_SmoothLook 只是 OnValue_ 回调里的下游镜像，只清它们压不住滑行。
    /// </summary>
    private void KeepInputFrozen()
    {
        try
        {
            // v2.3.9.2 · 第 2 处改动：**不再每帧写 vp_Utility.LockCursor**。
            // 改前：if (vp_Utility.LockCursor) vp_Utility.LockCursor = false;
            //       setter（Assembly-CSharp :564583-564584）每帧真写 Cursor.visible + Cursor.lockState，
            //       与 GameManager.Update() 的 :472823-472826 组成 60 次/秒对打 —— 帧率不掉的抖动即由此而来。
            // 改后：只读不写，纯粹给 [CURSOR] 计数；光标由 ApplyPanelMode 里的
            //       SetCursorEnabledOverride(true, true) 一次性钉住，不再需要每帧纠正。
            if (HubCfg.PerfDiag) CursorSample(vp_Utility.LockCursor);
            EntityPlayerLocal p = GetLocalPlayer();
            if (p == null) return;
            p.ClearMovementInputs();
            // 兜底：主/副攻击的唯一开关（PlayerMoveController.bAllowPlayerInput :498518）。
            // 主闸门是 Patch_Hub_FreezePlayerMove，这里防别的入口绕过 Update 直接读它。
            PlayerMoveController mc = p.moveController;
            if (mc != null)
            {
                if (mc.bAllowPlayerInput) mc.bAllowPlayerInput = false;
                // 自动奔跑是开关量（:498760 public bool isAutorun），ClearMovementInputs 不清它，
                // 这里一起关掉，免得关面板后人物自己往前跑。
                if (mc.isAutorun) mc.isAutorun = false;
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 冻结输入维持失败: " + e.Message);
        }
    }

    private static EntityPlayerLocal GetLocalPlayer()
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return null;
            return gm.World.GetPrimaryPlayer();
        }
        catch { return null; }
    }

    /// <summary>
    /// 打开面板：释放系统光标 + 冻结移动/视角；关闭时还原光标锁定。
    ///   ① vp_Utility.LockCursor = false → 其 setter 同时执行
    ///      Cursor.visible = true 与 Cursor.lockState = None，一次到位。
    ///   ② 移动/视角的真正闸门在 Patch_Hub_FreezeMove（EntityPlayerLocal.MoveByInput 的 Prefix）：
    ///      该方法是 InputMoveVector 与 InputSmoothLook 的唯一写入点（:136968 / :136970），
    ///      跳过它就同时冻结了走/跑/跳/蹲与视角旋转。
    ///   ③ 这里顺手做一次即时清零，避免"按着 W 打开面板"时先滑一帧；每帧维持见 KeepInputFrozen()。
    /// 关闭面板：只还原光标锁定状态；movementInput 由游戏每帧重填，无需还原。
    /// </summary>
    private void ApplyPanelMode(bool open)
    {
        try
        {
            PanelOpen = open;
            EntityPlayerLocal p = GetLocalPlayer();
            if (open)
            {
                savedCursorLocked = vp_Utility.LockCursor;
                vp_Utility.LockCursor = false;
                // v2.3.9.2 · 主修：把引擎那段「每帧维护光标」整段短路。
                // GameManager.Update() 里的光标段（Assembly-CSharp :472816-472827）被
                // `if (!bCursorVisibleOverride && !isQuitting)` 包着；其中 :472823-472826 这一条
                //   if (!flag && Cursor.visible && CurrentInputStyle == Keyboard) setCursorEnabled(false);
                // 会走到 SoftCursor.SetVisible(false) → `Cursor.lockState = Locked`（:503934）。
                // Hub 不是 modal 窗口（对照背包 OpenIfNotOpen("backpack", _bModal: false)，:378112），
                // 所以 isAnyCursorWindowOpen() 恒 false ⇒ 那一条**每帧必然执行**；
                // 而我方原来每帧 `vp_Utility.LockCursor = false`（setter :564583-564584 真写 Cursor 全局状态）
                // 又把它推回去 ⇒ 60 次/秒对打：帧率不受影响，只有光标抖。
                // 打开 override（引擎自用方式见 XUiC_OptionsControlsNewBinding :404269/:404290）后，
                // 引擎不再自己写光标，我方的每帧纠正也就不需要了（第 2 处改动）。
                // SetCursorEnabledOverride 幂等：只有标志真的变化时才动作。
                try
                {
                    GameManager gm0 = GameManager.Instance;
                    if (gm0 != null && !s_cursorOverrideOn)
                    {
                        gm0.SetCursorEnabledOverride(true, true);   // 第二参 true = 光标可见
                        s_cursorOverrideOn = true;
                    }
                }
                catch (Exception ce) { XinLog.Warn(" 打开光标 override 失败：" + ce.Message); }
                // v2.3.13：面板打开即灌一次旋钮真值，之后绘制期只读缓存
                try { Hub.Perf.PerfRuntime.FillPrefCache(); }
                catch (Exception pe) { XinLog.Warn(" 旋钮缓存填充失败：" + pe.Message); }
                // 反向同步（v1.9.4）：面板每次打开时，把小地图的**真实**运行时状态拉回 2_Hub.cfg。
                // 只在目标 DLL 真的读得到的时候才拉 —— TryGetMiniMap 返回 false 表示"读不到"，
                // 这时保持 2_Hub.cfg 原值，不能把「DLL 没装」误判成「功能被关了」。
                // 值相同就什么都不做（不写盘），保证零额外开销。
                bool mmOn;
                if (UiSwitch.TryGetMiniMap(out mmOn) && mmOn != HubCfg.UIMiniMap)
                {
                    HubCfg.UIMiniMap = mmOn;
                    HubCfg.Save();
                    XinLog.Info(" 小地图开关已按实际状态同步：" + (mmOn ? "开" : "关") + "（来源：AlwaysMiniMap 运行时状态）");
                }
                if (p != null)
                {
                    // 记录攻击开关原值，面板期间强制关掉；主闸门是 Patch_Hub_FreezePlayerMove
                    savedAllowPlayerInput = (p.moveController != null && p.moveController.bAllowPlayerInput);
                    if (p.moveController != null)
                    {
                        p.moveController.bAllowPlayerInput = false;
                        p.moveController.isAutorun = false;
                    }
                    p.ClearMovementInputs();
                }
            }
            else
            {
                // v2.3.9.2：先撤 override（把光标交回引擎管），再按打开前的值还原锁定状态。
                try
                {
                    GameManager gm1 = GameManager.Instance;
                    if (gm1 != null && s_cursorOverrideOn)
                    {
                        gm1.SetCursorEnabledOverride(false, false);
                        s_cursorOverrideOn = false;
                    }
                }
                catch (Exception ce) { XinLog.Warn(" 关闭光标 override 失败：" + ce.Message); }
                vp_Utility.LockCursor = savedCursorLocked;
                if (p != null && p.moveController != null) p.moveController.bAllowPlayerInput = savedAllowPlayerInput;
            }
            XinLog.Info(" " + (open ? "面板已打开：光标已弹出、视角已锁定、移动/攻击/交互已全部冻结"
                                     : "面板已关闭：已恢复鼠标锁定与全部输入")
                    + "；接管落点 EntityPlayerLocal.MoveByInput + PlayerMoveController.Update "
                    + (p != null ? "已生效" : "等待玩家就绪"));
        }
        catch (Exception e)
        {
            XinLog.Err(" 切换面板输入模式失败: " + e.Message);
        }
    }

    // 绘制入口

    // —— 面板性能诊断（v2.3.9.2：把 2026-10-29 的「临时计时」改成可开关的常驻诊断）——
    // 设计红线：OnGUI 每个 GUI 事件都会被调一次（鼠标一动，事件数 > 帧数），所以诊断本身
    // 绝不能引入分配 —— 全部是 int 计数与一次加法，只有每 60 秒那一行才 string.Format 一次。
    // 关掉（2_Hub.cfg：性能诊断=false）时，OnGUI 里只剩一次 bool 判断。
    private static readonly System.Diagnostics.Stopwatch s_sw = new System.Diagnostics.Stopwatch();
    private static int s_guiCalls, s_guiLayout, s_guiRepaint, s_guiMouse, s_guiScroll, s_guiKey, s_guiOther;
    private static double s_guiMs, s_overlayMs, s_pageMs;
    private static int s_frameCur = -1, s_frameCalls, s_frames, s_callsSum, s_callsMax;
    private static float s_perfLogAt;
    private static int s_gcAt;

    /// <summary>记一次 OnGUI 调用：按 Event.current.type 分类，并用 Time.frameCount 归帧
    /// （算出「每帧 OnGUI 被调几次」——鼠标移动时这个数会明显大于 1，那正是卡顿的放大器）。</summary>
    private static void PerfCount(EventType et)
    {
        s_guiCalls++;
        if (et == EventType.Layout) s_guiLayout++;
        else if (et == EventType.Repaint) s_guiRepaint++;
        else if (et == EventType.MouseDown || et == EventType.MouseUp || et == EventType.MouseDrag) s_guiMouse++;
        else if (et == EventType.ScrollWheel) s_guiScroll++;
        else if (et == EventType.KeyDown || et == EventType.KeyUp) s_guiKey++;
        else s_guiOther++;

        int fc = Time.frameCount;
        if (fc != s_frameCur)
        {
            if (s_frameCur >= 0)
            {
                s_frames++;
                s_callsSum += s_frameCalls;
                if (s_frameCalls > s_callsMax) s_callsMax = s_frameCalls;
            }
            s_frameCur = fc;
            s_frameCalls = 0;
        }
        s_frameCalls++;
    }

    private static void PerfMark(double ms) { s_guiMs += ms; }

    /// <summary>每 60 秒一行汇总（force=true 用于「关面板时补一行」，短测试也能拿到数据）。
    /// 格式固定成一行，方便 grep 与对贴：
    /// [PERF] open=1 fps=59.8 ms=16.7 ongui/frame=3.20 max=6 layout=1.00 repaint=1.00 mouse=1.10 ...</summary>
    private static void PerfMaybeLog(bool force)
    {
        float now = Time.unscaledTime;
        if (s_perfLogAt <= 0f) { s_perfLogAt = now + 60f; s_gcAt = GC.CollectionCount(0); return; }
        if (!force && now < s_perfLogAt) return;
        if (s_frames <= 0) { s_perfLogAt = now + 60f; return; }
        s_perfLogAt = now + 60f;

        float inv = 1f / s_frames;
        int gcNow = GC.CollectionCount(0);
        float guiAvg, guiLogic, guiPaint;
        int guiPeak;
        Hub.Perf.PerfStats.Take(out guiAvg, out guiPeak, out guiLogic, out guiPaint);
        UnityEngine.Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "[PERF] open={0} fps={1:F1} ms={2:F1} ongui/frame={3:F2} max={4} layout={5:F2} repaint={6:F2} mouse={7:F2} scroll={8:F2} key={9:F2} other={10:F2} frames={11} guiMs={12:F1} overlayMs={13:F1} pageMs={14:F1} gc0={15} guiCalls={16:F1} guiCallsPerEvent={17} guiLogic={18:F1} guiPaint={19:F1}",
            HubCfg.ShowPanel ? 1 : 0,
            Hub.Perf.PerfStats.Fps, Hub.Perf.PerfStats.AvgMs,
            s_callsSum * inv, s_callsMax,
            s_guiLayout * inv, s_guiRepaint * inv, s_guiMouse * inv, s_guiScroll * inv, s_guiKey * inv, s_guiOther * inv,
            s_frames, s_guiMs, s_overlayMs, s_pageMs, gcNow - s_gcAt, guiAvg, guiPeak, guiLogic, guiPaint));

        s_guiCalls = 0; s_guiLayout = 0; s_guiRepaint = 0; s_guiMouse = 0; s_guiScroll = 0; s_guiKey = 0; s_guiOther = 0;
        s_guiMs = 0; s_overlayMs = 0; s_pageMs = 0;
        s_frames = 0; s_callsSum = 0; s_callsMax = 0; s_gcAt = gcNow;
    }

    // —— v2.3.9.2：光标抖动诊断（帧率正常、光标抖 ⇒ 先量「每秒纠正几次」）——
    // 为什么单独一套计数：帧率条不变说明主线程没有变慢，剩下唯一能"帧率不掉却看得见"的
    // 就是系统光标状态被高频翻转。这里量三件事，全部是整数：
    //   ① 「纠正」= 每秒读到 LockCursor 仍为真的次数。**修完应恒为 0** —— 不再有每帧写入，也不该再被锁回去；
    //   ② Cursor.lockState 每秒实际变值几次（0 = 没人来回写，>0 就是有人在抢）；
    //   ③ Cursor.visible 每秒实际变值几次（软光标/系统光标切换的痕迹）。
    private static int s_curFrame = -1;
    private static int s_curFixes, s_curLockChg, s_curVisChg, s_curFrames;
    private static int s_curLastLock = -1, s_curLastVis = -1;
    private static float s_curWin, s_curLogAt;

    /// <summary>每帧只取一次系统光标状态（Cursor.lockState/visible 是原生读，取一次就够）。</summary>
    private static void CursorSample(bool corrected)
    {
        if (corrected) s_curFixes++;
        int fc = Time.frameCount;
        if (fc == s_curFrame) return;
        s_curFrame = fc;
        s_curFrames++;
        int lockNow = (int)UnityEngine.Cursor.lockState;
        int visNow = UnityEngine.Cursor.visible ? 1 : 0;
        if (s_curLastLock >= 0 && lockNow != s_curLastLock) s_curLockChg++;
        if (s_curLastVis >= 0 && visNow != s_curLastVis) s_curVisChg++;
        s_curLastLock = lockNow;
        s_curLastVis = visNow;
    }

    /// <summary>每 60 秒（或关面板时）一行，数值已折算成"每秒"：
    /// [CURSOR] open=1 每秒纠正=60 lockState变=120 visible变=60 now=None visible=1 frames=600 secs=60.0</summary>
    private static void CursorLog(bool force)
    {
        float now = Time.unscaledTime;
        if (s_curLogAt <= 0f) { s_curLogAt = now + 60f; s_curWin = now; return; }
        if (!force && now < s_curLogAt) return;
        float secs = now - s_curWin;
        if (s_curFrames <= 0 || secs <= 0.1f) { s_curLogAt = now + 60f; s_curWin = now; return; }
        s_curLogAt = now + 60f;
        s_curWin = now;

        float k = 1f / secs;
        UnityEngine.Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "[CURSOR] open={0} 每秒纠正={1:F0} lockState变={2:F0} visible变={3:F0} now={4} visible={5} frames={6} secs={7:F1}",
            HubCfg.ShowPanel ? 1 : 0,
            s_curFixes * k, s_curLockChg * k, s_curVisChg * k,
            UnityEngine.Cursor.lockState, UnityEngine.Cursor.visible ? 1 : 0,
            s_curFrames, secs));

        s_curFixes = 0; s_curLockChg = 0; s_curVisChg = 0; s_curFrames = 0;
    }

    private void OnGUI()
    {
        if (!HubCfg.Enabled) return;

        // v2.3.9.2：诊断可关；关掉时连秒表都不启（只剩这一次 bool 判断）
        bool diag = HubCfg.PerfDiag;
        if (diag)
        {
            PerfCount((Event.current != null) ? Event.current.type : EventType.Ignore);
            s_sw.Reset();
            s_sw.Start();
        }

        // —— v1.8.1 · Bug1 帧率：关闭状态下 Layout 阶段整帧跳过 ——
        // IMGUI 每帧会把 OnGUI 调用至少两次（Layout + Repaint），有输入事件时更多。
        // 本面板全部用固定 Rect 绘制，Layout 阶段对 GUI.DrawTexture / GUI.Label /
        // GUI.Box 没有任何作用（那是 GUILayout 才需要的自动排版），跳过它可省掉
        // 约一半的控件遍历与样式查表开销。
        //
        // ⚠ v1.9.0 修正：**面板打开时不能跳过 Layout**。
        // v1.9.0 把命中判定换成了原生控件（HubUi.Click → GUI.Button），而原生控件
        // 依赖 Layout 阶段按调用顺序分配 controlID；Layout 被跳过会让 hotControl
        // 序列与 Repaint 阶段对不上，表现为「按下去没反应 / 要点两下」。
        // 因此这里的条件加上 `面板未打开且淡入已归零` —— 关闭状态仍然整帧跳过，
        // v1.8.0/v1.8.1 的「关闭零开销」验收项不受影响。
        // 2026-10-29 卡顿根因：IMGUI 每个输入事件都会把 OnGUI 完整调一遍，鼠标移动每秒产生
        // 几十个 MouseMove 事件 —— 面板打开时每个事件都跑完整套绘制，而非 Repaint 事件里
        // GUI.DrawTexture / GUI.Label 本来就是空操作，等于纯烧 CPU（表现就是"鼠标一动就卡"）。
        // 非 Repaint 事件里 GUI.DrawTexture / GUI.Label 本来就是空操作 —— 跳过整个绘制。
        if (Event.current != null)
        {
            EventType et = Event.current.type;
            bool needDraw = et == EventType.Repaint || et == EventType.Layout
                         || et == EventType.MouseDown || et == EventType.MouseUp
                         || et == EventType.MouseDrag || et == EventType.ScrollWheel
                         || et == EventType.KeyDown || et == EventType.KeyUp;
            if (!needDraw) { if (diag) PerfMark(s_sw.Elapsed.TotalMilliseconds); return; }
        }

        if (Event.current != null && Event.current.type == EventType.Layout
            && !HubCfg.ShowPanel && _fade <= 0.01f) return;

        // 帧率叠加条是常驻 HUD：面板关着也要显示（原 ULPerfTuner 的叠加条搬到这里）
        long _ov0 = diag ? s_sw.ElapsedTicks : 0L;
        Hub.Perf.PerfHost.DrawOverlayGUI();
        if (diag) s_overlayMs += (s_sw.ElapsedTicks - _ov0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        // 关闭状态零开销：面板没开且淡入已归零 → 一行都不画（v1.8.0 验收要求）
        if (!HubCfg.ShowPanel && _fade <= 0.01f) return;

        HubUi.Begin();
        HubUi.BeginFieldPass();   // v2.4.0 Bug4：每帧重建输入字段 Tab 焦点环
        try
        {
            Rect panel = HubUi.PanelRect();
            // 打开：最低 25% 不透明起步，避免"闪一下空白"；关闭：按 _fade 真淡出（OnGUI 早退条件会等它归零）
            float a = HubCfg.ShowPanel ? Mathf.Max(0.25f, _fade) : Mathf.Clamp01(_fade);

            // 面板底：深色半透明 + 描边
            // v2.9.0：面板 18 圆角 + 圆角描边（RoundBorder = 底色在内、描边在外，无双层加深）
            HubUi.RoundBorder(panel, 18, new Color(HubUi.Line.r, HubUi.Line.g, HubUi.Line.b, a), 1f,
                              new Color(HubUi.BgPanel.r, HubUi.BgPanel.g, HubUi.BgPanel.b, HubUi.BgPanel.a * a));

            float px = panel.x + HubUi.Pad;
            float pw = panel.width - HubUi.Pad * 2f;

            DrawHeader(panel, px, pw, a);

            // v1.10.0：页签从顶部横排改为**左侧竖排**（导航收进左栏，右侧整块留给内容区）
            float tabTop = panel.y + HubUi.TitleH + 14f;
            DrawTabColumn(px, tabTop, a);

            // 内容区：左侧让出 TabColW + 间距；纵向从页签顶部起算（页签不再吃一整行高度）
            float contentX = px + HubUi.TabColW + 18f;
            float contentW = pw - HubUi.TabColW - 18f;
            float contentY = tabTop - 2f;
            float contentH = panel.yMax - 56f - contentY;
            Rect content = new Rect(contentX, contentY, Mathf.Max(160f, contentW), Mathf.Max(40f, contentH));

            // v2.3.4：_tab 存的是显示序，分发给按页面编号走（见 TabLabels / TabOrder 的注释）
            int page = PageOf(_tab);
            // v2.3.13：切页签让旋钮缓存作废；进性能页先灌一次 —— 绘制期只读字典，不再逐项 GamePrefs.GetObject
            if (page != _perfPageSeen)
            {
                _perfPageSeen = page;
                Hub.Perf.PerfRuntime.InvalidateCache();
                if (page == 1) Hub.Perf.PerfRuntime.FillPrefCache();
            }
            // v2.3.9：切到别的页签时把取出弹窗收掉（它只属于仓库网络页，页面编号 4）
            if (page != 4 && _snTakeDlgOpen) CloseSnTakeDialog();
            long _pg0 = diag ? s_sw.ElapsedTicks : 0L;
            if (page == 0) DrawSwitchesAndKeys(content);
            else if (page == 1)
            {
                // 只统计性能页签绘制路径的 GUI.* 次数（诊断关闭时 On=false，零开销）
                Hub.Perf.PerfStats.On = HubCfg.PerfDiag;
                try
                {
                    Hub.Perf.PerfStats.BeginEvent(Event.current != null && Event.current.type == EventType.Repaint);
                    DrawPerf(content);
                    Hub.Perf.PerfStats.EndEvent();
                }
                finally { Hub.Perf.PerfStats.On = false; }   // DrawPerf 抛异常也不许把 On 留成 true
            }
            else if (page == 2) DrawCareer(content);
            else if (page == 3) DrawBank(content);
            else if (page == 4) DrawStorageNet(content);
            else if (page == 5) DrawAudio(content);
            else if (page == 6) DrawLogPage(content);   // 2026-11-20 新增「日志」页（页面编号 6 = 现有最大 +1）
            else if (page == 7) DrawWaystoneTab(content);  // v2.9.6：传送网络（provider = ULWaystone.WaystoneHubApi）
            else if (page == 8) DrawCompassTab(content);   // v2.9.6：矿脉指南针（provider = XinCompass.CompassHubApi）
            else if (page == 9) DrawPetTab(content);       // v2.9.9：宠物护卫（provider = XinBloodMoonCareer.BloodMoonCareerApi）
            if (diag) s_pageMs += (s_sw.ElapsedTicks - _pg0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

            DrawFooter(panel, px, pw, a);
        }
        catch (Exception e)
        {
            XinLog.Err(" 面板绘制出错: " + e.Message);
        }
        finally
        {
            HubUi.End();
            if (diag) { PerfMark(s_sw.Elapsed.TotalMilliseconds); PerfMaybeLog(false); }
        }
    }

    /// <summary>标题栏：产品名 + 作者与版本 + 右上关闭按钮。</summary>
    private void DrawHeader(Rect panel, float px, float pw, float a)
    {
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        // v2.9.12：标题按实测宽度排布，副标题（签名 + 版本）紧跟其后，不再用固定 96px 偏移（96 小于标题实宽 ⇒ 签名被「控制中心」压住）
        float titleW = HubUi.MeasureTitle("控制中心");
        HubUi.Title(new Rect(px, panel.y + 14f, titleW + HubUi.Len(2f), HubUi.Len(30f)), "控制中心");
        float statX = panel.xMax - HubUi.Pad - 340f;
        float subX = px + titleW + HubUi.Len(12f);
        float subW = Mathf.Max(HubUi.Len(60f), statX - subX - HubUi.Len(8f));
        HubUi.Small(new Rect(subX, panel.y + 22f, subW, 18f), TitleSub);
        if (cached != null)
        {
            int cft = 0;
            foreach (HotkeyEntry e in cached) if (e.Conflict) cft++;
            if (_statCount != cached.Count || _statConflict != cft)
            {
                _statCount = cached.Count;
                _statConflict = cft;
                _statText = "热键 " + cached.Count + " 项" + (cft > 0 ? "，冲突 " + cft + " 项" : "，无冲突");
            }
            HubUi.Small(new Rect(panel.xMax - HubUi.Pad - 340f, panel.y + 22f, 250f, 18f), _statText);
        }
        GUI.color = old;

        Rect closeR = new Rect(panel.xMax - HubUi.Pad - 26f, panel.y + 14f, 26f, 26f);
        if (HubUi.Button(closeR, "×", false))
        {
            HubCfg.ShowPanel = false;
        }
    }

    /// <summary>
    /// v1.10.0：左侧竖排页签列 + 右侧竖分隔线（替代原来的顶部横排页签行）。
    /// 沿用 v1.9.0 的命中修法：一律走 HubUi.TabsVertical 里的原生 GUI.Button，
    /// 每个页签都无条件调用以保住 controlID 序列，只在返回值上过滤「当前页不响应」。
    /// </summary>
    private void DrawTabColumn(float x, float y, float a)
    {
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        if (_tab < 0) _tab = Mathf.Clamp(HubCfg.UiTab, 0, Mathf.Min(TabLabels.Length, TabOrder.Length) - 1);   // 恢复上次页签（v2.9.11：旧存档 UiTab 越界一律夹回显示序合法范围）
        // 页签列视口：从页签顶部一直延伸到面板 footer 之上，高度固定（不随页签数量变化），
        // 页签多到装不下时由 TabsVertical 内部的 ScrollView 提供滚轮下滑。
        float colH = Mathf.Max(80f, HubUi.PanelH - HubUi.TitleH - 14f - 56f);
        // v2.9.7：页签改成「圆形 + 图案」（圆直径 42，行高 57.5 与 gap 7.5 不变，列宽 220 不变）。
        //         图标语义见 ui\HubIcons.cs 头部注释；TabIconKinds 按页签序号排，与 TabLabels 等长。
        int picked = HubUi.TabsVertical(new Rect(x, y, HubUi.TabColW, colH),
                                        _tab, TabLabels, HubUi.TabRowH, HubUi.TabRowGap, ref _scrollTabs,
                                        TabIconKinds, 42f);
        if (picked != _tab)
        {
            _tab = picked;
            HubCfg.UiTab = picked;      // 记住上次页签（2_Hub.cfg 新增键，追加不覆盖旧键）
            HubUi.ClearEdit();          // v2.3.20：换页签必须清掉编辑态
            HubCfg.Save();
        }
        GUI.color = old;

        // 竖向分隔线：把左栏导航与右侧内容区分开
        float lineH = Mathf.Max(40f, colH + 8f);
        HubUi.Fill(new Rect(x + HubUi.TabColW + 9f, y - 6f, 1f, lineH),
                   new Color(HubUi.Line.r, HubUi.Line.g, HubUi.Line.b, a * 0.9f));
    }

    /// <summary>v2.9.6：本组件实例（Patch_Hub_PlayerUpdate 挂载时登记），供 HubApi.RequestTab 改实例字段 _tab。</summary>
    internal static HubRenderer s_inst;

    // ===== v2.9.9：宠物护卫页（页面编号 9）=====
    // 指南：Specs\ui_style_guide.md（色板只取 HubUi 现役令牌、网格 4、圆角 18/13/8/4、动效 0.15s）。
    // 数据：一律反射 XinBloodMoonCareer 的 BloodMoonCareerApi（见下方 PetBridge），只走 string[]/bool 通道，
    //       每条 10 段：entityId|name|species|tier|loyalty|kills|standby|lost|health|maxHealth（契约冻结，顺序不可改）。
    private const string PetMissing = "未检测到 血月激励与宠物（XinBloodMoonCareer）";
    private const float PetCardH = 116f;   // 卡片高（设计 px，绘制时经 HubUi.Len 缩放）
    private const float PetCardGap = 8f;   // 卡间距（风格指南 §2 间距只从 4/6/8/12/18/22.5 取）

    /// <summary>BloodMoonCareerApi 的只读反射桥；模块缺席时全部返回 null/ false，绝不抛异常。</summary>
    internal static class PetBridge
    {
        static System.Type _t;
        static bool _hasToggle;

        // 与 BloodMoonBridge 同口径：只在成功时缓存，失败下次重试（Hub 可能先于 BepInEx 插件加载）。
        internal static System.Type T
        {
            get
            {
                if (_t == null)
                {
                    try
                    {
                        if (BloodMoonBridge._t == null) _t = System.Type.GetType("BloodMoonCareerApi, XinBloodMoonCareer", false);
                        else _t = BloodMoonBridge._t;
                    }
                    catch { _t = null; }
                }
                return _t;
            }
        }

        public static void Ensure() { /* T 自带懒加载，这里只是语义化的准备点 */ }

        public static bool Available { get { return T != null; } }

        public static string[] Rows()
        {
            try
            {
                System.Type t = T;
                if (t == null) return null;
                // v2.9.9：方法名跨段拼出（"GetPet" + "Rows"），防两段写法被编译器共用驻留后串首字符被置换
                System.Reflection.MethodInfo mi = t.GetMethod("GetPet" + "Rows", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (mi == null) return null;
                return mi.Invoke(null, null) as string[];
            }
            catch { return null; }
        }

        public static bool ToggleStandby(int entityId)
        {
            try
            {
                System.Type t = T;
                if (t == null) return false;
                System.Reflection.MethodInfo mi = t.GetMethod("Toggle" + "Standby", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (mi == null) return false;
                if (!_hasToggle) { _hasToggle = mi.GetParameters().Length == 1 && mi.GetParameters()[0].ParameterType == typeof(int) && mi.ReturnType == typeof(bool); }
                if (!_hasToggle) return false;
                object r = mi.Invoke(null, new object[] { entityId });
                return r is bool && (bool)r;
            }
            catch { return false; }
        }
    }

    /// <summary>一条宠物行（解析 GetPetRows 的单行；坏行由 TryParseRow 直接丢弃）。</summary>
    private struct PetRow
    {
        public int Id;
        public string Name;
        public string Species;
        public string Tier;
        public int Loyalty;
        public int Kills;
        public bool Standby;
        public bool Lost;
        public int Health;
        public int MaxHealth;
        public bool HealthLoaded { get { return MaxHealth > 0 && Health >= 0; } }
    }

    /// <summary>解析一行 10 段；段数不符或 entityId 非数字即丢弃（不抛异常、不改契约顺序）。</summary>
    private static bool TryParsePetRow(string line, out PetRow row)
    {
        row = default(PetRow);
        if (string.IsNullOrEmpty(line)) return false;
        string[] p = line.Split('|');
        if (p.Length != 10) return false;
        if (!int.TryParse(p[0], out row.Id)) return false;
        row.Name = string.IsNullOrEmpty(p[1]) ? ("实体 " + row.Id) : p[1];
        row.Species = p[2] ?? string.Empty;
        row.Tier = p[3] ?? string.Empty;
        int.TryParse(p[4], out row.Loyalty);
        int.TryParse(p[5], out row.Kills);
        row.Standby = p[6] == "1";
        row.Lost = p[7] == "1";
        int.TryParse(p[8], out row.Health);
        int.TryParse(p[9], out row.MaxHealth);
        return true;
    }



    /// <summary>v2.9.7：待切页签（显示序）。RequestTab 在组件未挂载时只存这里，挂载后由 Update 消费一次。</summary>
    private static int s_pendingTab = -1;

    /// <summary>v2.9.7：还有没有没落地的待切页签（挂载登记处与 Update 都用它判断）。</summary>
    internal static bool HasPendingTab { get { return s_pendingTab >= 0; } }

    /// <summary>v2.9.7：取走待切页签；没有就原样返回 current（挂载登记与 Update 共用）。</summary>
    internal static int ConsumePendingTab(int current)
    {
        if (s_pendingTab < 0) return current;
        int t = s_pendingTab;
        s_pendingTab = -1;
        return t;
    }

    /// <summary>v2.9.6：对外公开入口（HubApi.RequestTab 的实现）—— 打开面板并切到指定页签。</summary>
    internal static void RequestTab(string id)
    {
        HubCfg.ShowPanel = true;       // 打开面板（Update 里据此收割光标 / 冻结输入）
        if (string.IsNullOrEmpty(id)) return;
        int want = -1;
        if (id == "waystone") want = 7;
        else if (id == "compass") want = 8;
        if (want < 0) return;          // 未知 id：只开面板，不乱切页签
        for (int i = 0; i < TabOrder.Length; i++)
        {
            if (TabOrder[i] != want) continue;
            // v2.9.7：组件还没挂载（s_inst == null）时把显示序存进待切队列，等 Hub.cs:4888 登记后消费，
            //         保证「先调 RequestTab、后挂载」也能落到目标页（B 类根因之二）。
            if (s_inst != null) { s_inst._tab = i; s_pendingTab = -1; }
            else s_pendingTab = i;
            HubCfg.UiTab = i;
            HubUi.ClearEdit();
            return;
        }
    }

    /// <summary>底部：关闭按钮 + 键位提示。</summary>
    private void DrawFooter(Rect panel, float px, float pw, float a)
    {
        float by = panel.yMax - 44f;
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        if (HubUi.Button(new Rect(px, by, 84f, 30f), "刷新", false)) Refresh();
        if (HubUi.Button(new Rect(px + 92f, by, 84f, 30f), "关闭", true)) HubCfg.ShowPanel = false;
        if (_footerText == null || _footerKey != HubCfg.PanelKey)
        {
            _footerKey = HubCfg.PanelKey;
            _footerText = "面板热键 " + HubCfg.PanelKey + "　ESC 关闭";
        }
        HubUi.Small(new Rect(px + 190f, by + 6f, pw - 190f, 18f), _footerText);
        GUI.color = old;
    }
    // ── 页签 5 · 音量（v2.7.2：滑条已接声音，02-006_XinAudioMix 读同一份 cfg 做热加载）──────
    private static string s_audioDrag;      // 正在拖动的滑条 id（null = 没在拖）

    private void DrawAudio(Rect view)
    {
        // v2.7.3：整页套 BeginScroll —— 此前漏套，0 基准坐标会落到面板原点、压到左侧页签列。
        // 内容块在可用宽度里居中：blockW = min(availW, 760)，左右留白相等。
        float availW = view.width - HubUi.ScrollbarW;
        float blockW = Mathf.Min(availW, 760f);
        float x = Mathf.Max(0f, (availW - blockW) * 0.5f);
        float y = 2f;

        // v2.8.3：设计原则「不写成段文字」—— 原来的 70 字说明整段删掉，只在页顶留一条 ≤20 字提示。
        // 分段口径不变：组标题 28 / 提示 22 / 7 行滑条 ×44 / 间距 10 / 按钮 30 / 落点 24。
        string audioHint = "拖动即时生效，松手保存";
        // v2.9.5：细分控件按当前模式计高（整类再加一条小字说明），总高每帧现算，滚动条范围才准
        float totalH = HubUi.Len(28f) + HubUi.Len(22f) + 7f * HubUi.Len(44f) + HubUi.Len(10f) + HubUi.Len(30f) + HubUi.Len(24f)
            + SubRowsHeight()
            + HubUi.Len(22f);   // 底部一行：细分写入结果（AudioSubUi.LastMessage）
        Hub.Audio.AudioSubUi.Refresh();   // 进页面或 cfg mtime 变了才重读，每帧不读盘
        _scrollAudio = HubUi.BeginScroll(view, _scrollAudio, totalH);
        try
        {

        HubUi.Group(new Rect(x, y, blockW, 20f), "各通道音量（已接）");
        y += HubUi.Len(28f);
        HubUi.Small(new Rect(x, y, blockW, 18f), audioHint);
        y += HubUi.Len(22f);

        // v2.9.5：爆炸/枪声/丧尸/载具 4 个大类带「细分」二级开关 + 小类滑条（环境/音乐/UI 无小类，不做细分 UI）。
        // 互斥语义：模式=整类 ⇒ 大类可拖、小类行显示「继承大类」；模式=细分 ⇒ 大类变灰只显示「单独区分」、小类各自可拖。
        y = AudioSliderRow(x, y, blockW, "爆炸", "爆炸", AudioMixCfg.Explosion,
            delegate(int v) { AudioMixCfg.Explosion = v; }, Hub.Audio.AudioSubUi.Explosion);
        y = AudioSliderRow(x, y, blockW, "枪声", "枪声", AudioMixCfg.Gunfire,
            delegate(int v) { AudioMixCfg.Gunfire = v; }, Hub.Audio.AudioSubUi.Gunfire);
        y = AudioSliderRow(x, y, blockW, "丧尸", "丧尸", AudioMixCfg.Zombie,
            delegate(int v) { AudioMixCfg.Zombie = v; }, Hub.Audio.AudioSubUi.Zombie);
        y = AudioSliderRow(x, y, blockW, "环境", "环境", AudioMixCfg.Ambience,
            delegate(int v) { AudioMixCfg.Ambience = v; }, null);
        y = AudioSliderRow(x, y, blockW, "UI", "UI", AudioMixCfg.Ui,
            delegate(int v) { AudioMixCfg.Ui = v; }, null);
        y = AudioSliderRow(x, y, blockW, "载具", "载具", AudioMixCfg.Vehicle,
            delegate(int v) { AudioMixCfg.Vehicle = v; }, Hub.Audio.AudioSubUi.Vehicle);
        y = AudioSliderRow(x, y, blockW, "音乐", "音乐", AudioMixCfg.Music,
            delegate(int v) { AudioMixCfg.Music = v; }, null);

        y += HubUi.Len(10f);
        if (HubUi.Button(new Rect(x, y, 132f, 30f), "全部恢复 100%", false))
        {
            AudioMixCfg.Explosion = AudioMixCfg.Gunfire = AudioMixCfg.Zombie = 100;
            AudioMixCfg.Ambience = AudioMixCfg.Ui = AudioMixCfg.Vehicle = AudioMixCfg.Music = 100;
            AudioMixCfg.Save();
            XinLog.Info(" 音量已全部恢复 100%（环境/音乐写回基准，其余通道恢复原音量）");
        }
        HubUi.Small(new Rect(x + 146f, y + 6f, blockW - 146f, 18f), "配置落点：模组根目录 9_audio_mix.cfg（UTF-8 BOM）");
        y += HubUi.Len(24f);
        if (!string.IsNullOrEmpty(Hub.Audio.AudioSubUi.LastMessage))
            HubUi.Small(new Rect(x, y, blockW, 18f), "细分：" + Hub.Audio.AudioSubUi.LastMessage);
        }
        finally
        {
            HubUi.EndScroll();   // hub-fix：与 BeginScroll 配对
        }
    }

    /// <summary>
    /// v2.8.0：一行滑条 —— 圆角细轨道 + 左侧 Accent 填充条 + 圆形把手 + 右侧右对齐百分比。
    ///
    /// 拖动链路（自建 dragId，与 GUI.hotControl 等价；**刻意不碰 GUI.hotControl**：本页套在
    /// BeginScrollView 里，抢 hotControl 会把滚动条自身的拖动一起掐掉）：
    ///   · MouseDown 落在轨道列 ⇒ 记下 dragId、立即按落点定值、e.Use()；
    ///   · MouseDrag 期间（指针拖出轨道、拖出整行甚至拖出面板都继续跟）⇒ 只改内存与视觉，**不写盘**；
    ///   · MouseUp ⇒ 收尾定值、清 dragId、**只在这一处 AudioMixCfg.Save()**（原先 MouseDown 也写，
    ///     一次拖动几十次落盘正是卡顿源）；松手 0.5 秒内 02-006_XinAudioMix 会热载新值。
    /// 取值步进 1、范围 0..100（由 AudioValueFrom 夹紧，拖出轨道两端即钉在 0/100）。
    /// </summary>
    private float AudioSliderRow(float x, float y, float w, string label, string id, int value, Action<int> set,
                                Hub.Audio.AudioSubUi.Group subs = null)
    {
        // v2.9.7：行内四区布局（学名见下，全部是 * HubUi.LS 的缩放常量）：
        //   名称区 nameW=160 | 轨道 trackW=弹性余量 | 百分比 pctW=70 | 细分开关 swW=48（只有带子类的大类行才有）
        //   算式：trackW = w - nameW - pctW - swW(有开关时) - 4*gap，且 gap=8
        //   ⇒ track.x = x + nameW + gap、track.xMax = track.x + trackW = x + w - pctW - swW - 3*gap
        //     pct.x = track.xMax + gap、sw.x = pct.xMax + gap、sw.xMax = x + w - gap ≤ x + w 恒成立
        //   左侧原来就有 200 的槽给名字（track.x = x + Len(200f)），这里把名字画进 Rect(x+16,y+8,160,22)。
        const float rowH = 44f * HubUi.LS;   // v2.8.9：行高随字号同步放大
        float gap = HubUi.Len(8f);
        float nameW = HubUi.Len(160f);
        float pctW = HubUi.Len(70f);
        // v2.9.10：swW 按内容实测 —— 开关本体 Len(18) + Len(4) 间距 +「细分」实测宽，取整到 4 的倍数
        //   （原来写死 48，而「细分」小字槽只有 Len(22)，折成竖排两行）
        float glyphW = HubUi.MeasureSmall("细分");
        float swW = (float)Mathf.CeilToInt((HubUi.Len(36f) + HubUi.Len(6f) + glyphW) / 4f) * 4f;   // v2.9.15：可见开关 18→36 宽（原 18×22 是竖立矩形，把手 16 直接溢出轨道）
        bool hasSwitch = subs != null && subs.HasSubs;
        float tailW = pctW + (hasSwitch ? swW + gap : 0f);
        float trackW = w - nameW - tailW - 3f * gap;
        if (hasSwitch && trackW < HubUi.Len(120f))
        {
            // 加宽开关后轨道不够了：按 Lead 口径压 nameW（160 → 136 → 120），轨道始终 ≥ Len(120)
            float deficit = HubUi.Len(120f) - trackW;
            nameW = Mathf.Max(HubUi.Len(120f), HubUi.Len(160f) - (float)Mathf.CeilToInt(deficit / 8f) * 8f);   // 按 8 的网格阶梯下压（160 → 136 → 120）
        }
        trackW = Mathf.Max(HubUi.Len(120f), trackW);
        Rect row = new Rect(x, y, w, rowH - 8f);
        Rect track = new Rect(x + nameW + gap, y + HubUi.Len(11f), trackW, HubUi.Len(14f));
        // v2.9.5：细分模式下大类滑条不生效（引擎按小类取值），整行变灰且不响应拖动
        bool dim = subs != null && subs.Sub;
        bool hover = !dim && HubUi.Hover(row);
        bool dragging = !dim && (s_audioDrag == id);

        // 行底板：圆角 + hover/拖动时描边提亮
        HubUi.RoundBox(row, HubUi.RadiusMd, (hover || dragging) ? HubUi.BgRowHover : (dim ? HubUi.BgRowOff : HubUi.BgRow),
                       dragging ? HubUi.Accent : (hover ? HubUi.Line : Color.clear), 1f);

        // 轨道：圆角细条；hover/拖动时底色轻微提亮 + 亮描边
        HubUi.RoundBox(track, HubUi.RadiusSm,
                       (hover || dragging) ? HubUi.Lift(HubUi.BgTrack, 0.18f) : HubUi.BgTrack,
                       (hover || dragging) ? HubUi.Line : Color.clear, 1f);

        // 左侧填充条：宽度 = 值百分比
        float ratio = Mathf.Clamp01(value / 100f);
        float fillW = track.width * ratio;
        if (fillW > 1f)
            HubUi.Round(new Rect(track.x, track.y, fillW, track.height), HubUi.RadiusSm, HubUi.Accent);

        // 圆形把手：hover 1.15×，拖动 1.25×，拖动时加 2px Accent 外描边
        float d = (dragging ? 27.5f : (hover ? 25.3f : 22f)) * HubUi.LS;
        Rect handle = new Rect(track.x + fillW - d * 0.5f, track.center.y - d * 0.5f, d, d);
        HubUi.Disc(handle, dragging ? Color.white : HubUi.Text, dragging ? HubUi.Accent : Color.clear, dragging ? 2f : 0f);


        if (dim) { Color oldc = GUI.color; GUI.color = HubUi.TextFaint; HubUi.Small(new Rect(x + HubUi.Len(16f), y + HubUi.Len(8f), nameW - HubUi.Len(8f), 22f), label); GUI.color = oldc; }
        else HubUi.Small(new Rect(x + HubUi.Len(16f), y + HubUi.Len(8f), nameW - HubUi.Len(8f), 22f), label);

        // 右侧百分比（右对齐，与进度条数值同一套字）；x 起点 = track.xMax + gap，宽 pctW
        HubUi.BarText(new Rect(track.xMax + gap, y + 7f, pctW, 22f), value + "%");

        // 行尾细分开关（只有带子类的大类行有；小类行 subs.HasSubs=false 不画）
        if (hasSwitch)
        {
            float swVisW = HubUi.Len(36f);   // v2.9.15：拨杆 36×20（宽高比 1.8:1 才是开关形状）；右侧按实测宽度放「细分」，单行
            Rect sw = new Rect(track.xMax + gap + pctW + gap, y + HubUi.Len(11f), swVisW, HubUi.Len(20f));
            bool swHover = HubUi.Hover(sw);
            HubUi.DrawSwitch(sw, subs.Sub, swHover, swHover && HubUi.Pressed(sw));
            Rect swHit = new Rect(sw.x - HubUi.Len(2f), sw.y - HubUi.Len(1f), swW, HubUi.Len(26f));   // 命中区含右侧「细分」小字
            if (HubUi.Click(swHit))
            {
                subs.Sub = !subs.Sub;
                Hub.Audio.AudioSubUi.FileSave();     // 立即把 <大类>_模式 写成 整类/细分；命中已由 Click 内 e.Use() 消费
            }
            // v2.9.10：文字槽 = 实测宽 + 4px、高 >= Len(22)，保证单行不折行
            HubUi.Small(new Rect(sw.xMax + HubUi.Len(4f), y + HubUi.Len(9f), glyphW + HubUi.Len(4f), HubUi.Len(22f)), "细分");
        }
        Event e = Event.current;
        if (e != null)
        {
            Vector2 mp = HubUi.MousePos();
            // 竖向放宽到整行、横向仍限轨道列：14px 高的细轨道也有 36px 的抓取带
            Rect grab = new Rect(track.x, row.y, track.width, row.height);
            if (e.type == EventType.MouseDown && grab.Contains(mp))
            {
                s_audioDrag = id;
                set(AudioValueFrom(mp.x, track));
                e.Use();
            }
            else if (s_audioDrag == id && e.type == EventType.MouseDrag)
            {
                set(AudioValueFrom(mp.x, track));   // 拖动中只改内存，不落盘
                e.Use();
            }
            else if (s_audioDrag == id && e.type == EventType.MouseUp)
            {
                int nv = AudioValueFrom(mp.x, track);
                set(nv);
                s_audioDrag = null;
                if (subs != null)                   // 小类行的落盘走 AudioSubUi 的读-改-写，别的键与注释原样保留
                    Hub.Audio.AudioSubUi.FileSave();
                else
                    AudioMixCfg.Save();             // ← 大类滑条仍是全程唯一落盘点
                XinLog.Info(" 音量" + label + " = " + nv + "%");
                e.Use();
            }
        }
        y += rowH;
        if (subs == null) return y;
        y = AudioSubRows(x, y, w, subs);   // 细分展开：插在该大类行下方、缩进一级
        y = AudioSubHint(x, y, w, subs);
        return y;
    }

    /// <summary>v2.9.5：小类行（缩进 18，与大类行同一套 AudioSliderRow 控件，id 前缀 "sub|大类|小类"）。</summary>
    private float AudioSubRows(float x, float y, float w, Hub.Audio.AudioSubUi.Group g)
    {
        const float rowH = 44f * HubUi.LS;
        y += HubUi.Len(6f);
        // v2.9.11：显示顺序把「其他」挪到最后 —— 只换绘制次序，索引 i 仍原样喂给 Get(i)/IsSet(i)/SetSubValue（cfg 键与引擎编号表不动）
        for (int k = 0; k < g.Subs.Length; k++)
        {
            int i = SubOrderIndex(g, k);
            string title = "    " + g.Subs[i];
            if (g.Sub)
            {
                y = AudioSliderRow(x + HubUi.Len(18f), y, w - HubUi.Len(18f), title,
                                   "sub|" + g.Key + "|" + g.Subs[i], g.Get(i),
                                   v => SetSubValue(g, i, v));
            }
            else
            {
                Rect r = new Rect(x + HubUi.Len(18f), y, w - HubUi.Len(18f), rowH - 8f);
                HubUi.RoundBox(r, HubUi.RadiusMd, HubUi.BgRowOff, Color.clear, 1f);
                HubUi.Small(new Rect(r.x + 12f, y + 6f, 300f, 22f), title);
                HubUi.Small(new Rect(r.xMax - HubUi.Len(120f), y + 8f, HubUi.Len(112f), 20f), "继承大类");
                y += rowH;
            }
        }
        return y;
    }

    /// <summary>v2.9.11：小类显示序 —— 第 k 个被绘制的小类在引擎编号表里的索引（「其他」永远排末尾）。</summary>
    internal static int SubOrderIndex(Hub.Audio.AudioSubUi.Group g, int k)
    {
        int[] order = SubDisplayOrder(g);
        if (order == null || order.Length == 0) return k;
        return order[Mathf.Clamp(k, 0, order.Length - 1)];
    }

    /// <summary>v2.9.11：生成显示序（非「其他」按原编号升序在前，「其他」放最后）。结果按小类表长度缓存在 s_audioSubOrder 里，避免每帧重建。</summary>
    private static int[] SubDisplayOrder(Hub.Audio.AudioSubUi.Group g)
    {
        if (g == null || g.Subs == null || g.Subs.Length == 0) return null;
        if (s_audioSubOrderCache != null && s_audioSubOrderCache.Length == g.Subs.Length && s_audioSubOrderOwner == g.Key)
        {
            bool sameOrder = true;
            for (int s = 0; s < g.Subs.Length; s++)
                if (!string.Equals(s_audioSubNames[s], g.Subs[s], StringComparison.Ordinal)) { sameOrder = false; break; }
            if (sameOrder) return s_audioSubOrderCache;
        }
        int[] order = new int[g.Subs.Length];
        int p = 0;
        for (int s = 0; s < g.Subs.Length; s++)
            if (g.Subs[s] != "其他") order[p++] = s;
        for (int s = 0; s < g.Subs.Length; s++)
            if (g.Subs[s] == "其他") order[p++] = s;
        s_audioSubOrderOwner = g.Key;
        s_audioSubOrderCache = order;
        s_audioSubNames = g.Subs;
        return order;
    }

    /// <summary>v2.9.5：小类滑条回调（值先写入 AudioSubUi 的缓存，松手才落盘）。</summary>
    private static void SetSubValue(Hub.Audio.AudioSubUi.Group g, int i, int v)
    {
        if (g.Values != null && g.Values.Length == g.Subs.Length)
        {
            g.Values[i] = v;
            return;
        }
        int[] a = new int[g.Subs.Length];   // 布局从未存过值：其余小类保持「没有键 = 100%」
        for (int k = 0; k < a.Length; k++) a[k] = g.IsSet(k) ? g.Values[k] : 100;
        g.Values = a;
        a[i] = v;
    }

    /// <summary>v2.9.5：细分展开时的灰色小字说明（«没设过 = 100%» 与引擎 :544-552 一致，不说成跟大类一样）。</summary>
    private float AudioSubHint(float x, float y, float w, Hub.Audio.AudioSubUi.Group g)
    {
        HubUi.Small(new Rect(x + HubUi.Len(18f), y, w - HubUi.Len(18f), 18f),
            g.Sub ? "本类已切细分：大类滑条不再生效（单独区分），小类没设过值的就是 100%"
                  : "本类按大类整类生效（继承大类），把行尾开关拨到开才切细分");
        return y + HubUi.Len(20f);
    }

    /// <summary>v2.9.5：滚动内容总高要含细分展开的行，否则滚动条范围偏小。</summary>
    private static float SubRowsHeight()
    {
        const float rowH = 44f * HubUi.LS;
        float h = 0f;
        foreach (Hub.Audio.AudioSubUi.Group g in Hub.Audio.AudioSubUi.Groups)
            h += HubUi.Len(6f) + g.Subs.Length * rowH + HubUi.Len(20f);
        return h;
    }

    private static int AudioValueFrom(float mouseX, Rect track)
    {
        float r = Mathf.Clamp01((mouseX - track.x) / Mathf.Max(1f, track.width));
        int v = Mathf.RoundToInt(r * 100f);
        return v < 0 ? 0 : (v > 100 ? 100 : v);
    }

    private void Refresh()
    {
        cached = HotkeyScanner.Scan();
        _hotkeyScanned = true;            // v2.3.26：扫描完成，后续不再误判为"未扫描"
        _hotkeyCells = null;              // 热键表变了 → 下次绘制重建缓存的单元格文本
        _statCount = -1;                  // 标题栏统计也重建
        int c = 0;
        foreach (HotkeyEntry e in cached) if (e.Conflict) c++;
        XinLog.Info(" 热键扫描完成：共 " + cached.Count + " 项，其中冲突 " + c + " 项");
    }

    // 页签 0 · 子分区 0（按钮开关）：外部开关的分类表

    private static readonly string[] FunctionCategories =
    {
        "界面显示", "搜刮与容器", "尸体与实体", "生存与性能", "商人与经济",
        "武器与弹道", "建造与方块", "任务与世界", "其他功能"
    };

    private static string FunctionCategory(HubSwitchItem item)
    {
        if (item == null) return "其他功能";
        string id = item.Id ?? "";
        if (id == "entity.lod" || id.StartsWith("corpse.", StringComparison.Ordinal))
            return "尸体与实体";

        string category = string.IsNullOrEmpty(item.Category) ? "其他功能" : item.Category;
        for (int i = 0; i < FunctionCategories.Length; i++)
            if (FunctionCategories[i] == category && category != "其他功能") return category;

        // 兼容旧六参注册与功能侧曾使用、但不在固定分类表里的名称。
        // 只归一化展示位置，不改 Get/Set、配置或 RequiresRestart；有效分类始终优先。
        if (id.StartsWith("storagenet.", StringComparison.Ordinal)
            || id.StartsWith("autolink.", StringComparison.Ordinal)) return "搜刮与容器";
        if (category == "性能与工具"
            || id.StartsWith("stackgestures.", StringComparison.Ordinal)
            || id.StartsWith("qualitycolorfix.", StringComparison.Ordinal)) return "生存与性能";
        if (category == "建造与传送" || id.StartsWith("waystone.", StringComparison.Ordinal))
            return "建造与方块";
        if (category == "武器与酸蚀" || id.StartsWith("acidGrowth.", StringComparison.Ordinal))
            return "武器与弹道";
        if (id.StartsWith("world.", StringComparison.Ordinal)) return "任务与世界";
        if (id.StartsWith("traderOverhaul.", StringComparison.Ordinal)
            || id.StartsWith("quickSell.", StringComparison.Ordinal)
            || id.StartsWith("vending.", StringComparison.Ordinal)) return "商人与经济";
        if (id.StartsWith("weapon.", StringComparison.Ordinal)) return "武器与弹道";
        if (id.StartsWith("survival.", StringComparison.Ordinal)
            || id.StartsWith("system.", StringComparison.Ordinal)) return "生存与性能";
        if (id.StartsWith("loot.", StringComparison.Ordinal)
            || id.StartsWith("quest.loot", StringComparison.Ordinal)) return "搜刮与容器";
        if (id.StartsWith("autofuel.", StringComparison.Ordinal)
            || id.StartsWith("blockregen.", StringComparison.Ordinal)
            || id.StartsWith("turret.", StringComparison.Ordinal)) return "建造与方块";
        if (id.StartsWith("ui.", StringComparison.Ordinal)) return "界面显示";
        return "其他功能";
    }

    // ============================================================
    // v2.9.6 新增两页：传送网络（页面编号 7）/ 矿脉指南针（页面编号 8）
    //   数据与操作全部转发给两个模块的 provider（契约 v1.1）：
    //     ULWaystone.XinWaystone.WaystoneHubApi / XinCompass.XinCompass.CompassHubApi
    //   定位与调用在 hubapi\HubTabBridge.cs 里（反射 + 缓存 + 异常降级），本页只负责画。
    //   provider 缺席 ⇒ 整页占位，不画空列表、不抛异常。
    //   交互约定与其它页一致：先 HubUi.BeginScroll(view,...) 再按 0 基准坐标画，try/finally 配对 EndScroll()。
    // ============================================================
    private const string WsMissing = "未检测到传送网络模块（05-001_ULWaystone）";
    private const string CpMissing = "未检测到矿脉指南针模块（06-020_XinCompass）";

    /// <summary>provider 操作方法后统一收口：调 Module()/TakeMessage() 时已经刷新过 provider，这里只打印结果。</summary>
    private static void TabActionDone(string what, string msg, bool ok)
    {
        if (ok) XinLog.Info(" " + what + "：成功");
        else XinLog.Warn(" " + what + "：失败");
        if (!string.IsNullOrEmpty(msg)) XinLog.Info(" " + what + " 返回：" + msg);
    }

    /// <summary>v2.9.11：把 provider Status() 里与组标题重复的计数剥掉（「N 个石碑」/「共 N 个」），只留 HOME/当前 之类语义。</summary>
    private static string StripDuplicateCount(string status, int count)
    {
        if (string.IsNullOrEmpty(status)) return "";
        string s = status.Replace(count + " 个石碑", "").Replace("共 " + count + " 个", "").Replace(count + " 个", "");
        s = s.Trim(' ', '，', ',', '（', '）', '(', ')', '|', '·');
        return s;
    }

    /// <summary>provider 的操作结果（契约 LastMessage()，无内容给空串）。</summary>
    private static string TakeMessage(Hub.Api.TabProvider p)
    {
        try { return p.S("LastMessage"); }
        catch (Exception) { return ""; }
    }

    private void DrawWaystoneTab(Rect view)
    {
        Hub.Api.HubTabBridge.Ensure();   // 只在首次（或还没找到）时扫程序集，找到后走缓存
        Hub.Api.TabProvider mp = Hub.Api.HubTabBridge.Waystone;
        float w = view.width - HubUi.ScrollbarW;
        float y = 2f;

        if (!mp.IsUsable || !mp.B("Available"))
        {
            HubUi.Group(new Rect(0f, y, w, 20f), "传送网络");
            y += HubUi.Len(28f);
            HubUi.Small(new Rect(0f, y, w, 22f), WsMissing);
            y += HubUi.Len(24f);
            HubUi.Small(new Rect(0f, y, w, 22f), "该模块未加载或未暴露 WaystoneHubApi；装上后重开面板即可。");
            if (!string.IsNullOrEmpty(mp.LastError)) HubUi.Small(new Rect(0f, y + HubUi.Len(24f), w, 22f), "反射异常：" + mp.LastError);
            return;
        }

        string status = mp.S("Status");
        string lastmsg = TakeMessage(mp);
        int count = Mathf.Max(0, mp.I("Count"));
        string wsNote = StripDuplicateCount(status, count);   // v2.9.11：Status 里与组标题重复的「N 个石碑」剥掉，只留 HOME/当前 之类语义
        int cur = mp.I("CurrentIndex");
        const float rowH = 52f * HubUi.LS;
        float totalH = HubUi.Len(2f) + HubUi.Len(24f) + HubUi.Len(26f) + count * rowH + HubUi.Len(10f) + HubUi.Len(24f);

        _scrollWaystone = HubUi.BeginScroll(view, _scrollWaystone, totalH);
        try
        {
            // v2.9.11：页头只画语义摘要 —— 去掉与下方组标题重复的「N 个石碑」计数，并把颜色提回 TextDim（原来用 Small 的 TextFaint 太暗）
            if (!string.IsNullOrEmpty(wsNote))
            {
                Color oldNote = GUI.color;
                GUI.color = new Color(HubUi.TextDim.r / HubUi.TextFaint.r, HubUi.TextDim.g / HubUi.TextFaint.g, HubUi.TextDim.b / HubUi.TextFaint.b, 1f);
                HubUi.Small(new Rect(0f, y, w, 22f), wsNote);
                GUI.color = oldNote;
                y += HubUi.Len(24f);
            }
            HubUi.Group(new Rect(0f, y, w, 20f), "传送网络（" + count + " 个石碑" + (cur >= 0 ? "，当前 #" + cur : "") + "）");
            y += HubUi.Len(26f);

            if (count == 0)
            {
                HubUi.Small(new Rect(0f, y, w, 22f), "本世界里还没有注册传送石碑（走到石碑旁按交互即可注册）。");
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    Rect row = new Rect(0f, y, w, rowH - 8f);
                    bool home = mp.B1("Home", i);
                    bool isCur = (i == cur);
                    HubUi.RoundBox(row, HubUi.RadiusMd,
                                   isCur ? HubUi.BgRowActive : (home ? HubUi.BgRowHover : HubUi.BgRow),
                                   isCur ? HubUi.Accent : (home ? HubUi.AccentSoft : Color.clear), 1f);
                    // 名称（当前石碑加 ▶ 前缀 + 家标记）
                    string nm = mp.S1("Name", i);
                    if (string.IsNullOrEmpty(nm)) nm = "石碑 #" + i;
                    HubUi.Small(new Rect(HubUi.Len(12f), y + HubUi.Len(6f), w * 0.5f, 22f),
                                (isCur ? "▶ " : "") + nm + (home ? "（家）" : ""));
                    HubUi.Small(new Rect(HubUi.Len(12f), y + HubUi.Len(28f), w * 0.5f, 20f),
                                "(" + mp.I1("X", i) + ", " + mp.I1("Y", i) + ", " + mp.I1("Z", i) + ")");
                    // 行尾三个按钮：传送 / 设为家 / 移出网络
                    float bw = HubUi.Len(84f);
                    float bh = HubUi.Len(28f);
                    float bx = row.xMax - HubUi.Len(12f) - 3f * bw - HubUi.Len(16f);
                    float by = y + (rowH - 8f - bh) * 0.5f;
                    if (HubUi.Button(new Rect(bx, by, bw, bh), "传送"))
                {
                    bool tpOk = mp.B1("Teleport", i);
                    TabActionDone("传送到「" + nm + "」", TakeMessage(mp), tpOk);
                    if (tpOk) HubCfg.ShowPanel = false;   // v2.9.15：传送成功后立即收起面板，玩家落地即可移动（失败/取消保持面板，错误写在 LastMessage）
                }
                    if (HubUi.Button(new Rect(bx + bw + HubUi.Len(8f), by, bw, bh), "设为家")) { TabActionDone("把「" + nm + "」设为家", TakeMessage(mp), mp.B1("SetHome", i)); }
                    if (HubUi.Button(new Rect(bx + 2f * (bw + HubUi.Len(8f)), by, bw, bh), "移出网络", false, true, HubUi.Warn)) { TabActionDone("移出网络「" + nm + "」", TakeMessage(mp), mp.B1("Remove", i)); }
                    y += rowH;
                }
            }

            y += HubUi.Len(10f);
            if (!string.IsNullOrEmpty(lastmsg))
            {
                HubUi.Small(new Rect(0f, y, w, 22f), lastmsg);
                y += HubUi.Len(24f);
            }
        }
        finally
        {
            HubUi.EndScroll();   // 必须与 BeginScroll 配对，否则 clip 不弹出、footer 画进滚动层
        }
    }

    // ---------------------------------------------------------------
    // v2.9.9：宠物护卫页（页面编号 9 / 显示序 9）
    //   一行一卡：42 圆形宠物图标 + 名称/物种·阶级 + 右上状态 chip + 两条进度条 + 行尾动作钮。
    //   数值文字一律用过 CalcSize 量出的宽度定位（风格指南 §7），不写死 80px 这类估宽。
    // ---------------------------------------------------------------
    /// <summary>卡片右侧「数值」文字宽（每次现量，随字号缩放自动变大，不写死像素）。</summary>
    private static float PetValueW(string text)
    {
        return HubUi.CalcValueW(text);
    }

    /// <summary>忠诚度配色：≥80 Ok / 50–79 Accent / 20–49 Warn / &lt;20 Danger（风格指南 §1「颜色即状态」）。</summary>
    private static Color PetLoyaltyColor(int loyalty)
    {
        if (loyalty >= 80) return HubUi.Ok;
        if (loyalty >= 50) return HubUi.Accent;
        if (loyalty >= 20) return HubUi.Warn;
        return HubUi.Danger;
    }

    /// <summary>血量配色：≤25% Danger / ≤50% Warn / 其余 Ok。</summary>
    private static Color PetHealthColor(int health, int max)
    {
        if (max <= 0 || health < 0) return HubUi.TextFaint;
        float ratio = Mathf.Clamp01((float)health / (float)max);
        if (ratio <= 0.25f) return HubUi.Danger;
        if (ratio <= 0.5f) return HubUi.Warn;
        return HubUi.Ok;
    }

    /// <summary>同一页只允许一条 tooltip 在场：先画深度浅的、最后画鼠标真正停住的那条。</summary>
    private static int s_petTipDepth;
    private static Rect s_petTipRect;
    private static string s_petTipText;
    private static int s_petTipFrame = -1;

    private static void PetTipMaybe(Rect anchor, string text, int depth)
    {
        if (string.IsNullOrEmpty(text) || !HubUi.Hover(anchor)) return;
        if (depth < s_petTipDepth) return;
        s_petTipDepth = depth;
        s_petTipRect = anchor;
        s_petTipText = text;
    }

    /// <summary>内容坐标 tooltip：BgCard + 圆角 8 + 1px Line 描边；右/下越界时向左上翻转，绝不出内容区。</summary>
    private static void DrawPetTip(Rect content)
    {
        if (s_petTipFrame == Time.frameCount || string.IsNullOrEmpty(s_petTipText)) return;
        s_petTipFrame = Time.frameCount;
        const float padX = 8f, padY = 6f;
        float tw = HubUi.MeasureSmall(s_petTipText);
        float w = tw + padX * 2f;
        float h = HubUi.Len(20f) + padY * 2f;
        float x = s_petTipRect.x;
        float y = s_petTipRect.yMax + HubUi.Len(6f);
        if (x + w > content.xMax) x = s_petTipRect.xMax - w;
        if (y + h > content.yMax) y = s_petTipRect.y - h - HubUi.Len(4f);
        x = Mathf.Clamp(x, content.x, content.xMax - w);
        y = Mathf.Clamp(y, content.y, content.yMax - h);
        Rect box = new Rect(x, y, w, h);
        HubUi.RoundBox(box, HubUi.RadiusSm, HubUi.BgCard, HubUi.Line, 1f);
        HubUi.Small(new Rect(box.x + padX, box.y + padY, tw, HubUi.Len(20f)), s_petTipText);
    }

    /// <summary>画一张宠物卡（r 为内容坐标）。返回 false 表示数据异常、该卡跳过。</summary>
    private void DrawPetCard(Rect r, PetRow p, int index)
    {
        if (r.width < HubUi.Len(240f)) return;
        float hov = (index < (_petHoverT != null ? _petHoverT.Length : 0)) ? _petHoverT[index] : 0f;   // 0..1 淡入进度（Update 里 MoveTowards 推进）

        // 已失去的卡整卡压到 40% alpha（风格指南 §1：「禁用态用 TextFaint + 40% alpha」）；GUI.color 由 finally 还原
        Color cardOld = GUI.color;
        if (p.Lost) GUI.color = new Color(1f, 1f, 1f, 0.4f);
        try
        {
        // 卡底：圆角 13（RadiusMd）；hover 时底色从 BgCard 过渡到 BgRowHover
        HubUi.RoundBox(r, HubUi.RadiusMd, Color.Lerp(HubUi.BgCard, HubUi.BgRowHover, hov), HubUi.Line, 1f);

        // 左：42 圆形图标（Disc + 卡内 Pet 图案）
        float pad = HubUi.Len(14f);
        float discD = HubUi.Len(42f);
        Rect disc = new Rect(r.x + pad, r.y + (r.height - discD) * 0.5f, discD, discD);
        HubUi.Disc(disc, p.Lost ? HubUi.BgRowOff : HubUi.BgRow, p.Lost ? HubUi.TextFaint : HubUi.Line, 1f);
        float irZ = discD * 0.56f;   // 图案占圆径 56%（与页签圆图标同口径）
        Hub.Ui.HubIcons.Icon(Hub.Ui.HubIcon.Pet, new Rect(disc.x + (discD - irZ) * 0.5f, disc.y + (discD - irZ) * 0.5f, irZ, irZ),
                             p.Lost ? HubUi.TextFaint : (p.Standby ? HubUi.TextDim : HubUi.Accent));

        // 右上：状态 chip（跟随=Ok / 待命=TextDim / lost=Danger）
        string chipText = p.Lost ? "已失去" : (p.Standby ? "待命" : "跟随");
        Color chipCol = p.Lost ? HubUi.Danger : (p.Standby ? HubUi.TextDim : HubUi.Ok);
        float chipW = HubUi.MeasureSmall(chipText) + HubUi.Len(16f);
        Rect chip = new Rect(r.xMax - pad - chipW, r.y + HubUi.Len(12f), chipW, HubUi.Len(20f));
        HubUi.RoundBox(chip, HubUi.RadiusSm, HubUi.BgRowOff, chipCol, 1f);
        Color oldC = GUI.color; GUI.color = chipCol;
        HubUi.Small(new Rect(chip.x, chip.y + (chip.height - HubUi.Len(20f)) * 0.5f, chip.width, HubUi.Len(20f)), chipText);
        GUI.color = oldC;

        // 中上：名称（_rowTitle）+ 其下 物种·阶级（_small，TextDim）
        float nameX = disc.xMax + HubUi.Len(12f);
        float nameW = Mathf.Max(HubUi.Len(80f), chip.x - nameX - HubUi.Len(8f));
        HubUi.RowTitle(new Rect(nameX, r.y + HubUi.Len(10f), nameW, HubUi.Len(26f)),
                       p.Lost ? ("[已失去] " + p.Name) : p.Name);
        Rect subRect = new Rect(nameX, r.y + HubUi.Len(36f), nameW, HubUi.Len(20f));
        oldC = GUI.color; GUI.color = p.Lost ? HubUi.TextFaint : HubUi.TextDim;
        HubUi.Small(subRect, (string.IsNullOrEmpty(p.Species) ? "未知物种" : p.Species) + " · "
                             + (string.IsNullOrEmpty(p.Tier) ? "无阶级" : p.Tier));
        GUI.color = oldC;

        // 下：两条进度条（轨道 8 / 填充 4，风格指南 §2「禁止子元素比父容器更圆」）
        float barH = HubUi.Len(10f);
        float barX = nameX;
        float barW = Mathf.Max(HubUi.Len(60f), (r.xMax - pad) - barX);
        Rect barLoy = new Rect(barX, r.y + HubUi.Len(62f), barW, barH);
        Rect barHp = new Rect(barX, r.y + HubUi.Len(88f), barW, barH);

        // 忠诚：前缀「忠诚」+ 条 + 右端数值（数值宽现量，条宽 = 总宽 - 前缀 - 数值 - 2*gap）
        string loyVal = p.Loyalty.ToString() + "/100";
        float loyLabW = HubUi.MeasureSmall("忠诚");
        float loyValW = PetValueW(loyVal);
        float loyTrackX = barX + loyLabW + HubUi.Len(8f);
        float loyTrackW = barW - loyLabW - HubUi.Len(8f) - loyValW - HubUi.Len(8f);
        if (loyTrackW > HubUi.Len(40f))
        {
            Rect lb = new Rect(loyTrackX, barLoy.y, loyTrackW, barH);
            HubUi.RoundBox(lb, HubUi.RadiusSm, HubUi.BgTrack, Color.clear, 1f);
            float lw = Mathf.Clamp01(p.Loyalty / 100f) * (lb.width - 2f);
            if (lw > 1f) HubUi.Round(new Rect(lb.x + 1f, lb.y + 1f, Mathf.Max(lw, 3f), lb.height - 2f), HubUi.RadiusXs, PetLoyaltyColor(p.Loyalty));
        }
        oldC = GUI.color;
        HubUi.Small(new Rect(barX, barLoy.y - HubUi.Len(3f), loyLabW, 20f), "忠诚");
        GUI.color = PetLoyaltyColor(p.Loyalty);
        HubUi.Value(new Rect(barX + barW - loyValW, barLoy.y - HubUi.Len(5f), loyValW, 22f), loyVal);
        GUI.color = oldC;
        float killW = HubUi.MeasureSmall("击杀 " + p.Kills);
        if (p.Kills >= 0) HubUi.Small(new Rect(barX + barW - loyValW - HubUi.Len(8f) - killW, barLoy.y - HubUi.Len(3f), killW + HubUi.Len(2f), 20f), "击杀 " + p.Kills);

        // 血量：未加载（-1）画 TextFaint 的「未加载」态，不画成空血
        string hpVal = p.HealthLoaded ? (p.Health.ToString() + "/" + p.MaxHealth) : "未加载";
        float hpLabW = HubUi.MeasureSmall("血量");
        float hpValW = PetValueW(hpVal);
        float hpTrackX = barX + hpLabW + HubUi.Len(8f);
        float hpTrackW = barW - hpLabW - HubUi.Len(8f) - hpValW - HubUi.Len(8f);
        if (hpTrackW > HubUi.Len(40f))
        {
            Rect hb = new Rect(hpTrackX, barHp.y, hpTrackW, barH);
            HubUi.RoundBox(hb, HubUi.RadiusSm, HubUi.BgTrack, Color.clear, 1f);
            if (p.HealthLoaded)
            {
                float hw = Mathf.Clamp01((float)p.Health / (float)p.MaxHealth) * (hb.width - 2f);
                if (hw > 1f) HubUi.Round(new Rect(hb.x + 1f, hb.y + 1f, Mathf.Max(hw, 3f), hb.height - 2f), HubUi.RadiusXs, PetHealthColor(p.Health, p.MaxHealth));
            }
            else
            {
                // 未加载：轨道内画一段 TextFaint 斜纹占位（静态横条，不做动画，也不冒充血量）
                HubUi.Round(new Rect(hb.x + 1f, hb.y + 1f, hb.width - 2f, hb.height - 2f), HubUi.RadiusXs, HubUi.Mix(HubUi.BgTrack, HubUi.TextFaint));
            }
        }
        oldC = GUI.color;
        HubUi.Small(new Rect(barX, barHp.y - HubUi.Len(3f), hpLabW, 20f), "血量");
        GUI.color = p.HealthLoaded ? PetHealthColor(p.Health, p.MaxHealth) : HubUi.TextFaint;
        HubUi.Value(new Rect(barX + barW - hpValW, barHp.y - HubUi.Len(5f), hpValW, 22f), hpVal);
        GUI.color = oldC;

        // 右：动作钮（圆角 8、Accent 描边）；lost 的卡不画
        float btnW = HubUi.CalcBtnW("待命") + HubUi.Len(22f);
        Rect act = new Rect(chip.x + chip.width - btnW, barHp.y + barHp.height + HubUi.Len(8f), btnW, HubUi.Len(24f));
        bool actHit = false;
        if (!p.Lost)
        {
            string actText = p.Standby ? "跟随" : "待命";
            HubUi.RoundBox(act, HubUi.RadiusSm, HubUi.BgRow, HubUi.Accent, 1f);
            oldC = GUI.color; GUI.color = HubUi.Accent;
            HubUi.Small(new Rect(act.x, act.y + (act.height - HubUi.Len(20f)) * 0.5f, act.width, HubUi.Len(20f)), actText);
            GUI.color = oldC;
            actHit = HubUi.Click(act);
            PetTipMaybe(act, p.Standby ? "点一下恢复跟随" : "点一下转为待命（留在原地不参战）", 4);
        }
        else
        {
            HubUi.Small(new Rect(act.x, act.y + (act.height - HubUi.Len(20f)) * 0.5f, act.width, HubUi.Len(20f)), "已失去");
        }

        // tooltip 锚点（深度由浅到深：图标 1 < 阶级 2 < 血量条 3 < 忠诚条 3）
        PetTipMaybe(disc, "实体 " + p.Id + " · " + (string.IsNullOrEmpty(p.Species) ? "未知物种" : p.Species), 1);
        PetTipMaybe(subRect, "阶级 " + (string.IsNullOrEmpty(p.Tier) ? "无" : p.Tier) + "　击杀 " + p.Kills + " 次", 2);
        PetTipMaybe(new Rect(barLoy.x, barLoy.y - HubUi.Len(2f), barLoy.width, barH + HubUi.Len(4f)),
                    "忠诚 " + p.Loyalty + "/100（" + (p.Loyalty >= 80 ? "忠诚老兵" : (p.Loyalty >= 50 ? "可靠伙伴" : (p.Loyalty >= 20 ? "生疏" : "即将离队"))) + "）", 3);
        PetTipMaybe(new Rect(barHp.x, barHp.y - HubUi.Len(2f), barHp.width, barH + HubUi.Len(4f)),
                    p.HealthLoaded ? ("血量 " + p.Health + "/" + p.MaxHealth + "（" + Mathf.RoundToInt(100f * p.Health / Mathf.Max(1, p.MaxHealth)) + "%）") : "血量：实体未加载", 3);

        // 动作（放在最后执行：命中即刷新一次数据，下一帧就显示新状态）
        if (actHit && PetBridge.ToggleStandby(p.Id))
        {
            string[] again = PetBridge.Rows();
            _petRowCount = again != null ? again.Length : -1;   // 触发重灌缓存，改盘后立刻可见
            XinLog.Info(" 宠物护卫：实体 " + p.Id + "（" + p.Name + "）切换为 " + (p.Standby ? "跟随" : "待命"));
        }
        }
        finally { GUI.color = cardOld; }
    }

    private void DrawPetTab(Rect view)
    {
        PetBridge.Ensure();
        float w = view.width - HubUi.ScrollbarW;
        float y = 2f;
        s_petTipDepth = 0;   // 每帧重置：本帧谁命中谁记账，帧末统一画

        if (!PetBridge.Available)
        {
            // 模块缺席：整页占位，不抛异常、**不进滚动区**（本页 BeginScroll 只在数据可用时才开）
            HubUi.Group(new Rect(0f, y, w, 20f), "宠物护卫");
            y += HubUi.Len(28f);
            HubUi.Small(new Rect(0f, y, w, 22f), PetMissing);
            y += HubUi.Len(24f);
            HubUi.Small(new Rect(0f, y, w, 22f), "装上该模块后重开面板即可（页面不需要滚动，故此处不套滚动区）");
            return;
        }

        string[] lines = PetBridge.Rows();
        PetRow[] rows = new PetRow[lines != null ? lines.Length : 0];
        int n = 0;
        if (lines != null)
            for (int i = 0; i < lines.Length; i++)
            {
                PetRow row;
                if (TryParsePetRow(lines[i], out row)) rows[n++] = row;
            }
        _petRowCount = n;
        if (_petHoverT == null || _petHoverT.Length != n) _petHoverT = new float[n];
        if (_petHoverRects == null || _petHoverRects.Length != n) _petHoverRects = new Rect[n];

        float cardH = HubUi.Len(PetCardH);
        float cardGap = HubUi.Len(PetCardGap);
        float totalH = HubUi.Len(2f) + HubUi.Len(26f) + Mathf.Max(1, n) * (cardH + cardGap) + HubUi.Len(8f);

        _scrollPetTab = HubUi.BeginScroll(view, _scrollPetTab, totalH);
        try
        {
            HubUi.Small(new Rect(0f, y, w, 22f), "宠物护卫　" + n + " 只 · 待命 " + CountStandby(rows, n) + " · 已失去 " + CountLost(rows, n));
            y += HubUi.Len(26f);
            if (n == 0)
            {
                HubUi.Small(new Rect(0f, y, w, 22f), "该模块在线，但没有登记任何宠物。");
            }
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(0f, y, w, cardH);
                _petHoverRects[i] = r;
                DrawPetCard(r, rows[i], i);
                y += cardH + cardGap;
            }
        }
        finally { HubUi.EndScroll(); }

        DrawPetTip(new Rect(0f, 0f, w, totalH));   // tooltip 在滚动区外画，避免被 Clip 与滚动位移干扰
    }

    private static int CountStandby(PetRow[] rows, int n)
    {
        int c = 0;
        for (int i = 0; i < n; i++) if (rows[i].Standby && !rows[i].Lost) c++;
        return c;
    }

    private static int CountLost(PetRow[] rows, int n)
    {
        int c = 0;
        for (int i = 0; i < n; i++) if (rows[i].Lost) c++;
        return c;
    }

    private void DrawCompassTab(Rect view)
    {
        Hub.Api.HubTabBridge.Ensure();
        Hub.Api.TabProvider mp = Hub.Api.HubTabBridge.Compass;
        Hub.Api.TabProvider ws = Hub.Api.HubTabBridge.Waystone;   // 可选：详情栏里的「加入传送网络」
        float w = view.width - HubUi.ScrollbarW;
        float y = 2f;

        if (!mp.IsUsable || !mp.B("Available"))
        {
            HubUi.Group(new Rect(0f, y, w, 20f), "矿脉指南针");
            y += HubUi.Len(28f);
            HubUi.Small(new Rect(0f, y, w, 22f), CpMissing);
            y += HubUi.Len(24f);
            HubUi.Small(new Rect(0f, y, w, 22f), "该模块未加载或未暴露 CompassHubApi；装上后重开面板即可。");
            if (!string.IsNullOrEmpty(mp.LastError)) HubUi.Small(new Rect(0f, y + HubUi.Len(24f), w, 22f), "反射异常：" + mp.LastError);
            return;
        }

        string status = mp.S("Status");
        string lastmsg = TakeMessage(mp);
        bool busy = mp.B("IsBusy");
        float prog = Mathf.Clamp(mp.F("Progress01"), 0f, 100f) / 100f;   // 契约：Progress01 是 0..100 的整数百分比，不要再乘 100
        int keys = Mathf.Max(0, mp.I("OreKeyCount"));
        int rc = Mathf.Max(0, mp.I("ResCount"));
        int fc = Mathf.Max(0, mp.I("FavCount"));
        const float rowH = 52f * HubUi.LS;
        int leftRows = rc;
        int rightRows = fc;
        int maxRows = Mathf.Max(leftRows, rightRows);
        float colGap = HubUi.Len(24f);                       // 原面板 1280 基准 缝 24 ⇒ 1600 基准 ≈ 30，按缩放系数取 24
        float colW = Mathf.Floor((w - colGap) * 0.5f);        // 左 620 : 右 604 ≈ 均分（图表宽度差 2.6%，肉眼无差）
        // v2.9.13：列表块与页脚各自占位 —— 空列表时给一张占位卡高度（原来 maxRows=0 让页脚 lastmsg 落在 listTop+12.5，
        //          与空态提示那行 22px 高直接叠在一起，第二行被覆盖半截 = 用户看到的「文字被压缩/遮挡」）
        float emptyH = HubUi.Len(84f);
        float rowBlock = maxRows > 0 ? maxRows * rowH : emptyH;
        float footH = HubUi.Len(10f) + (string.IsNullOrEmpty(lastmsg) ? 0f : HubUi.Len(28f)) + HubUi.Len(36f);
        float totalH = HubUi.Len(2f) + HubUi.Len(24f) + HubUi.Len(34f) + HubUi.Len(26f) + rowBlock + footH;

        _scrollCompass = HubUi.BeginScroll(view, _scrollCompass, totalH);
        try
        {
            // 页头：Status()（搜索中会给「搜索中 45%」）+ 进度条
            HubUi.Small(new Rect(0f, y, w, 22f), string.IsNullOrEmpty(status) ? "矿脉指南针" : status);
            if (busy)
            {
                Rect bar = new Rect(0f, y + HubUi.Len(24f), w, HubUi.Len(8f));
                HubUi.RoundBox(bar, HubUi.RadiusSm, HubUi.BgTrack, Color.clear, 1f);
                float pw = bar.width * prog;
                if (pw > 1f) HubUi.Round(new Rect(bar.x, bar.y, pw, bar.height), HubUi.RadiusSm, HubUi.Accent);
            }
            y += HubUi.Len(38f);

            // 矿种按钮行：6 个等分按钮（可用宽 - 间距后均分，照原面板 555-560 的等分思路）
            float gap = HubUi.Len(8f);
            float kbtnW = Mathf.Max(HubUi.Len(48f), (colW - gap * Mathf.Max(0, keys - 1)) / Mathf.Max(1, keys));
            for (int i = 0; i < keys; i++)
            {
                string cn = mp.S1("OreCn", i);
                string key = mp.S1("OreKey", i);
                if (string.IsNullOrEmpty(cn)) cn = key;
                Rect kb = new Rect(i * (kbtnW + gap), y, kbtnW, HubUi.Len(30f));
                if (HubUi.Button(kb, cn, false, !busy))
                {
                    bool ok = mp.BoolS("Request", key);
                    TabActionDone("搜索 " + cn, TakeMessage(mp), ok);
                }
            }
            if (HubUi.Button(new Rect(keys * (kbtnW + gap) + colGap, y, HubUi.Len(96f), HubUi.Len(30f)), "停止搜索", false, busy))
            {
                bool ok = mp.B("Cancel");
                TabActionDone("停止搜索", TakeMessage(mp), ok);
            }
            y += HubUi.Len(38f);

            // 两栏：左「搜索结果」右「收藏夹」，行数多时靠外层滚动
            HubUi.Group(new Rect(0f, y, colW, 20f), "搜索结果（" + rc + "）");
            HubUi.Group(new Rect(colW + colGap, y, colW, 20f), "收藏夹（" + fc + "）");
            y += HubUi.Len(26f);

            float listTop = y;
            for (int i = 0; i < rc; i++)
            {
                Rect row = new Rect(0f, listTop + i * rowH, colW, rowH - 8f);
                bool tgt = mp.B1("ResIsTarget", i);
                HubUi.RoundBox(row, HubUi.RadiusMd, tgt ? HubUi.BgRowActive : HubUi.BgRow,
                               tgt ? HubUi.Accent : Color.clear, 1f);
                string ore = mp.S1("ResOre", i);
                int rx = mp.I1("ResX", i); int ry = mp.I1("ResY", i); int rz = mp.I1("ResZ", i);
                HubUi.Small(new Rect(HubUi.Len(12f), row.y + HubUi.Len(6f), colW * 0.55f, 22f),
                            (tgt ? "▶ " : "") + ore + "  (" + rx + ", " + ry + ", " + rz + ")");
                HubUi.Small(new Rect(HubUi.Len(12f), row.y + HubUi.Len(28f), colW * 0.55f, 20f),
                            mp.I1("ResDist", i) + "m  " + mp.S1("ResDir", i));
                float bw = HubUi.Len(76f);
                float bh = HubUi.Len(28f);
                float bx = row.xMax - HubUi.Len(10f) - 2f * bw - HubUi.Len(8f);
                float by = row.y + (row.height - bh) * 0.5f;
                if (HubUi.Button(new Rect(bx, by, bw, bh), "指引")) { TabActionDone("指引 " + ore, TakeMessage(mp), mp.B1("SetTarget", i)); }
                if (HubUi.Button(new Rect(bx + bw + HubUi.Len(8f), by, bw, bh), "收藏")) { TabActionDone("收藏 " + ore, TakeMessage(mp), mp.B1("AddFav", i)); }
            }

            for (int i = 0; i < fc; i++)
            {
                Rect row = new Rect(colW + colGap, listTop + i * rowH, colW, rowH - 8f);
                bool tgt = mp.B1("FavIsTarget", i);
                HubUi.RoundBox(row, HubUi.RadiusMd, tgt ? HubUi.BgRowActive : HubUi.BgRow,
                               tgt ? HubUi.Accent : Color.clear, 1f);
                string ore = mp.S1("FavOre", i);
                int fx = mp.I1("FavX", i); int fy = mp.I1("FavY", i); int fz = mp.I1("FavZ", i);
                HubUi.Small(new Rect(row.x + HubUi.Len(12f), row.y + HubUi.Len(6f), colW * 0.55f, 22f),
                            (tgt ? "▶ " : "") + ore + "  (" + fx + ", " + fy + ", " + fz + ")");
                HubUi.Small(new Rect(row.x + HubUi.Len(12f), row.y + HubUi.Len(28f), colW * 0.55f, 20f),
                            mp.I1("FavDist", i) + "m  " + mp.S1("FavDir", i));
                float bw = HubUi.Len(76f);
                float bh = HubUi.Len(28f);
                float bx = row.xMax - HubUi.Len(10f) - 2f * bw - HubUi.Len(8f);
                float by = row.y + (row.height - bh) * 0.5f;
                if (HubUi.Button(new Rect(bx, by, bw, bh), "指引")) { TabActionDone("收藏指引 " + ore, TakeMessage(mp), mp.B1("SetTargetFav", i)); }
                if (HubUi.Button(new Rect(bx + bw + HubUi.Len(8f), by, bw, bh), "移除", false, true, HubUi.Warn)) { TabActionDone("移除收藏 " + ore, TakeMessage(mp), mp.B1("DelFav", i)); }
            }

            if (rc == 0 && fc == 0)
            {
                // v2.9.13：空态改成「占位卡 + 两行文字」，卡高与 rowBlock 一致，文字各占 24px 不再互相压
                DrawCompassEmptyCard(new Rect(0f, listTop, colW, emptyH - HubUi.Len(8f)),
                                     "还没有结果", "选上面的矿种按钮，搜一次。");
                DrawCompassEmptyCard(new Rect(colW + colGap, listTop, colW, emptyH - HubUi.Len(8f)),
                                     "收藏夹是空的", "在搜索结果里点「收藏」加入。");
            }

            y = listTop + rowBlock + HubUi.Len(10f);
            // 页脚：LastMessage() + 停止指引
            if (!string.IsNullOrEmpty(lastmsg))
            {
                HubUi.Small(new Rect(0f, y, w, 22f), lastmsg);
                y += HubUi.Len(26f);
            }
            if (HubUi.Button(new Rect(0f, y, HubUi.Len(112f), HubUi.Len(30f)), "停止指引"))
            {
                bool ok = mp.B("ClearTarget");
                TabActionDone("停止指引", TakeMessage(mp), ok);
            }
        }
        finally
        {
            HubUi.EndScroll();
        }
    }

    /// <summary>v2.9.13：指南针页空态占位卡 —— 标题行 + 说明行各占 24/20 定高，卡高由 emptyH 决定，不与页脚共用 y。</summary>
    private static void DrawCompassEmptyCard(Rect r, string title, string hint)
    {
        if (r.height < HubUi.Len(20f)) return;
        HubUi.RoundBox(r, HubUi.RadiusMd, HubUi.BgRow, Color.clear, 1f);
        HubUi.RowTitle(new Rect(r.x + HubUi.Len(14f), r.y + HubUi.Len(12f), r.width - HubUi.Len(28f), HubUi.Len(22f)), title);
        HubUi.Small(new Rect(r.x + HubUi.Len(14f), r.y + HubUi.Len(38f), r.width - HubUi.Len(28f), HubUi.Len(20f)), hint);
    }

    // 页签 0：开关与热键（v2.4.0 由原「功能开关」「热键」两页合并）
    //
    // 合并方式：**不新增页签**，在页面顶部放两个子分区按钮，内容区每次只画一个。
    //   子分区 0 = 按钮开关（DrawFunctions，原页面 0，含各功能登记的外部开关）
    //   子分区 1 = 热键（DrawHotkeys，原页面 2，可改/只读/未关联三段）
    // 为什么用子分区而不是塞进同一个滚动区：热键页要固定「正在监听新键位」提示条、
    //   且两边滚动高度与交互完全不同；子分区各自保留滚动状态，改动面最小。
    // 子分区选择只存内存（会话级），不写 2_Hub.cfg（旧 cfg 不会自动补新键）。
    private int _swSub;
    private static readonly string[] SwSubLabels = { "按钮开关", "热键" };


    // 2026-11-20 新增页：日志（页面编号 6）。设计红线：先 BeginScroll 再按 0 基准画，try/finally 配对。
    private const int LogMaxLines = 400;
    private static string _logFilter = "";
    private static Vector2 _scrollLog;
    private static bool _logFollow = true;             // 自动滚到底；用户手动上滚后暂停，滚回底部恢复
    private static readonly List<float> s_logLineH = new List<float>(LogMaxLines);
    private static float s_logHW = -1f;                // 测高缓存对应的内容宽
    private static int s_logHGen = -1;                 // 测高缓存对应的日志代数

    private void DrawLogPage(Rect view)
    {
        float w = view.width - HubUi.ScrollbarW;
        float descW = w - 28f;
        float barH = HubUi.Len(30f);
        float hintH = HubUi.Len(18f);
        string hint = "仅显示本模组日志 · 上限 400 行";
        float titleH = HubUi.Len(22f);
        HubUi.Group(new Rect(view.x, view.y, w, titleH - HubUi.Len(2f)), ModPrefix + "日志");
        float cy = view.y + titleH;

        // ① 顶部控件行：暂停/继续 · 清屏 · 关键字过滤（textMode=true，数字模式会吞掉字母）
        if (HubUi.Button(new Rect(view.x, cy, HubUi.Len(72f), barH), HubLogHook.Paused ? "继续" : "暂停", false))
            HubLogHook.Paused = !HubLogHook.Paused;
        if (HubUi.Button(new Rect(view.x + HubUi.Len(80f), cy, HubUi.Len(72f), barH), "清屏", false))
        {
            HubLogHook.Clear();
            s_logHGen = -1;
        }
        bool editing;
        float fx = view.x + HubUi.Len(160f);
        float fw = Mathf.Max(HubUi.Len(80f), view.width - (fx - view.x) - HubUi.ScrollbarW);
        string typed = HubUi.EditField(new Rect(fx, cy + HubUi.Len(2f), fw, barH - HubUi.Len(4f)),
            _logFilter ?? "", "hubLogFilter", 40, textMode: true, tabGroup: 0, editing: out editing);
        if (!string.Equals(typed, _logFilter, StringComparison.Ordinal))
        {
            _logFilter = typed ?? "";
            s_logHGen = -1;                              // 过滤变了 → 测高缓存作废
        }

        // ② 取一份筛选后的快照（按代数缓存，避免每个 OnGUI 事件都重新分配）
        string[] rows = HubLogHook.Snapshot(_logFilter, ref s_snapGen, ref s_snapFilter, ref s_snapRows);
        int n = rows.Length;

        // ③ 折行高度：只在「宽度/日志内容」变化时重算一次，之后每帧直接用缓存
        if (s_logHW < 0f || Mathf.Abs(s_logHW - descW) > 0.5f || s_logHGen != HubLogHook.Generation)
        {
            s_logHW = descW;
            s_logHGen = HubLogHook.Generation;
            s_logLineH.Clear();
            for (int i = 0; i < n; i++)
            {
                float h = HubUi.SmallWrapHeight(descW, rows[i]);
                if (h < HubUi.Len(12f)) h = HubUi.Len(12f);
                s_logLineH.Add(h + HubUi.Len(2f));
            }
        }
        float totalH = HubUi.Len(6f) + HubUi.Len(6f);
        for (int i = 0; i < s_logLineH.Count; i++) totalH += s_logLineH[i];

        // ④ 内容区：自动滚到底（若跟随）
        float bodyY = cy + barH + HubUi.Len(8f);
        float bodyH = Mathf.Max(HubUi.Len(40f), view.height - titleH - barH - HubUi.Len(8f) - hintH - HubUi.Len(4f));
        float maxY = Mathf.Max(0f, totalH - bodyH);
        if (_logFollow) _scrollLog.y = maxY;
        Rect body = new Rect(view.x, bodyY, view.width, bodyH);
        _scrollLog = HubUi.BeginScroll(body, _scrollLog, totalH);
        try
        {
            float y = HubUi.Len(6f);
            for (int i = 0; i < n && i < s_logLineH.Count; i++)
            {
                HubUi.SmallWrap(new Rect(0f, y, descW, s_logLineH[i]), rows[i]);   // 0 基准坐标（红线）
                y += s_logLineH[i];
            }
        }
        finally
        {
            HubUi.EndScroll();
        }
        // 手动上滚 → 暂停跟随；滚回底部 → 恢复跟随
        if (_scrollLog.y < maxY - 1.5f) _logFollow = false;
        else if (_scrollLog.y >= maxY - 1.5f) _logFollow = true;

        // ⑤ 底部极短提示
        HubUi.Small(new Rect(view.x + HubUi.Len(14f), view.yMax - hintH, view.width - 28f, hintH), hint);
    }

    // 快照缓存（按 代数 + 过滤串 缓存；一次 OnGUI 事件内多次取用不再重新分配）
    private static int s_snapGen = -1;
    private static string s_snapFilter;
    private static string[] s_snapRows = new string[0];

    private void DrawSwitchesAndKeys(Rect view)
    {
        const float barH = 30f;
        const float bw = 96f;
        const float gap = 8f;
        for (int i = 0; i < SwSubLabels.Length; i++)
        {
            Rect r = new Rect(view.x + i * (bw + gap), view.y, bw, barH);
            if (HubUi.Button(r, SwSubLabels[i], i == _swSub)) _swSub = i;
        }
        Rect body = new Rect(view.x, view.y + barH + 10f, view.width,
                             Mathf.Max(60f, view.height - barH - 10f));
        if (_swSub == 1) DrawHotkeys(body);
        else DrawFunctions(body);
    }

    private void DrawFunctions(Rect view)
    {
        float w = view.width - HubUi.ScrollbarW;
        // v2.8.3：设计原则「用图形与交互表达含义，不写成段文字」。
        //   ① 总开关（唯一保留一行 ≤20 字安全提示：关了看不见面板）  ② 分组「界面显示」5 行
        //   ③ 分组「控制中心自身」4 行（热键总开关 / 面板冻结输入 / Alt 独占 / 性能诊断）
        //   ④ 分组「外部功能开关」按 FunctionCategories 分类（跳过「尸体与实体」，原口径不变）
        // 开关行的说明一律留空，含义由「行首语义图标 + 名称 + 胶囊开关状态」表达；
        // 只有不可用行才挂小三角感叹号，细节放在悬停尾注（≤20 字）。
        // 高度仍严格镜像实际绘制（多算 = 可滚没内容的空白，少算 = 内容被裁）。
        string masterHint = "关闭后按面板热键恢复";
        float descW = w - 28f;
        float hintH = HubUi.SmallWrapHeight(descW, masterHint);

        List<HubSwitchItem> items = HubSwitches.Items;
        float rowStep = HubUi.RowH + HubUi.Len(8f);     // 一行开关的占位（= SwitchRow 的推进量）
        float totalH = HubUi.Len(2f) + rowStep + hintH + HubUi.Len(4f);   // ① 总开关行 + 一行安全提示
        totalH += HubUi.Len(28f) + 5f * rowStep;               // ② 界面显示
        totalH += HubUi.Len(28f) + 5f * rowStep;               // ③ 控制中心自身（4 个开关 + 1 行界面缩放档位）
        totalH += HubUi.Len(28f);                              // ④ 伞标题
        for (int c = 0; c < FunctionCategories.Length; c++)
        {
            if (FunctionCategories[c] == "尸体与实体") continue;
            int n = 0;
            for (int i = 0; i < items.Count; i++) if (FunctionCategory(items[i]) == FunctionCategories[c]) n++;
            if (n > 0) totalH += 28f + n * rowStep + 12f;
        }
        if (items.Count > 0) totalH += 20f;          // 「共 N 个外部开关」计数行
        totalH += HubUi.Len(10f);                               // 段尾留白

        _scrollFunc = HubUi.BeginScroll(view, _scrollFunc, totalH);
        try
        {
        float x = 0f, y = 2f;

        // ① 模组总开关（置顶）。唯一保留一行安全提示 —— 「关掉就看不见面板」属反直觉后果。
        y = SwitchRow(x, y, w, ModPrefix + "模组总开关", "", HubCfg.Enabled, true, delegate
            {
                HubCfg.Enabled = !HubCfg.Enabled;
                HubCfg.Save();
                XinLog.Info(HubCfg.Enabled ? "总开关=开" : "总开关=关：面板热键仍可恢复");
            }, HubUi.IcoInput, "关闭后按面板热键恢复");
        y += HubUi.SmallWrap(new Rect(x + HubUi.Len(14f), y, descW, HubUi.Len(18f)), masterHint) + HubUi.Len(4f);

        // ② 界面显示（5 行；说明留空，含义交给图标 + 名称 + 开关状态，细节走悬停尾注）
        HubUi.Group(new Rect(x, y, w, 20f), ModPrefix + "界面显示");
        y += HubUi.Len(28f);
        bool mmOk = UiSwitch.MiniMapAvailable();
        y = SwitchRow(x, y, w, "小地图", "", HubCfg.UIMiniMap, true, delegate
            {
                HubCfg.UIMiniMap = !HubCfg.UIMiniMap;
                UiSwitch.SetMiniMap(HubCfg.UIMiniMap);
                HubCfg.Save();
            }, HubUi.IcoUi, mmOk ? "左上角常驻" : "未加载·只写配置");
        y = SwitchRow(x, y, w, "爆头伤害数字", "", HubCfg.UIBetterHit, true, delegate
            {
                HubCfg.UIBetterHit = !HubCfg.UIBetterHit;
                UiSwitch.SetBetterHit(HubCfg.UIBetterHit);
                HubCfg.Save();
            }, HubUi.IcoUi, "命中时弹数字");
        y = SwitchRow(x, y, w, "伤害预测", "", HubCfg.UICombatForecast, true, delegate
            {
                HubCfg.UICombatForecast = !HubCfg.UICombatForecast;
                UiSwitch.SetCombatForecast(HubCfg.UICombatForecast);
                HubCfg.Save();
            }, HubUi.IcoUi, "预估伤害与命中率");
        y = SwitchRow(x, y, w, "精确耐久", "", HubCfg.UIDurability, true, delegate
            {
                HubCfg.UIDurability = !HubCfg.UIDurability;
                UiSwitch.SetDurability(HubCfg.UIDurability);
                HubCfg.Save();
            }, HubUi.IcoUi, "耐久到个位");
        bool tdOk = UiSwitch.TaskDotsAvailable();
        y = SwitchRow(x, y, w, "任务僵尸点", "", HubCfg.UITaskDots, true, delegate
            {
                HubCfg.UITaskDots = !HubCfg.UITaskDots;
                UiSwitch.SetTaskDots(HubCfg.UITaskDots);
                HubCfg.Save();
            }, HubUi.IcoUi, tdOk ? "任务僵尸标点" : "未加载·只写配置");

        // ③ 控制中心自身（v2.8.3：热键总开关 / 面板冻结输入 / Alt 独占 / 性能诊断）
        HubUi.Group(new Rect(x, y, w, 20f), ModPrefix + "控制中心自身");
        y += HubUi.Len(28f);
        y = SwitchRow(x, y, w, "热键总开关", "", HubCfg.BusinessKeys, true, delegate
            {
                HubCfg.BusinessKeys = !HubCfg.BusinessKeys;
                HubCfg.Save();
                XinLog.Info(HubCfg.BusinessKeys ? "业务热键=开" : "业务热键=关：仅保留面板热键");
            }, HubUi.IcoInput, "暂停全部业务热键");
        y = SwitchRow(x, y, w, "面板冻结输入", "", HubCfg.FreezeInput, true, delegate
            {
                HubCfg.FreezeInput = !HubCfg.FreezeInput;
                HubCfg.Save();
                XinLog.Info(HubCfg.FreezeInput ? "面板冻结输入=开" : "面板冻结输入=关：移动/攻击交回游戏");
            }, HubUi.IcoInput, "冻结移动/攻击/交互");
        y = SwitchRow(x, y, w, "Alt 独占", "", HubCfg.AltExclusive, true, delegate
            {
                HubCfg.AltExclusive = !HubCfg.AltExclusive;
                HubCfg.Save();
                XinLog.Info(HubCfg.AltExclusive ? "Alt 独占=开" : "Alt 独占=关");
            }, HubUi.IcoInput, "按住 Alt 让位给快捷键");
        y = SwitchRow(x, y, w, "性能诊断", "", HubCfg.PerfDiag, true, delegate
            {
                HubCfg.PerfDiag = !HubCfg.PerfDiag;
                HubCfg.Save();
                XinLog.Info(HubCfg.PerfDiag ? "性能诊断=开" : "性能诊断=关");
            }, HubUi.IcoPerf, "面板性能计数与日志");

        // v2.8.8：界面缩放档位 —— 一行 5 颗胶囊（自动 / 100% / 125% / 150% / 200%），当前档 primary。
        // 不写说明文案（图形优先）：档位本身与胶囊选中态就是含义；即时生效，下次打开面板/改窗分辨率时套用。
        Rect scRow = new Rect(x, y, w, HubUi.RowH);
        HubUi.RoundBox(scRow, HubUi.RadiusMd, HubUi.BgRow, Color.clear, 1f);
        HubUi.SemanticIcon(new Rect(x + 12f, y + (HubUi.RowH - 18f) * 0.5f, 18f, 18f), HubUi.IcoUi);
        float sbW = 66f, sbGap = 6f;
        float sbX = x + w - 14f - (sbW * 5f + sbGap * 4f);
        HubUi.RowTitle(new Rect(x + 38f, y + 8f, Mathf.Max(80f, sbX - x - 44f), 24f), "界面缩放");
        for (int si = 0; si < UiScaleValues.Length; si++)
        {
            bool on = (si == UiScaleIndex());
            if (HubUi.Button(new Rect(sbX + si * (sbW + sbGap), y + 14f, sbW, 28f), UiScaleLabels[si], on, true)
                && !on) SetScaleMode(si);
        }
        y += rowStep;

        // ④ 外部功能开关（按 FunctionCategories 分类；「尸体与实体」仍跳过，原口径不变）
        HubUi.Group(new Rect(x, y, w, 20f), ModPrefix + "外部功能开关");
        y += HubUi.Len(28f);
        for (int c = 0; c < FunctionCategories.Length; c++)
        {
            if (FunctionCategories[c] == "尸体与实体") continue;
            y = DrawExternalCategory(x, y, w, FunctionCategories[c], items, true);
        }
        if (items.Count > 0)
            HubUi.Small(new Rect(x + 14f, y, w - 28f, 18f), "共 " + items.Count + " 个外部开关");
        }
        finally
        {
            HubUi.EndScroll();   // v2.8.1：与 BeginScroll 配对，异常时也不漏弹出 GUIClip
        }
    }

    // v2.8.8：界面缩放档位（auto|100|125|150|200，缺键回落 auto，详见 HubCfg.NormalizeScaleMode）
    private static readonly string[] UiScaleLabels = { "自动", "100%", "125%", "150%", "200%" };
    private static readonly string[] UiScaleValues = { "auto", "100", "125", "150", "200" };

    private static int UiScaleIndex()
    {
        for (int i = 0; i < UiScaleValues.Length; i++)
            if (HubCfg.UiScaleMode == UiScaleValues[i]) return i;
        return 0;
    }

    private void SetScaleMode(int i)
    {
        HubCfg.UiScaleMode = UiScaleValues[i];
        HubCfg.Save();
        XinLog.Info(" 界面缩放=" + UiScaleLabels[i] + "（" + UiScaleValues[i] + "）");
    }

    /// <summary>功能名统一前缀（2026-11-20 宿主口径）：功能项/开关/组标题/日志页标题都带模组名；
    /// 页签「仓库网络/银行/生涯/性能/开关与热键/音量」这类页面分类名保持原样（176px 列宽挤不下）。</summary>
    private const string ModPrefix = "ZZZ_XinMod_UL · ";

    /// <summary>v2.8.3：按分组挑语义图标（界面/搜刮=青蓝，性能/建造=琥珀，其余=灰蓝）。</summary>
    private static int CategoryIcon(string category)
    {
        if (category == "界面显示" || category == "搜刮与容器") return HubUi.IcoUi;
        if (category == "生存与性能" || category == "建造与方块") return HubUi.IcoPerf;
        return HubUi.IcoInput;
    }

    private float DrawExternalCategory(float x, float y, float w, string category,
        List<HubSwitchItem> items, bool withHeader)
    {
        bool any = false;
        for (int i = 0; i < items.Count; i++)
        {
            if (FunctionCategory(items[i]) != category) continue;
            any = true;
            break;
        }
        if (!any) return y;
        if (withHeader)
        {
            HubUi.Group(new Rect(x, y, w, 20f), ModPrefix + category);
            y += HubUi.Len(28f);
        }
        for (int i = 0; i < items.Count; i++)
        {
            HubSwitchItem it = items[i];
            if (FunctionCategory(it) != category) continue;
            bool cur;
            try { cur = it.Get(); }
            catch (Exception e) { cur = false; XinLog.Warn(" 读开关 " + it.Id + " 失败：" + e.Message); }
            // v2.8.3：说明留空（设计原则：含义交给图标 + 名称 + 开关状态）；重启/生效方式放悬停尾注。
            string tip = it.RequiresRestart ? "需重启游戏后生效" : "即时生效";
            string title = ModPrefix + it.Name;   // 外部登记名只改 Hub 侧显示拼接，登记契约不变
            HubSwitchItem captured = it;
            y = SwitchRow(x, y, w, title, "", cur, true, delegate
            {
                try
                {
                    captured.Set(!captured.Get());
                    if (captured.RequiresRestart)
                        XinLog.Info(" 已保存「" + captured.Name + "」的启动偏好；需重启游戏后生效");
                }
                catch (Exception e) { XinLog.Warn(" 写开关 " + captured.Id + " 失败：" + e.Message); }
            }, CategoryIcon(category), tip);
        }
        return y + HubUi.Len(12f);
    }

    // 页签 4：仓库网络（v2.3.0）
    //
    // 架构修订（2026-10-28）：XinStorageNet 不再自建搜索窗与独立热键，
    // 「搜索 / 标记 / 取出」的全部 UI 收到这里，由 SnHub 反射取数据
    // （见 HubStorageNet.cs）。本方法不认任何具体类型 —— DLL 不在就画一行提示。

    private string _snFilter = "";
    private bool _snLoadedOnce;
    private string _snTip = "";
    private float _snTipTime = -99f;
    private Vector2 _scrollSn;
    // v2.3.9：取出数量改为「点行内取出 → 弹小窗填数量」（取代 v2.3.8 的常驻档位条）。
    private bool _snTakeDlgOpen;
    private int _snTakeDlgRow = -1;
    private string _snTakeQty = "1";
    private bool _snTakeDlgFocus;
    private const string SnTakeQtyCtl = "hubSnTakeQty";

    // —— v2.3.10：分类手风琴（竖向一行一个大标签 + 行首箭头；默认全折叠）——
    // 状态全部只存内存（会话级），**不写 2_Hub.cfg**（旧 cfg 不会自动补新键）。
    private sealed class SnGroup
    {
        public string Id;      // 标签 id（与 XinStorageNet.TargetTag 一致）；"" = 「全部」节点
        public string Label;   // 显示名
        public int[] Item;     // 该组下的数据行号（SnHub 的行索引）
    }

    private SnGroup[] _snGroups = new SnGroup[0];
    private readonly System.Collections.Generic.HashSet<string> _snOpen
        = new System.Collections.Generic.HashSet<string>();   // 已展开的组 id；空 = 全折叠
    private string _snSelTag = "";                            // 选中类（""=全部）→ 只服务高亮与「放入该类」
    // 扁平化显示行：0=大标签行 1=物品行。滚动高度、绘制、hit-test 共用这一份，不存在第二套映射。
    private int[] _snFlatKind = new int[0];
    private int[] _snFlatRef = new int[0];
    private int _snFlatN;
    private bool _snFlatDirty = true;

    // v2.3.9.2 口径：InRange/CanTake 每帧只取一次（反射 Invoke），绘制与点击都读缓存
    private bool[] _snInRange = new bool[0];
    private bool[] _snCanTake = new bool[0];
    // v2.8.5：每行的分类色（= 世界里该类箱子标签色，SnHub.TagColor）。只在 SnRebuildGroups 里算一次（反射），
    // 绘制期直接读缓存 ⇒ 物品名字体按分类着色，且不增加每帧反射开销。null = 该行没有分类（「未分类」）。
    private Color32?[] _snRowTagColor = new Color32?[0];
    private int _snFlagFrame = -1;
    private int _snFlagRows = -1;
    // v2.8.6：刷新节流（200ms 合并窗口）。连续多次取出/操作只真正重扫一次，最后一次请求生效。
    // 首次请求当帧执行；窗口内的后续请求只记时间戳，由 SnRefreshPump 在静默满 200ms 后补扫一次。
    private const float SnRefreshWindow = 0.2f;
    private float _snRefreshReqAt = -1f;   // >0 = 有请求待执行，值 = 最近一次请求的时刻
    private int _snRefreshMerged;          // 本窗口内被合并掉的请求数（打一条日志即证节流生效）
    // 列表上方固定高度 / 底部余量（手绘像素，故用常量；见 contentH 公式注释）
    private const float SnListTop = 160f;
    private const float SnListTail = 78f;
    private const float SnColHeadH = 22f;

    /// <summary>标签 id 比对（"" 也参与，故不分空/非空两套）。</summary>
    private static bool SameTag(string a, string b)
    {
        return string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
    }

    private void SnStatus(string msg)
    {
        _snTip = msg ?? "";
        _snTipTime = Time.unscaledTime;
    }



    /// <summary>性能页读数：读 PerfStats 的 0.25s 快照（原先每帧重算整窗平均并排序一次）。</summary>
    private static void SnMeterNow(out float fps, out float ms, out float low)
    {
        fps = Hub.Perf.PerfStats.Fps;
        ms = Hub.Perf.PerfStats.AvgMs;
        low = Hub.Perf.PerfStats.LowFps;
    }

    /// <summary>
    /// v2.8.7：本页唯一的重扫入口 —— 「**首次立即执行 + 窗口内后续合并**」：
    ///   · 无挂起请求时调用 ⇒ 当帧立刻 SnRefreshExec()（单次操作零延迟、只扫一次），并开启 200ms 静默窗口；
    ///   · 静默窗口内再来请求 ⇒ 只累加合并计数 + 后推时间戳，不立即执行；
    ///   · 窗口静默满 200ms 且期间确有合并 ⇒ 由 <see cref="SnRefreshPump"/> 再执行一次并打合并日志。
    /// 净效果：单次操作 = 1 次扫描且无延迟；连续 3 次操作 = 2 次扫描（首次即时 + 尾部合并 1 次）。
    /// </summary>
    private void SnRefreshList()
    {
        if (_snRefreshReqAt < 0f)
        {
            SnRefreshExec();                        // 首次请求：当帧立即执行
            _snRefreshReqAt = Time.unscaledTime;    // 同时开启静默窗口
            return;
        }
        _snRefreshMerged++;                         // 窗口内又来请求 ⇒ 合并，最后一次生效
        _snRefreshReqAt = Time.unscaledTime;
    }

    /// <summary>v2.8.7：窗口静默满 200ms 且期间有合并 ⇒ 补扫一次（没有合并就什么都不做，避免重复扫）。</summary>
    private void SnRefreshPump()
    {
        if (_snRefreshReqAt < 0f) return;
        if (Time.unscaledTime - _snRefreshReqAt < SnRefreshWindow) return;   // 窗口内还有新请求 → 继续合并
        _snRefreshReqAt = -1f;
        if (_snRefreshMerged <= 0) return;                                  // 首次那次已执行过，窗口空 ⇒ 不重扫
        XinLog.Info("[SN] 重扫合并：窗口内合并 " + _snRefreshMerged + " 次请求，本次只执行 1 次全量重扫");
        _snRefreshMerged = 0;
        SnRefreshExec();
    }

    /// <summary>v2.3.10 原实现：全量重扫 + 重建分组缓存（一次重扫只跑一次 Cell()，绘制期不取）。</summary>
    private void SnRefreshExec()
    {
        SnHub.Refresh(_snFilter);
        SnRebuildGroups();
        _snFlatDirty = true;
    }

    /// <summary>v2.3.10：按标签列（Cell(i,1)）分组。全页唯一一次「遍历全表读标签列」，
    /// 只在 SnRefreshList（即各种刷新/操作按钮回调）里跑，不在绘制期跑。</summary>
    private void SnRebuildGroups()
    {
        _snFlatDirty = true;
        int rows = SnHub.RowCount;
        int tagN = SnHub.TagCount;

        // 骨架：先「全部」，再按 DLL 给的标签注册表顺序（与旧横向排一致，不硬编码清单）
        int cap = tagN + 2;
        string[] ids = new string[cap];
        string[] labels = new string[cap];
        int gN = 1;
        ids[0] = ""; labels[0] = "全部";
        for (int t = 0; t < tagN; t++)
        {
            string id = SnHub.TagIdAt(t);
            if (string.IsNullOrEmpty(id)) continue;
            ids[gN] = id;
            labels[gN] = SnHub.TagDisplayAt(t);
            gN++;
        }
        int otherAt = gN;                       // 兜底组：标签列为空 / 不在注册表里
        ids[otherAt] = "__other__"; labels[otherAt] = "未分类";

        int[] bucket = new int[rows];
        int[] cnt = new int[otherAt + 1];
        for (int i = 0; i < rows; i++)
        {
            string tg = SnHub.Cell(i, 1) ?? "";
            int hit = otherAt;
            if (tg.Length > 0)
            {
                for (int k = 0; k < otherAt; k++)
                {
                    if (SameTag(labels[k], tg) || SameTag(ids[k], tg)) { hit = k; break; }
                }
            }
            bucket[i] = hit;
            cnt[hit]++;
        }

        int total = (cnt[otherAt] > 0) ? (otherAt + 1) : otherAt;
        SnGroup[] list = new SnGroup[total];
        for (int k = 0; k < total; k++)
        {
            int n = (k == 0) ? rows : cnt[k];
            int[] arr = new int[n];
            int p = 0;
            for (int i = 0; i < rows && p < n; i++)
            {
                if (k == 0 || bucket[i] == k) arr[p++] = i;
            }
            list[k] = new SnGroup();
            list[k].Id = ids[k];
            list[k].Label = labels[k];
            list[k].Item = arr;
        }
        _snGroups = list;

        // v2.8.5：按 bucket 把「分类 → 标签色」落到每一行（反射只在刷新时跑一次）。
        // 「全部」组（ids[0] = ""）与「未分类」组不染色 ⇒ null，绘制期沿用默认字色。
        if (_snRowTagColor.Length < rows) _snRowTagColor = new Color32?[rows];
        for (int i = 0; i < rows; i++)
        {
            int b = bucket[i];
            _snRowTagColor[i] = (b > 0 && b < otherAt && ids[b].Length > 0) ? SnHub.TagColor(ids[b]) : null;
        }
    }

    /// <summary>v2.3.10：把「组 + 展开态」摊平成一维显示行（只在 dirty 时重算，几百行也不贵）。
    /// 列名行已改为常驻（见 DrawStorageNet），这里不再推导任何"要不要画"的状态。</summary>
    private void SnEnsureFlat()
    {
        if (!_snFlatDirty) return;
        _snFlatDirty = false;
        int cap = 0;
        for (int g = 0; g < _snGroups.Length; g++)
        {
            cap++;
            if (_snOpen.Contains(_snGroups[g].Id)) cap += _snGroups[g].Item.Length;
        }
        if (_snFlatKind.Length < cap)
        {
            _snFlatKind = new int[cap];
            _snFlatRef = new int[cap];
        }
        int n = 0;
        for (int g = 0; g < _snGroups.Length; g++)
        {
            _snFlatKind[n] = 0;
            _snFlatRef[n] = g;
            n++;
            if (!_snOpen.Contains(_snGroups[g].Id)) continue;
            int[] it = _snGroups[g].Item;
            for (int k = 0; k < it.Length; k++)
            {
                _snFlatKind[n] = 1;
                _snFlatRef[n] = it[k];
                n++;
            }
        }
        _snFlatN = n;
    }

    /// <summary>v2.3.9.2：InRange/CanTake 是反射 Invoke，而 OnGUI 每个 GUI 事件都会把这些行重画一遍；
    /// 用 Time.frameCount 做键，每帧只取一次（点击判定仍每遍都跑，只是读缓存）。</summary>
    private void SnCacheFlags(int rows)
    {
        int fc = Time.frameCount;
        if (fc == _snFlagFrame && rows == _snFlagRows) return;
        _snFlagFrame = fc;
        _snFlagRows = rows;
        if (_snInRange.Length < rows)
        {
            _snInRange = new bool[rows];
            _snCanTake = new bool[rows];
        }
        for (int i = 0; i < rows; i++)
        {
            _snInRange[i] = SnHub.InRange(i);
            _snCanTake[i] = SnHub.CanTake(i);
        }
    }

    private void DrawStorageNet(Rect view)
    {
        SnHub.Bind();
        SnRefreshPump();   // v2.8.7：每帧开头处理挂起请求 —— 首次已即时执行，这里只补「窗口内合并的那一次」

        float w = view.width - HubUi.ScrollbarW;
        float y = 2f;

        // —— DLL 缺席：只提示，不崩 ——
        if (!SnHub.Available)
        {
            HubUi.Group(new Rect(0f, y, w, 20f), "仓库网络");
            y += HubUi.Len(28f);
            HubUi.Small(new Rect(14f, y, w - 28f, 22f), "1_XinStorageNet.dll 未加载 —— 装上后重开面板即可。");
            return;
        }

        // 首次进页签扫一次；之后只在过滤词变化 / 点刷新 / 点操作后重扫。
        if (!_snLoadedOnce)
        {
            _snLoadedOnce = true;
            // v2.3.10：横向类目过滤已撤，列表恒为「全部」——若 DLL 里还留着上个版本的过滤词，
            // 先清掉，否则手风琴会把「被过滤后的残缺列表」当成全部来分组。
            if (!string.IsNullOrEmpty(SnHub.TagFilter))
            {
                string tm, tw;
                if (!SnHub.SetTagOrFail("", out tm, out tw)) SnStatus("清除过滤失败：" + tw);
            }
            SnRefreshList();
        }

        // v2.3.9 模态：弹窗打开期间整页交互一律关掉（行按钮 / 操作按钮 / 搜索框）。
        // 不能只靠遮罩盖住 —— 全视口遮罩会先于弹窗自己的按钮收事件，把「点确认」变成「点遮罩」。
        bool live = !_snTakeDlgOpen;

        int rows = SnHub.RowCount;
        float rowH = 26f;
        // 滚动高度按【扁平化后的显示行数】算：一页里既有大标签行也有（展开后的）物品行，两者同高。
        //   contentH = SnListTop(160, 覆盖状态/搜索/按钮/错误占位四行的实际 136) + SnColHeadH(22, 常驻表头)
        //            + 显示行数 × rowH + SnListTail(78, 底部「全部显示」与提示)
        // 三态手算（G=组数、R=总物品行数、k1/k2=两展开组物品数）—— 常数项现在完全一致，没有任何条件项：
        //   ① 全折叠：     160 + 22 + 26G           + 78 = 260 + 26G
        //   ② 展开两组：   160 + 22 + 26(G+k1+k2)   + 78 = 260 + 26(G+k1+k2)
        //   ③ 单组展开到底：160 + 22 + 26(G+R)       + 78 = 260 + 26(G+R)
        // 实际绘制终点 y = 136(前四行) + 22(表头) + 26×行数 + 62(底部) = 220 + 26×行数 ≤ 上式（留 40px），滚到底够得着。
        SnEnsureFlat();
        int flatN = _snFlatN;
        float contentH = SnListTop + SnColHeadH + flatN * rowH + SnListTail;
        _scrollSn = HubUi.BeginScroll(view, _scrollSn, contentH);

        // —— 状态 ——
        HubUi.Group(new Rect(0f, y, w, 20f), "仓库网络");
        y += HubUi.Len(28f);
        HubUi.Small(new Rect(14f, y, w - 28f, 20f), SnHub.StatusText);
        y += HubUi.Len(22f);

        string last = SnHub.LastMessage;
        if (!string.IsNullOrEmpty(last))
            HubUi.Small(new Rect(14f, y, w - 28f, 20f), "上次归类结果：" + last);
        y += HubUi.Len(26f);   // 常驻占位：没有「上次结果」时留空行，保持布局不跳

        // —— 搜索与操作行 ——
        // v2.4.0 Bug4：搜索框改自绘 EditField(textMode)。原裸 GUI.TextField 在 GUI.matrix
        // 缩放下命中区错位、抢不到编辑态所以没有竖杠；自绘控件自带闪烁竖杠，且支持中文 IME
        // （组合串即时显示）与 ASCII 拼音输入（后端 SearchService 对纯 ASCII 走拼音匹配）。
        float fieldW = Mathf.Max(120f, w - 14f - 480f);   // v1.1.7：为「纠正放错」按钮让位
        bool snFilterEditing;
        string typed = HubUi.EditField(new Rect(14f, y, fieldW, 26f), _snFilter ?? "", "hubSnFilter", 60,
                                       true, 0, out snFilterEditing, live);
        if (live && typed != _snFilter)
        {
            _snFilter = typed;
            SnRefreshList();
            rows = SnHub.RowCount;
        }

        float bx = 14f + fieldW + 8f;
        if (HubUi.Button(new Rect(bx, y, 64f, 26f), "刷新", false, live))
        {
            _snRefreshReqAt = -1f;   // v2.8.6：手动刷新走即时路径（否则 200ms 窗口会让状态栏读到旧行数）
            _snRefreshMerged = 0;
            SnRefreshExec();
            rows = SnHub.RowCount;
            SnStatus("已刷新，命中 " + SnHub.SearchChestCount + " 个箱子（" + rows + " 条记录）");
        }
        bx += 72f;
        if (HubUi.Button(new Rect(bx, y, 96f, 26f), "一键归类", true, live))
        {
            SnHub.Dump();
            // v2.3.8：本地归类同帧执行完，立即重扫让库存实时变化（旧版要手动点刷新才显示）
            SnRefreshList();
            rows = SnHub.RowCount;
            SnStatus("已请求归类，列表已刷新");
        }
        bx += 104f;
        // v1.1.1：把背包里「当前所选分类」的物品放进对应箱子（选「全部」时不可用）
        // v2.3.10：来源改为手风琴里点选的大标签（内存态 _snSelTag）—— 横向类目按钮撤掉后，
        // DLL 侧的过滤词已不再由本页改动，继续读 SnHub.TagFilter 会拿到过期的值。
        bool snHasTag = !string.IsNullOrEmpty(_snSelTag);
        if (HubUi.Button(new Rect(bx, y, 96f, 26f), "放入选中类", false, snHasTag && live))
        {
            string dm, dw;
            bool putOk = SnHub.DumpTagOrFail(_snSelTag, out dm, out dw);
            SnRefreshList();
            rows = SnHub.RowCount;
            if (!putOk) SnStatus("放入失败：" + dw);
            else SnStatus(string.IsNullOrEmpty(dm) ? "已放入选中类，列表已刷新" : dm);
        }
        bx += 104f;
        // v1.1.7：放错纠正 —— 把「放错箱子」的物品转移到符合其标签的最近箱子。
        // 与 SN 的 sn_warehouse_out_of_category 不同：SN 只提示，这里直接可执行。
        if (HubUi.Button(new Rect(bx, y, 96f, 26f), "纠正放错", false, live))
        {
            SnHub.FixMisplaced();
            // v2.3.8：纠正后立即重扫（旧版文案让玩家自己点刷新）
            SnRefreshList();
            rows = SnHub.RowCount;
            SnStatus("已纠正放错的物品，列表已刷新");
        }
        y += HubUi.Len(34f);

        // —— 出错提示（无 领地 / 未进世界）——
        // 常驻占位：无错时留一行空位。否则报错一出现就把整页（含表头）推下去 24px，正是用户要消掉的跳变。
        string err = SnHub.SearchError;
        if (!string.IsNullOrEmpty(err)) HubUi.Small(new Rect(14f, y, w - 28f, 20f), err);
        y += HubUi.Len(24f);

        // —— v2.3.10：分类改为【竖向手风琴】——
        // 旧版是一排横向类目按钮（点一下就把整页按该类过滤）。现在：
        //   · 行首箭头 = 只负责展开/折叠，展开的物品行缩进列在它下面；
        //   · 点名称   = 只负责「当前选中类」（高亮 + 给「放入该类」用），不改列表内容；
        //   · 展开态/选中项只活在内存里（会话级），不写 2_Hub.cfg。
        // 扁平化模型 _snFlatKind/_snFlatRef 是唯一的行映射：滚动高度、绘制、hit-test 共用这一份。
        if (rows == 0)
        {
            HubUi.Small(new Rect(14f, y, w - 28f, 22f),
                SnHub.NoClaim ? "未找到你自己的领地 —— 网络不可用。" : "没有匹配的箱子。");
            y += HubUi.Len(28f);
        }
        else
        {
            float nameW = Mathf.Max(80f, w - 400f);
            // 口径沿用 v2.3.9：5 列反射取格只在 Repaint 阶段取（其它事件里 GUI.Label 是空操作）
            bool rp = Event.current == null || Event.current.type == EventType.Repaint;
            SnCacheFlags(rows);   // v2.3.9.2 口径：InRange/CanTake 每帧只取一次，绘制期不新增反射

            // 列名行常驻：折叠/展开两态的 y 完全相同（见 contentH 注释），展开时不会再把下面整体推一格
            HubUi.Small(new Rect(24f, y, Mathf.Max(80f, w - 420f), 18f), "物品");
            HubUi.Small(new Rect(w - 388f, y, 80f, 18f), "标签");
            HubUi.Small(new Rect(w - 302f, y, 56f, 18f), "距离");
            HubUi.Small(new Rect(w - 242f, y, 56f, 18f), "数量");
            HubUi.Small(new Rect(w - 182f, y, 100f, 18f), "状态");
            y += SnColHeadH;

            for (int f = 0; f < _snFlatN; f++)
            {
                if (_snFlatKind[f] == 0)
                {
                    // —— 大标签行：箭头 + 名称(件数) ——
                    SnGroup grp = _snGroups[_snFlatRef[f]];
                    bool open = _snOpen.Contains(grp.Id);
                    bool sel = SameTag(_snSelTag, grp.Id);
                    // v2.3.22：分类名字色 = 世界里该类箱子标签色（经 SnHub 反射 TagColorTable，同源）。
                    // 「全部」("") 与「未分类」("__other__") 不染色，沿用原按钮配色。
                    Color32? catColor = null;
                    if (grp.Id.Length > 0 && grp.Id != "__other__") catColor = SnHub.TagColor(grp.Id);
                    // 方角条 → 九宫格圆角 13（行高 rowH-2 = 24，ClampRadius 夹到 4 档，四角不再直角）
                    HubUi.Round(new Rect(0f, y, w, rowH - 2f), 13, sel ? HubUi.BgRowHover : HubUi.BgRow);
                    // v2.9.11：名称左对齐、展开箭头紧贴名称右侧；命中区仍是「整行」（与旧的两段按钮合起来等价）
                    string grpName = grp.Label + " (" + grp.Item.Length + ")";
                    float grpNameW = HubUi.MeasureSmall(grpName);
                    if (HubUi.Click(new Rect(0f, y, w, rowH - 2f)))
                    {
                        if (open) _snOpen.Remove(grp.Id); else _snOpen.Add(grp.Id);
                        _snFlatDirty = true;   // 本遍继续用旧模型（hit-test 与绘制必须同源），下一遍重算
                    }
                    Color oldGrpName = GUI.color;
                    if (rp && catColor.HasValue && !sel)
                    {
                        Color32 rc = catColor.Value;   // 未选中时仍按世界里该类箱子标签色着色（与旧的按钮字色同源）
                        Color tc = Color.Lerp(new Color(rc.r / 255f, rc.g / 255f, rc.b / 255f, 1f), Color.white, 0.12f);
                        GUI.color = new Color(tc.r / HubUi.TextFaint.r, tc.g / HubUi.TextFaint.g, tc.b / HubUi.TextFaint.b, 1f);
                    }
                    HubUi.Small(new Rect(12f, y + 2f, Mathf.Max(40f, w - 12f - 22f - HubUi.Len(8f)), rowH - 6f), grpName);   // 名称左对齐
                    GUI.color = oldGrpName;
                    HubUi.Small(new Rect(12f + grpNameW + HubUi.Len(8f), y + 2f, 22f, rowH - 6f), open ? "▾" : "▸");          // 箭头紧跟名称右侧
                    y += rowH;
                    continue;
                }

                // —— 物品行：缩进 24px，沿用原 5 列 + 显示/取出 ——
                int i = _snFlatRef[f];
                Rect row = new Rect(0f, y, w, rowH - 2f);
                bool inRange = _snInRange[i];
                // v2.9.3：装饰层 = 方角底 + 真挖空圆环（原实心 13 圆角在 24 高的行上被夹到 4 档，四角仍露直角）
                HubUi.DecorationLayer(row, 13, inRange ? HubUi.BgRow : HubUi.BgRowOff, HubUi.Line, 1f);
                // v2.8.5：物品名字体按分类着色（色源 = 世界里该类箱子标签色，SnHub.TagColor；
                // 行底色不动）。HubUi.Small 用的字色是 TextFaint，GUI.color 是乘算 —— 先按比例换算出目标色，
                // 再向白色提亮 12% 保证在 BgRow/BgRowOff 底上都读得清（同色系提亮，不改色表本身）。
                Color oldName = GUI.color;
                if (rp && _snRowTagColor.Length > i && _snRowTagColor[i].HasValue)
                {
                    Color32 rc = _snRowTagColor[i].Value;
                    Color tc = Color.Lerp(new Color(rc.r / 255f, rc.g / 255f, rc.b / 255f, 1f), Color.white, 0.12f);
                    GUI.color = new Color(tc.r / HubUi.TextFaint.r, tc.g / HubUi.TextFaint.g, tc.b / HubUi.TextFaint.b, 1f);
                }
                HubUi.Small(new Rect(24f, y, Mathf.Max(60f, nameW - 18f), rowH - 2f), rp ? SnHub.Cell(i, 0) : "");
                GUI.color = oldName;
                HubUi.Small(new Rect(w - 388f, y, 80f, rowH - 2f), rp ? SnHub.Cell(i, 1) : "");
                HubUi.Small(new Rect(w - 302f, y, 56f, rowH - 2f), rp ? SnHub.Cell(i, 2) : "");
                HubUi.Small(new Rect(w - 242f, y, 56f, rowH - 2f), rp ? SnHub.Cell(i, 3) : "");
                // v2.8.6：状态列 = 图标 + 极短词。判定用前缀匹配 —— 插件侧在四词后追加的
                //「（M/N 箱可开）」不破坏判定，括号内容改放悬停尾注，不占列宽。
                string stCell = rp ? SnHub.Cell(i, 4) : "";
                int stKind = HubUi.StNone;
                string stWord = "", stTip = null;
                if (stCell.Length > 0)
                {
                    int lp = stCell.IndexOf('（');
                    stTip = (lp >= 0) ? stCell.Substring(lp) : null;
                    if (stCell.StartsWith("可用")) { stKind = HubUi.StOk; stWord = "可用"; }
                    else if (stCell.StartsWith("已锁定")) { stKind = HubUi.StLock; stWord = "已锁定"; }
                    else if (stCell.StartsWith("超出领地范围")) { stKind = HubUi.StRange; stWord = "超出领地"; }
                    else if (stCell.StartsWith("未加载")) { stKind = HubUi.StUnloaded; stWord = "未加载"; }
                    else stWord = stCell;     // 未知措辞：原样显示，绝不误判成四种之一
                }
                if (stKind != HubUi.StNone)
                {
                    HubUi.StatusIcon(new Rect(w - 182f, y + (rowH - 16f) * 0.5f, 14f, 14f), stKind);
                    HubUi.Small(new Rect(w - 164f, y, 66f, rowH - 2f), stWord);
                }
                else
                {
                    HubUi.Small(new Rect(w - 182f, y, 100f, rowH - 2f), stCell);
                }
                // 悬停尾注：括号里的附加信息（沿用 ToggleRow 那套「悬停才显示」的口径）
                if (rp && stTip != null && HubUi.Hover(row))
                {
                    float tipW = HubUi.CalcValueW(stTip) + 4f;
                    HubUi.BarText(new Rect(w - 44f - tipW, y + 4f, tipW, 16f), stTip);
                }
                if (HubUi.Button(new Rect(w - 40f, y + 2f, 34f, rowH - 6f), "取出", false, _snCanTake[i] && live))
                    OpenSnTakeDialog(i);   // v2.3.9：先弹数量小窗，不直接搬
                y += rowH;
            }
        }

        y += HubUi.Len(6f);
        y += HubUi.Len(30f);

        HubUi.EndScroll();

        // 提示条画在滚动区之外（视口底部固定一行），任何滚动位置都看得见。
        // 原先画在列表末尾：392 行时它落在视口外几十屏，等于所有错误文案都没打。
        if (!string.IsNullOrEmpty(_snTip) && Time.unscaledTime - _snTipTime < 6f)
            HubUi.Small(new Rect(view.x + 14f, view.yMax - 22f, view.width - 30f, 20f), _snTip);

        // v2.3.9：取出数量弹窗（画在滚动区之上，点击遮罩可关闭）
        if (_snTakeDlgOpen) DrawSnTakeDialog(view);
    }

    // —— v2.3.9：取出数量弹窗（模态；取代 v2.3.8 的「常驻档位条」）——
    //
    // 为什么不沿用「一整块覆盖视口的遮罩 GUI.Button」：
    //   IMGUI 的事件按控件绘制顺序分发，全视口遮罩画在弹窗之前，会把弹窗按钮的 MouseDown
    //   一并吞掉 —— 玩家点确认等于点遮罩，弹窗直接关掉、一件也取不出来。
    // 这里改成两道互不重叠的保障，与绘制顺序无关：
    //   ① 遮罩拆成弹窗外的 4 条（上/下/左/右），与弹窗矩形零重叠 → 弹窗按钮永远是那块区域里
    //      唯一能收事件的控件；点任一条遮罩 = 取消（四个出口之一）。
    //   ② 弹窗打开期间 DrawStorageNet 把整页交互置为不可用 → 下层行按钮拿不到 hotControl，
    //      即使点在弹窗内的空白处也不会点穿到后面的行。

    private string _snTakeDlgName = "";

    private void OpenSnTakeDialog(int row)
    {
        // 旧版 XinStorageNet（没有 SearchSlotCount / SearchTake(int,int)）或源槽已空：
        // 拿不到 1…max 的范围就不弹窗，直接退回整组取出的旧路径 —— 绝不出现「点取出没反应」。
        if (!SnHub.HasCountTake || SnHub.SlotCount(row) <= 0)
        {
            string em, ew;
            if (!SnHub.TakeOrFail(row, out em, out ew)) SnStatus("取出失败：" + ew);
            else SnStatus(string.IsNullOrEmpty(em) ? "已整组取出" : em);
            SnRefreshList();
            return;
        }
        _snTakeDlgRow = row;
        _snTakeQty = "1";
        _snTakeDlgName = SnHub.Cell(row, 0) ?? "";
        _snTakeDlgOpen = true;
        _snTakeDlgFocus = false;
        GUI.FocusControl(null);
    }

    private void CloseSnTakeDialog()
    {
        _snTakeDlgOpen = false;
        _snTakeDlgRow = -1;
        _snTakeDlgFocus = false;
        GUI.FocusControl(null);
    }

    /// <summary>
    /// v2.8.5：确认取出 —— 数量**原值直传**（不 clamp、不取整；超限由后端返回提示），
    /// 取完立刻走与「刷新」按钮同一条链路重扫（SnRefreshList），
    /// 该函数不动 _snScroll / _snOpen / _snSelTag ⇒ 滚动位置与展开态原样保留。
    /// </summary>
    private void ConfirmSnTake()
    {
        int row = _snTakeDlgRow;
        if (row < 0 || row >= SnHub.RowCount) { CloseSnTakeDialog(); return; }

        int qty;
        if (!int.TryParse(_snTakeQty ?? "", out qty) || qty < 1)
        {
            // 输入为空 / 非数字 / <1：无有效数量，不调后端（按钮本就是禁用的，这里再兜一道）
            CloseSnTakeDialog();
            SnStatus("取出数量无效");
            return;
        }

        int max = SnHub.HasCountTake ? SnHub.SlotCount(row) : 0;
        if (max <= 0)
        {
            // 数量接口不可用 → 退回整组取出旧路径（不崩、也不静默什么都不做）
            string em, ew;
            bool okTake = SnHub.TakeOrFail(row, out em, out ew);
            CloseSnTakeDialog();
            if (!okTake) SnStatus("取出失败：" + ew);
            else SnStatus(string.IsNullOrEmpty(em) ? "已整组取出（数量接口不可用）" : em);
            SnRefreshList();
            _snFlagFrame = -1;   // v2.8.5：强制下一帧重算 InRange/CanTake，数量列与「取出」可用态同时刷新
            return;
        }

        string e, why;
        bool took = SnHub.TakeNOrFail(row, qty, out e, out why);
        CloseSnTakeDialog();
        if (!took) SnStatus("取出失败：" + why);
        else SnStatus(string.IsNullOrEmpty(e) ? ("已取出 " + qty + " 件") : e);
        SnRefreshList();          // v2.8.7：首次请求当帧就重扫（零延迟）；窗口内连续取出会被合并成一次补扫
        _snFlagFrame = -1;        // 强制下一帧重算 InRange/CanTake
    }

    /// <summary>点击行内「取出」后弹出的数量小窗（− 数字 + 步进 + 快捷档 + 确认/取消）。</summary>
    private void DrawSnTakeDialog(Rect view)
    {
        int row = _snTakeDlgRow;
        if (row < 0 || row >= SnHub.RowCount) { CloseSnTakeDialog(); return; }
        int max = SnHub.HasCountTake ? SnHub.SlotCount(row) : 0;
        if (max <= 0) { CloseSnTakeDialog(); return; }

        // 物品名：非 Repaint 事件里 Cell 被优化成空串，缓存最近一次真实名避免闪烁
        string nm = SnHub.Cell(row, 0);
        if (!string.IsNullOrEmpty(nm)) _snTakeDlgName = nm;

        const float dlgW = 304f * HubUi.LS, dlgH = 178f * HubUi.LS;   // v2.8.9：弹窗随字号同步放大
        float dlgX = view.x + (view.width - dlgW) * 0.5f;
        float dlgY = view.y + Mathf.Max(36f, (view.height - dlgH) * 0.3f);
        Rect dlg = new Rect(dlgX, dlgY, dlgW, dlgH);

        // —— 遮罩：弹窗外的四条（与 dlg 零重叠，理由见上方注释）——
        bool maskHit = false;
        if (GUI.Button(new Rect(view.x, view.y, view.width, Mathf.Max(0f, dlg.y - view.y)),
                       GUIContent.none, GUIStyle.none)) maskHit = true;
        if (GUI.Button(new Rect(view.x, dlg.yMax, view.width, Mathf.Max(0f, view.yMax - dlg.yMax)),
                       GUIContent.none, GUIStyle.none)) maskHit = true;
        if (GUI.Button(new Rect(view.x, dlg.y, Mathf.Max(0f, dlg.x - view.x), dlg.height),
                       GUIContent.none, GUIStyle.none)) maskHit = true;
        if (GUI.Button(new Rect(dlg.xMax, dlg.y, Mathf.Max(0f, view.xMax - dlg.xMax), dlg.height),
                       GUIContent.none, GUIStyle.none)) maskHit = true;
        HubUi.Fill(new Rect(view.x, view.y, view.width, view.height), new Color(0f, 0f, 0f, 0.5f));
        if (maskHit) { CloseSnTakeDialog(); return; }

        // v2.9.0：对话框 13 圆角 + 圆角描边
        HubUi.RoundBorder(dlg, 13, HubUi.Line, 1f, HubUi.BgPanel);

        float pad = HubUi.Len(16f);
        float cx = dlg.x + pad;
        float cy = dlg.y + HubUi.Len(12f);
        float cw = dlgW - pad * 2f;

        HubUi.Group(new Rect(cx, cy, cw, 22f), "取出数量");
        cy += HubUi.Len(28f);
        HubUi.Small(new Rect(cx, cy, cw, 20f),
            "物品：" + (string.IsNullOrEmpty(_snTakeDlgName) ? "?" : _snTakeDlgName));
        cy += HubUi.Len(22f);
        // v2.8.5：上限只作提示，不做 clamp —— 超限由后端返回提示（与银行页口径一致）
        HubUi.Small(new Rect(cx, cy, cw, 20f), "箱内共 " + max + " 件");
        cy += HubUi.Len(24f);

        // 打开即聚焦输入框一次（v2.4.0：自绘焦点，不再用 IMGUI FocusControl）
        if (!_snTakeDlgFocus) { HubUi.FocusField(SnTakeQtyCtl); _snTakeDlgFocus = true; }

        // v2.8.5：唯一输入栏 + 唯一执行按钮（删掉 −/+ 步进与 1件/10件/一半/全部 四个档位）
        // 输入：现成 HubUi.EditField（数字模式 = DigitsOnly，非数字不显示也不占位）；maxLen 9（int 上限内必定可解析）
        // 解析：页面内直接 int.TryParse，空/非法/小于 1 ⇒ 按钮禁用、回车也不执行；原值直传，不 clamp
        const float actW = 104f;
        const float qGap = 8f;
        bool qtyEditing;
        string typed = HubUi.EditField(new Rect(cx, cy, cw - actW - qGap, 28f),
            _snTakeQty ?? "", SnTakeQtyCtl, 9, false, 0, out qtyEditing);
        if (typed != (_snTakeQty ?? "")) _snTakeQty = typed;
        int qNow = 0;
        bool qtyOk = _snTakeQty != null && _snTakeQty.Length > 0
                     && int.TryParse(_snTakeQty, out qNow) && qNow >= 1;
        string actLabel = qtyOk ? ("取出 " + qNow) : "取出";
        if (HubUi.Button(new Rect(cx + cw - actW, cy, actW, 28f), actLabel, true, qtyOk))
            ConfirmSnTake();
        cy += HubUi.Len(38f);

        // 键盘：Enter 确认 / Esc 取消（v2.4.0：信号来自自绘 EditField）
        Event ev = Event.current;
        // 没在编辑任何输入框时按 Esc 也关弹窗（模态兜底）
        if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape
            && !HubUi.IsEditingText)
        { ev.Use(); CloseSnTakeDialog(); return; }
        string dlgCancel = HubUi.ConsumeCancel();
        string dlgCommit = HubUi.ConsumeCommit();
        if (dlgCancel == SnTakeQtyCtl) { CloseSnTakeDialog(); return; }
        if (dlgCommit == SnTakeQtyCtl) { ConfirmSnTake(); return; }

        // 执行按钮已在输入行（唯一一颗「取出 N」）；这里只留一个取消（Esc / 点遮罩同样可关）
        if (HubUi.Button(new Rect(cx, cy, cw, 30f), "取消")) CloseSnTakeDialog();
    }

    /// <summary>画一行开关并处理点击；返回下一行的 y。</summary>
    /// <remarks>
    /// v1.8.1：整块移除跟随鼠标的 tooltip 浮层（`HubUi.Tip`）—— 它正好盖住下一行的简述，
    /// 是「文字被遮挡」的第二个来源。简述本身已在同一行显示，tooltip 属冗余。
    /// 悬停 tooltip 已在 v1.8.1 整块移除，UiTooltip 键也已于 v2.3.16 删除，本方法不再涉及任何 tooltip 逻辑。
    /// </remarks>
    /// <param name="icon">v2.8.3：行首语义图标（HubUi.IcoNone / IcoUi / IcoPerf / IcoInput）。</param>
    /// <param name="tip">v2.8.3：悬停行尾一行提示（≤20 字）；成段说明不再进界面。</param>
    private float SwitchRow(float x, float y, float w, string title, string desc, bool value, bool available,
        Action onToggle, int icon = HubUi.IcoNone, string tip = "")
    {
        Rect row = new Rect(x, y, w, HubUi.RowH);
        bool clicked = HubUi.ToggleRow(row, title, desc, value, available, null, icon, tip);
        if (clicked)
        {
            // v1.9.0 · Bug4 诊断：默认关闭，`hub trace on` 才输出（见 HubDiag）
            HubDiag.Click(title, value);
            onToggle();
            HubDiag.Flipped(title, !value);
        }
        return y + HubUi.RowH + HubUi.Len(8f);
    }

    // 页签 1：性能

    private void DrawPerf(Rect view)
    {
        float w = view.width - HubUi.ScrollbarW;
        // 分辨率 / 窗口尺寸变了（HubUi.Scale 跟着变）→ 之前实测的列宽全部作废重算，
        // 否则 1920×1080 下量出来的宽度会被搬到 1280×720 上继续用（三档分辨率验证会翻车）。
        if (!Mathf.Approximately(_lastScale, HubUi.Scale))
        {
            _lastScale = HubUi.Scale;
            _knobLabelW = -1f;
            _perfBtnW = -1f;      // v2.3.21：随 Scale 作废重测（设计空间虽恒定，与其它实测缓存保持同一作废口径）
            _anchorBtnW = -1f;
            _metricLabelW[0] = 0f;
            _metricLabelW[1] = 0f;
            _metricLabelW[2] = 0f;
            _metricValueW[0] = 0f;
            _metricValueW[1] = 0f;
            _metricValueW[2] = 0f;
            _metricValueRef[0] = null;
            _metricValueRef[1] = null;
            _metricValueRef[2] = null;
        }
        float knobCount = Hub.Perf.PerfTable.Knobs.Length;
        // v1.9.4：用上一帧实测的真实内容高度。原来的估算式（300 + 8行 + 29×40 + 60 = 2032px）
        // 比实际绘制（约 1650px）多出 380px，滚到底是一大片空白 —— 这一项属 Bug 1 的布局缺陷。
        // 第一帧还没有实测值时才退回估算，之后每帧末尾用实际 y 校准。
        float totalH = _perfContentH > 0f ? _perfContentH
                     : (HubUi.Len(210f) + 8f * (HubUi.RowH + HubUi.Len(8f)) + knobCount * HubUi.Len(40f) + HubUi.Len(60f));

        _scrollPerf = HubUi.BeginScroll(view, _scrollPerf, totalH);
        float x = 0f, y = 2f;

        // —— 指标进度条（数据源与指标集合与旧版一致：FPS / 帧时间 / 1% 低）——
        HubUi.Group(new Rect(x, y, w, 20f), "帧率与画质");
        y += HubUi.Len(26f);

        // v2.3.9.2：按帧缓存 —— Meter.AverageMs 每次要累加整个窗口的样本、LowFps 每次要 Copy+Sort，
        // 而 OnGUI 每个 GUI 事件都会把本页重画一遍（改前：每事件全量统计一次）。
        float fps, ms, low;
        SnMeterNow(out fps, out ms, out low);

        y = MetricBar(x, y, w, 0, "FPS", fps / HubUi.Len(120f), MetricText(0, fps, false),
            HubUi.GradeHigh(fps, 45f, 60f));
        y = MetricBar(x, y, w, 1, "帧时间", ms / HubUi.Len(33.3f), MetricText(1, ms, true),
            ms <= 16.7f ? HubUi.Ok : (ms <= 25f ? HubUi.Warn : HubUi.Danger));
        y = MetricBar(x, y, w, 2, "1% 低帧", low / HubUi.Len(120f), MetricText(2, low, false),
            HubUi.GradeHigh(low, 30f, 50f));
        y += HubUi.Len(8f);

        // —— 预设 ——
        HubUi.Group(new Rect(x, y, w, 20f), "画质预设");
        y += HubUi.Len(28f);
        // v2.3.21：6 个按钮（4 预设 + 恢复原始 + 解除限帧）等宽单行排列，右侧剩余宽度给「当前预设」。
        // 按钮宽不再写死 108：按 _btn 样式实测最长文字（4 个汉字）+ 18px 左右内边距，随字号自适应。
        if (_perfBtnW < 0f)
        {
            float maxTw = 0f;
            string[] presetLabels = { "帧率优先", "保视野", "平衡", "画质优先", "恢复原始", "解除限帧" };
            for (int i = 0; i < presetLabels.Length; i++)
                maxTw = Mathf.Max(maxTw, HubUi.CalcBtnW(presetLabels[i]));
            _perfBtnW = Mathf.Ceil(maxTw + 18f);
        }
        const float perfGap = 8f;
        float btnW = _perfBtnW;
        float sixW = 6f * btnW + 5f * perfGap;
        const float statusMinW = 120f;
        // 极端窄内容区兜底：按钮 + 8px 间隔 + 至少 120px 状态文本放不下时，等比压按钮（不小于 56px）。
        if (sixW + perfGap + statusMinW > w)
            btnW = Mathf.Max(56f, (w - perfGap - statusMinW - 5f * perfGap) / 6f);
        sixW = 6f * btnW + 5f * perfGap;
        float bx = x;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "帧率优先", false))
            Hub.Perf.PerfHost.SetPreset(Hub.Perf.PerfPreset.FpsFirst);
        bx += btnW + perfGap;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "保视野", false))
            Hub.Perf.PerfHost.SetPreset(Hub.Perf.PerfPreset.FpsFirstView);
        bx += btnW + perfGap;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "平衡", false))
            Hub.Perf.PerfHost.SetPreset(Hub.Perf.PerfPreset.Balanced);
        bx += btnW + perfGap;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "画质优先", false))
            Hub.Perf.PerfHost.SetPreset(Hub.Perf.PerfPreset.QualityFirst);
        bx += btnW + perfGap;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "恢复原始", false))
            Hub.Perf.PerfHost.Restore();
        bx += btnW + perfGap;
        if (HubUi.Button(new Rect(bx, y, btnW, 32f), "解除限帧", false))
            Hub.Perf.PerfHost.UncapNow();
        string presetNow = Hub.Perf.PerfTable.PresetLabel(Hub.Perf.PerfHost.Current);
        if (_presetText == null || _presetStamp != presetNow)
        {
            _presetStamp = presetNow;
            _presetText = "当前预设：" + presetNow;
        }
        // 状态文本占第 6 个按钮右侧的剩余宽度（至少 8px 间隔），与按钮垂直居中对齐
        HubUi.Value(new Rect(x + sixW + perfGap, y + 8f, Mathf.Max(0f, w - sixW - perfGap), 18f), _presetText);
        y += HubUi.Len(40f);

        string msg = string.IsNullOrEmpty(Hub.Perf.PerfHost.LastMessage)
            ? Hub.Perf.PerfRuntime.LastMessage : Hub.Perf.PerfHost.LastMessage;
        // v1.9.4：这两行原来都是 Small(Rect(...,18f)) —— 长文本被裁尾巴。
        // 改用 SmallWrap：按实测行数铺高，返回值推进 y，不裁字也不压下一行。
        if (!string.IsNullOrEmpty(msg)) { y += HubUi.SmallWrap(new Rect(x, y, w, 18f), msg) + 4f; }
        string err = string.IsNullOrEmpty(Hub.Perf.PerfRuntime.LastError)
            ? Hub.Perf.PerfHost.LastError : Hub.Perf.PerfRuntime.LastError;
        if (!string.IsNullOrEmpty(err))
        {
            // 拼接按原值缓存，不在每帧 OnGUI 里做字符串分配（性能红线）
            if (_perfErrText == null || _perfErrStamp != err)
            {
                _perfErrStamp = err;
                _perfErrText = "最近一次错误：" + err;
            }
            y += HubUi.SmallWrap(new Rect(x, y, w, HubUi.Len(18f)), _perfErrText) + HubUi.Len(4f);
        }
        y += HubUi.Len(6f);

        // —— 帧率条 ——
        HubUi.Group(new Rect(x, y, w, 20f), "帧率条");
        y += HubUi.Len(28f);
        Rect overlayRow = new Rect(x, y, w, HubUi.RowH);
        if (HubUi.ToggleRow(overlayRow, "显示帧率条", "", Hub.Perf.PerfHost.ShowOverlay, true, null,
                HubUi.IcoPerf, "屏幕角落帧率与帧时间"))
        {
            Hub.Perf.PerfHost.ToggleOverlay();
            HubCfg.Save();
        }
        y += HubUi.RowH + HubUi.Len(8f);

        HubUi.Small(new Rect(x, y, w, 18f), "位置");
        y += HubUi.Len(22f);
        // v2.3.21：8 个方向按钮优先单行横排。按钮宽按选中态最长文字「● 地图上方」实测 + 18px 内边距；
        // 内容区放不下 8 个时（极窄分辨率）自动退回 4 列 × 2 行，保证不溢出、不裁切。
        if (_anchorBtnW < 0f)
        {
            float maxTw = 0f;
            for (int i = 0; i < AnchorLabelsOn.Length; i++)
                maxTw = Mathf.Max(maxTw, HubUi.CalcBtnW(AnchorLabelsOn[i]));
            _anchorBtnW = Mathf.Max(64f, Mathf.Ceil(maxTw + 18f));
        }
        const float anchorGap = 8f, anchorH = 32f, anchorStep = 40f;
        float aw = _anchorBtnW;
        int anchorCols = (AnchorLabels.Length * aw + (AnchorLabels.Length - 1) * anchorGap <= w)
            ? AnchorLabels.Length : 4;
        for (int i = 0; i < AnchorLabels.Length; i++)
        {
            float ax = x + (i % anchorCols) * (aw + anchorGap);
            float ay = y + (i / anchorCols) * anchorStep;
            bool on = (i == 0 && Hub.Perf.PerfHost.OverlayAnchor == Hub.Perf.PerfOverlayLayout.AnchorMiniMapAbove)
                   || (i == 1 && Hub.Perf.PerfHost.OverlayAnchor == Hub.Perf.PerfOverlayLayout.AnchorMiniMapBelow)
                   || (i >= 2 && Hub.Perf.PerfHost.OverlayAnchor == AnchorIds[i]);
            // 文本预生成（不带 ● 与带 ● 两套），不在每帧做字符串拼接
            if (HubUi.Button(new Rect(ax, ay, aw, anchorH), on ? AnchorLabelsOn[i] : AnchorLabels[i], on))
            {
                if (i == 0) Hub.Perf.PerfHost.SetOverlayAnchor(Hub.Perf.PerfOverlayLayout.AnchorMiniMapAbove);
                else if (i == 1) Hub.Perf.PerfHost.SetOverlayAnchor(Hub.Perf.PerfOverlayLayout.AnchorMiniMapBelow);
                else Hub.Perf.PerfHost.SetOverlayAnchor(AnchorIds[i]);
                HubCfg.Save();
            }
        }
        int anchorRows = Mathf.CeilToInt(AnchorLabels.Length / (float)anchorCols);
        y += anchorRows * anchorStep + HubUi.Len(4f);


        // —— 持续保持 ——
        Rect keepRow = new Rect(x, y, w, HubUi.RowH);
        if (HubUi.ToggleRow(keepRow, "持续保持画质参数", "", Hub.Perf.PerfHost.KeepAlive, true, null,
                HubUi.IcoPerf, "定时重刷画质项"))
        {
            Hub.Perf.PerfHost.KeepAlive = !Hub.Perf.PerfHost.KeepAlive;
            HubCfg.Save();
        }
        y += HubUi.RowH + HubUi.Len(12f);

        // —— 实体降载（02-005_EntityLod 的距离档，v2.9.4）——
        y = DrawEntityLod(x, y, w);

        // —— 画质旋钮（数字输入 + ↑/↓ 箭头，改完即时生效）——
        HubUi.Group(new Rect(x, y, w, 20f), "画质旋钮");
        y += HubUi.Len(28f);
        if (!_knobLoaded)
        {
            int n = Hub.Perf.PerfTable.Knobs.Length;
            _knobVal = new int[n];
            for (int i = 0; i < n; i++)
            {
                Hub.Perf.PerfKnob k = Hub.Perf.PerfTable.Knobs[i];
                _knobVal[i] = Hub.Perf.PerfRuntime.PrefExists(k) ? Hub.Perf.PerfRuntime.ReadCurrent(k) : -1;
            }
            _knobLoaded = true;
        }
        // v2.3.19：输入框文本缓冲 + 「已同步值」缓存。
        // 原来这两个数组是在 else 分支里惰性分配的，改成数字输入后必须在这里建好，
        // 否则第一帧取 _knobText[i] 就是空引用（编译能过，运行必炸）。
        if (_knobText == null || _knobText.Length != _knobVal.Length)
            _knobText = new string[_knobVal.Length];
        if (_knobTextVal == null || _knobTextVal.Length != _knobVal.Length)
        {
            _knobTextVal = new int[_knobVal.Length];
            for (int j = 0; j < _knobTextVal.Length; j++) _knobTextVal[j] = int.MinValue;
        }
        // v1.9.4：旋钮标签列宽先统一算一次（29 个标签取最宽），所有行共用，
        // 既保证中文不裁，也保证所有输入框起点对齐。
        if (_knobLabelW < 0f) _knobLabelW = KnobLabelWidth(w);
        for (int i = 0; i < Hub.Perf.PerfTable.Knobs.Length; i++)
        {
            Hub.Perf.PerfKnob k = Hub.Perf.PerfTable.Knobs[i];
            Rect row = new Rect(x, y, w, 34f);
            hubKnobLabel(k, row);
            if (_knobVal[i] < 0)
            {
                HubUi.Small(new Rect(row.x + _knobLabelW + 12f, row.y + 7f, Mathf.Max(120f, w - _knobLabelW - 24f), 20f), "（本版本无此项）");
            }
            else
            {
                // v2.3.19：从「拖动条」改成「数字输入 + ↑/↓ 箭头」（用户要求）。
                // 理由：这些旋钮全是**整数档位**（如 视野距离 0~8），拖动条要靠手感停在某一档，
                // 滑条越长越难精确落在相邻一档；输入框 + 箭头是确定性的，改完即时生效。
                // 字形说明：用 ↑ / ↓ 而不是 ▲ / ▼ —— ↑ 在本面板「越↑越吃」里已实证能渲染，
                // ▲▼（U+25B2/B6）属于 Geometric Shapes 块，本游戏字体覆盖未经证实，不冒险。
                string ctl = "hubKnob" + i;
                bool focused = HubUi.IsEditingField(ctl);   // v2.3.20：编辑态由 HubUi 自己维护

                float fieldW = 64f;
                float arrowW = 26f;
                float hintW = 60f;
                float rangeW = 64f;
                float fx = row.x + _knobLabelW + 12f;
                float hintX = row.xMax - hintW;
                float rangeX = hintX - 8f - rangeW;

                // 值被程序侧改过（如预设应用）且本框不在编辑态 → 文本跟着走；
                // 正在编辑时绝不覆盖用户正敲的字符。
                if (_knobText[i] == null || (!focused && _knobTextVal[i] != _knobVal[i]))
                {
                    _knobText[i] = _knobVal[i].ToString();
                    _knobTextVal[i] = _knobVal[i];
                }

                // ↑ / ↓ 逐 1 微调，到边界置灰。
                // 注意：两个按钮必须**每帧无条件绘制**（不能 && 短路跳过），否则布局会跳。
                bool canUp = _knobVal[i] < k.Max;
                bool canDown = _knobVal[i] > k.Min;
                bool hitUp = HubUi.Button(new Rect(fx + fieldW + 6f, row.y + 4f, arrowW, 26f), "↑", false, canUp);
                bool hitDown = HubUi.Button(new Rect(fx + fieldW + 6f + arrowW + 4f, row.y + 4f, arrowW, 26f), "↓", false, canDown);
                if (hitUp && canUp)
                {
                    _knobVal[i] = _knobVal[i] + 1;
                    _knobText[i] = _knobVal[i].ToString();
                    _knobTextVal[i] = _knobVal[i];
                    _knobDirty = i;
                }
                else if (hitDown && canDown)
                {
                    _knobVal[i] = _knobVal[i] - 1;
                    _knobText[i] = _knobVal[i].ToString();
                    _knobTextVal[i] = _knobVal[i];
                    _knobDirty = i;
                }

                // 数字输入框（v2.3.20：自绘控件，点一下就出闪烁竖杠 + 亮边 + 底色变化；
                // 不再用 IMGUI TextField —— 它在 GUI.matrix 下抢不到 hotControl，永远不会画光标）
                bool editing;
                string typed = HubUi.EditField(new Rect(fx, row.y + 5f, fieldW, 26f),
                                               _knobText[i] ?? "", ctl, 4, out editing);
                if (typed != (_knobText[i] ?? ""))
                {
                    _knobText[i] = typed;
                    int tv;
                    if (typed.Length > 0 && int.TryParse(typed, out tv))
                    {
                        int cl = Mathf.Clamp(tv, k.Min, k.Max);
                        if (cl != _knobVal[i])
                        {
                            _knobVal[i] = cl;
                            _knobTextVal[i] = cl;
                            _knobDirty = i;
                        }
                        if (cl != tv) _knobText[i] = cl.ToString();
                    }
                }
                // 失焦时把空框还原成当前值，别留一个空白输入框
                if (!editing && string.IsNullOrEmpty(_knobText[i])) _knobText[i] = _knobVal[i].ToString();


                // 窄面板兜底：右侧放不下「范围 + 提示」时干脆不画，避免和输入框叠字
                bool roomForMeta = rangeX > (fx + fieldW + 6f + arrowW + 4f + arrowW + 12f);
                if (roomForMeta)
                {
                    HubUi.Small(new Rect(rangeX, row.y + 7f, rangeW, 20f), k.Min + "~" + k.Max);
                    HubUi.Small(new Rect(hintX, row.y + 7f, hintW, 20f), k.HigherIsHeavier ? "越↑越吃" : "越↑越省");
                }
            }
            y += HubUi.Len(38f);
        }

        // 改值节流写盘：≤ 每 0.1 秒一次（连点箭头不会每下都打盘）
        if (_knobDirty >= 0 && Time.unscaledTime - _knobWriteAt > 0.1f)
        {
            Hub.Perf.PerfKnob k = Hub.Perf.PerfTable.Knobs[_knobDirty];
            Hub.Perf.PerfRuntime.SnapshotIfMissing();
            if (Hub.Perf.PerfRuntime.WriteKnob(k, _knobVal[_knobDirty]))
            {
                Hub.Perf.PerfRuntime.ApplyGameSide();
                Hub.Perf.PerfHost.LastMessage = k.Label + " → " + _knobVal[_knobDirty];
            }
            _knobWriteAt = Time.unscaledTime;
            _knobDirty = -1;
        }

        // v1.9.4：记录本帧实际用掉的高度，下一帧 BeginScrollView 用它当内容高度 ——
        // 这样滚动条范围与真实内容一致，滚到底不会留 380px 空白。
        _perfContentH = y + 12f;

        HubUi.EndScroll();

        // v2.9.11：滑条右值被挤成「Nm」时，完整「Nm（默认 Nm）」在滚动区外画一次 tooltip
        if (s_elodTipFrame != Time.frameCount && !string.IsNullOrEmpty(s_elodTipText))
        {
            s_elodTipFrame = Time.frameCount;
            float tw = HubUi.MeasureSmall(s_elodTipText);
            float h = HubUi.Len(24f);
            float tipX = s_elodTipAnchor.xMax - tw - HubUi.Len(16f);
            float by = s_elodTipAnchor.yMax + HubUi.Len(4f);
            if (by + h > _perfContentH) by = s_elodTipAnchor.y - h - HubUi.Len(4f);
            Rect box = new Rect(tipX, by, tw + HubUi.Len(16f), h);
            HubUi.RoundBox(box, HubUi.RadiusSm, HubUi.BgCard, HubUi.Line, 1f);
            HubUi.Small(new Rect(box.x + HubUi.Len(8f), box.y + HubUi.Len(3f), tw, HubUi.Len(20f)), s_elodTipText);
        }
    }

    /// <summary>
    /// v2.9.4：实体降载区块 —— 动画范围（远距）/ AI 范围（极远）两条滑条（0~200m，步进 5，0 = 关闭）+「降AI」开关。
    /// 默认值跟随视野距离（动画 = 视野×16；AI = ×1.6 取整到 5 的倍数），只在用户没动过时作为滑条起点。
    /// 落盘目标 = 02-005_EntityLod 自己的 2_EntityLod.cfg（走 LodConfig.Save()），不是 Hub 的 cfg。
    /// 反射不可用 / 字段缺失 / 值非法三条回退路径都在 Hub.Perf.PerfEntityLod 里。
    /// </summary>
    private float DrawEntityLod(float x, float y, float w)
    {
        HubUi.Group(new Rect(x, y, w, 20f), "实体降载（丧尸动作降载范围）");
        y += HubUi.Len(28f);
        if (!Hub.Perf.PerfEntityLod.Available)
        {
            HubUi.Small(new Rect(x, y, w, 18f), "未检测到实体降载插件（02-005_EntityLod），本区块不可用");
            return y + HubUi.Len(26f);
        }
        if (!s_elodLoaded)
        {
            s_elodLoaded = true;
            s_elodAnim = Hub.Perf.PerfEntityLod.AnimMeters;
            s_elodAi = Hub.Perf.PerfEntityLod.AiMeters;
        }
        y = EntityLodSliderRow(x, y, w, "elodAnim", "动画范围（远距）", s_elodAnim,
            delegate(int v) { s_elodAnim = v; },
            delegate(int v) { bool ok = Hub.Perf.PerfEntityLod.SaveAnim(v);
                Hub.Perf.PerfHost.LastMessage = ok ? ("动画范围 → " + v + "m（已写入 2_EntityLod.cfg）") : "动画范围写入失败（见日志）"; });
        y = EntityLodSliderRow(x, y, w, "elodAi", "AI 范围（极远）", s_elodAi,
            delegate(int v) { s_elodAi = v; },
            delegate(int v) { bool ok = Hub.Perf.PerfEntityLod.SaveAi(v);
                Hub.Perf.PerfHost.LastMessage = ok ? ("AI 范围 → " + v + "m（降AI 开启时生效）") : "AI 范围写入失败（见日志）"; });

        Rect aiRow = new Rect(x, y, w, HubUi.RowH);
        if (HubUi.ToggleRow(aiRow, "降AI", "超过 AI 范围时连寻路/攻击一起停（默认关）",
                Hub.Perf.PerfEntityLod.AiEnabled, true, null, HubUi.IcoPerf, "只动 Animator / AI 任务表，不改伤害判定"))
        {
            bool nv = !Hub.Perf.PerfEntityLod.AiEnabled;
            bool ok = Hub.Perf.PerfEntityLod.SaveAiToggle(nv);
            Hub.Perf.PerfHost.LastMessage = ok ? ("降AI " + (nv ? "开" : "关") + "（已写入 2_EntityLod.cfg）") : "降AI 写入失败（见日志）";
        }
        y += HubUi.RowH + HubUi.Len(6f);

        int defAnim = Hub.Perf.PerfEntityLod.DefaultAnimMeters();
        int defAi = Hub.Perf.PerfEntityLod.DefaultAiMeters();
        HubUi.Small(new Rect(x, y, w, 18f),
            "当前 动画 " + Hub.Perf.PerfEntityLod.AnimMeters + "m / AI " + Hub.Perf.PerfEntityLod.AiMeters + "m"
            + "；默认（跟随视野）动画 " + defAnim + "m / AI " + defAi + "m；0 = 关闭该档（不降载）");
        y += HubUi.Len(22f);
        HubUi.Small(new Rect(x, y, w, 18f), "松开滑条即写入内存并落盘 2_EntityLod.cfg；若游戏内未立即变化，用 F1 控制台 entlod 命令重载或重启游戏");
        return y + HubUi.Len(30f);
    }

    /// <summary>实体降载滑条：交互语义与音量滑条一致（拖记静态、松手调 onCommit 落盘一次），轨道走 HubUi 圆角 API。</summary>
    private float EntityLodSliderRow(float x, float y, float w, string id, string label, int value,
                                     Action<int> onDrag, Action<int> onCommit)
    {
        const float rowH = 44f;
        Rect row = new Rect(x, y, w, rowH - 8f);
        // v2.9.11：右值按 MeasureSmall 实测分宽（不再写死 110 → 折行），轨道吃掉剩余宽度并保底 Len(120)
        int def = (id == "elodAnim") ? Hub.Perf.PerfEntityLod.DefaultAnimMeters() : Hub.Perf.PerfEntityLod.DefaultAiMeters();
        string fullTxt = value <= 0 ? "0（关闭）" : (value + "m（默认 " + def + "m）");
        string shortTxt = value <= 0 ? "0（关闭）" : (value + "m");
        float padR = HubUi.Len(12f);
        float fullW = Mathf.CeilToInt(HubUi.MeasureSmall(fullTxt)) + HubUi.Len(6f);
        float shortW = Mathf.CeilToInt(HubUi.MeasureSmall(shortTxt)) + HubUi.Len(6f);
        float minTrack = HubUi.Len(120f);
        bool fitFull = w - HubUi.Len(200f) - padR - fullW >= minTrack;   // 放得下「Nm（默认 Nm）」且轨道仍 ≥120 才用长文案
        float valW = fitFull ? fullW : shortW;
        Rect track = new Rect(x + HubUi.Len(200f), y + HubUi.Len(11f), Mathf.Max(minTrack, w - HubUi.Len(200f) - padR - valW), HubUi.Len(14f));
        bool hover = HubUi.Hover(row);
        bool dragging = (s_elodDrag == id);
        HubUi.RoundBox(row, HubUi.RadiusMd, (hover || dragging) ? HubUi.BgRowHover : HubUi.BgRow,
                       dragging ? HubUi.Accent : (hover ? HubUi.Line : Color.clear), 1f);
        HubUi.Small(new Rect(x + 12f, y + 6f, 190f, 22f), label);
        HubUi.RoundBox(track, HubUi.RadiusSm, (hover || dragging) ? HubUi.Lift(HubUi.BgTrack, 0.18f) : HubUi.BgTrack,
                       (hover || dragging) ? HubUi.Line : Color.clear, 1f);
        float ratio = Mathf.Clamp01(value / (float)Hub.Perf.PerfEntityLod.MaxMeter);
        float fillW = track.width * ratio;
        if (fillW > 1f) HubUi.Round(new Rect(track.x, track.y, fillW, track.height), HubUi.RadiusSm, HubUi.Accent);
        // 默认值刻度：视野换算出的那条线画一条 1px 白线，便于用户一眼看到「推荐值在哪」
        float defX = track.x + track.width * Mathf.Clamp01(def / (float)Hub.Perf.PerfEntityLod.MaxMeter);
        HubUi.Fill(new Rect(defX, track.y - 3f, 1f, track.height + 6f), HubUi.Line);
        float d = (dragging ? 27.5f : (hover ? 25.3f : 22f)) * HubUi.LS;
        Rect handle = new Rect(track.x + fillW - d * 0.5f, track.center.y - d * 0.5f, d, d);
        HubUi.Disc(handle, dragging ? Color.white : HubUi.Text, dragging ? HubUi.Accent : Color.clear, dragging ? 2f : 0f);
        // v2.9.11：单行右值（宽度按 MeasureSmall 实测，不再写死 110 导致折行）；极窄时退成「Nm」，完整文案进悬停提示
        Rect valR = new Rect(track.xMax + padR, y + HubUi.Len(7f), valW, HubUi.Len(22f));
        HubUi.BarText(valR, fitFull ? fullTxt : shortTxt);
        if (!fitFull && HubUi.Hover(valR))
        {
            s_elodTipText = fullTxt;   // 完整文案（含默认值）留给帧末 tooltip
            s_elodTipAnchor = valR;
        }

        Event e = Event.current;
        if (e != null)
        {
            Vector2 mp = HubUi.MousePos();
            Rect grab = new Rect(track.x, row.y, track.width, row.height);
            if (e.type == EventType.MouseDown && grab.Contains(mp))
            {
                s_elodDrag = id;
                onDrag(EntityLodValueFrom(mp.x, track));
                e.Use();
            }
            else if (s_elodDrag == id && e.type == EventType.MouseDrag)
            {
                onDrag(EntityLodValueFrom(mp.x, track));
                e.Use();
            }
            else if (s_elodDrag == id && e.type == EventType.MouseUp)
            {
                int nv = EntityLodValueFrom(mp.x, track);
                onDrag(nv);
                s_elodDrag = null;
                onCommit(nv);
                e.Use();
            }
        }
        return y + rowH;
    }

    /// <summary>鼠标 x → 范围米数：步进 5，夹在 0~200（轨道两端即 0 / 200）。</summary>
    private static int EntityLodValueFrom(float mouseX, Rect track)
    {
        float r = Mathf.Clamp01((mouseX - track.x) / Mathf.Max(1f, track.width));
        int v = Mathf.RoundToInt(r * Hub.Perf.PerfEntityLod.MaxMeter);
        v = Hub.Perf.PerfEntityLod.Round5(v);
        return v < 0 ? 0 : (v > Hub.Perf.PerfEntityLod.MaxMeter ? Hub.Perf.PerfEntityLod.MaxMeter : v);
    }

    private void hubKnobLabel(Hub.Perf.PerfKnob k, Rect row)
    {
        // v1.9.4：宽度用统一实测列宽（_knobLabelW），高度 18 → 22
        // （13px 中文字的行高约 20px，原来 18px 的 Rect 会把下缘裁掉一点）。
        HubUi.Value(new Rect(row.x, row.y + 5f, Mathf.Max(60f, _knobLabelW), 22f), k.Label);
    }

    /// <summary>
    /// 旋钮标签列宽（v1.9.4）：一次实测 29 个标签取最宽，所有行共用同一列宽 ——
    /// 既保证中文不裁，也保证所有滑条起点对齐（每行各算各的，滑条会参差不齐）。
    /// 上限取行宽的 42%，防止极长标签把滑条挤没。结果缓存在 _knobLabelW。
    /// </summary>
    private float KnobLabelWidth(float w)
    {
        float mx = 120f;
        Hub.Perf.PerfKnob[] ks = Hub.Perf.PerfTable.Knobs;
        for (int i = 0; i < ks.Length; i++)
        {
            float tw = HubUi.CalcValueW(ks[i].Label) + 8f;
            if (tw > mx) mx = tw;
        }
        float cap = Mathf.Max(120f, w * 0.42f);
        return Mathf.Min(mx, cap);
    }

    /// <summary>
    /// 指标条（v1.9.4 重排版，Bug 1）：标签 / 进度条 / 数值三段，间距全部 ≥8px。
    ///   · 标签列宽按实测文本宽度（缓存进 _metricLabelW，三个标签是固定串，只量一次）；
    ///   · 数值 Rect 高度 18 → 22（13px 字号行高约 20px，18px 会裁底），宽度按实测；
    ///   · 条宽 = 剩余空间，下限 40px，任何分辨率下都不会被压成负宽。
    /// 原来：标签 72 + 间距 4 + 条 + 间距 6 + 数值 66 —— 两处间距都不到 8px。
    /// </summary>
    private float MetricBar(float x, float y, float w, int slot, string label, float ratio, string valueText, Color color)
    {
        if (slot >= 0 && slot < _metricLabelW.Length && _metricLabelW[slot] <= 0f)
            _metricLabelW[slot] = Mathf.Max(56f, HubUi.CalcValueW(label) + 8f);
        float lw = (slot >= 0 && slot < _metricLabelW.Length && _metricLabelW[slot] > 0f)
                   ? _metricLabelW[slot] : Mathf.Max(56f, HubUi.CalcValueW(label) + 8f);
        float vw;
        if (slot >= 0 && slot < _metricValueW.Length)
        {
            // 数值每帧都会变（FPS 波动），但 MetricText 已保证「值不变就复用同一字符串实例」，
            // 所以按引用比较即可：只有数值文本真的换了一个实例时才做一次 CalcSize，
            // 避免每帧 new GUIContent 造成的 OnGUI 期分配（性能红线）。
            if (_metricValueW[slot] <= 0f || !object.ReferenceEquals(_metricValueRef[slot], valueText))
            {
                _metricValueRef[slot] = valueText;
                _metricValueW[slot] = Mathf.Max(72f, HubUi.CalcValueW(valueText) + 8f);
            }
            vw = _metricValueW[slot];
        }
        else
        {
            vw = Mathf.Max(72f, HubUi.CalcValueW(valueText) + 8f);
        }
        float vx = x + w - vw;
        float bx = x + lw + 8f;
        float barW = vx - 8f - bx;
        if (barW < 40f) barW = 40f;
        HubUi.Small(new Rect(x, y + 3f, lw, 18f), label);
        HubUi.Bar(new Rect(bx, y + 9f, barW, 10f), Mathf.Clamp01(ratio), null, color);
        HubUi.Value(new Rect(vx, y + 1f, vw, 22f), valueText);
        return y + HubUi.Len(28f);
    }

    /// <summary>
    /// 指标数值文本缓存（v1.8.1 去掉每帧 ToString 的堆分配）。
    /// 按 0.1 精度做键，数值不变就复用上一次的字符串实例；slot 0=FPS 1=帧时间 2=1%低帧。
    /// </summary>
    private string MetricText(int slot, float v, bool isMs)
    {
        int key = Mathf.RoundToInt(v * 10f);
        if (_metricKey[slot] != key || _metricText[slot] == null)
        {
            _metricKey[slot] = key;
            _metricText[slot] = isMs ? v.ToString("F1") + " ms" : v.ToString("F1");
        }
        return _metricText[slot];
    }

    // 页签 2：热键

    // v1.9.0：热键页从「只读表」升级为「注册表 + 改键 UI」。
    // 布局分三段（都在同一个 ScrollView 里，滚动偏移沿用 _scrollKeys）：
    //   ① 可改热键：名称/说明 + 键位按钮（点了进入监听）+ 恢复默认
    //   ② 只读热键：外部 DLL / 引擎的，展示 + 标注，不可改
    //   ③ 完整扫描表：原 v1.8.x 的 4 列全表，用于看全模组所有 cfg 热键与冲突
    // 所有改动都不新增 2_Hub.cfg 键（见 HubKeys.cs 头部注释的取舍理由）。

    private const float EditRowH = 52f;
    private const float ReadRowH = 44f;
    private string[][] _keyEditCells;
    private string[][] _keyReadCells;

    // 页签 3：银行（8_XinBank.dll）

    private const string BankAsm = "XinBank";
    private const string BankApiType = "BankApi";

    // 反射缓存：Type.GetType 要遍历 AppDomain 的程序集，而本页每帧都会取余额，只解析一次。
    private static Type _bankApi;
    private static bool _bankTried;
    private static PropertyInfo _bankAvail, _bankBal, _bankCash, _bankMax, _bankLast;
    private static MethodInfo _bankDeposit, _bankDepositBy, _bankWithdraw, _bankClear, _bankFmt;

    /// <summary>
    /// 首次进入银行页时解析 XinBank.BankApi。
    /// 走反射而不是编译期引用：2_Hub.dll 必须能在 8_XinBank.dll 缺失/编译失败时照常启动，
    /// 这是本模组所有「Hub 控其它功能 DLL」的统一姿势（见 UiSwitch）。
    /// </summary>
    private static bool EnsureBankApi()
    {
        if (_bankTried) return _bankApi != null;
        _bankTried = true;
        try
        {
            Type t = Type.GetType(BankApiType + ", " + BankAsm, false);
            if (t == null)
            {
                XinLog.Warn(" 未找到 " + BankApiType + "（" + BankAsm + ".dll 未加载），银行页降级为提示");
                return false;
            }
            _bankAvail = t.GetProperty("Available", BindingFlags.Public | BindingFlags.Static);
            _bankBal = t.GetProperty("Balance", BindingFlags.Public | BindingFlags.Static);
            _bankCash = t.GetProperty("Cash", BindingFlags.Public | BindingFlags.Static);
            _bankMax = t.GetProperty("MaxStack", BindingFlags.Public | BindingFlags.Static);
            _bankLast = t.GetProperty("LastMessage", BindingFlags.Public | BindingFlags.Static);
            _bankDeposit = t.GetMethod("DepositAll", BindingFlags.Public | BindingFlags.Static);
            // v1.10.1：按额存入（Deposit(long)）。与 DepositAll 名字不同，但要按签名精确取，避免将来加重载时歧义。
            _bankDepositBy = t.GetMethod("Deposit", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(long) }, null);
            _bankWithdraw = t.GetMethod("Withdraw", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(long) }, null);
            _bankClear = t.GetMethod("ClearMessage", BindingFlags.Public | BindingFlags.Static);
            _bankFmt = t.GetMethod("Format", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(long) }, null);
            if (_bankBal == null || _bankDeposit == null || _bankWithdraw == null)
            {
                XinLog.Warn(" BankApi 成员不完整（Balance/DepositAll/Withdraw），银行页降级为提示");
                _bankApi = null;
                return false;
            }
            _bankApi = t;
            XinLog.Info(" 银行页已接入 " + BankApiType + "（" + BankAsm + ".dll）");
            return true;
        }
        catch (Exception e)
        {
            XinLog.Warn(" 接入 BankApi 失败：" + e.Message);
            _bankApi = null;
            return false;
        }
    }

    private static bool BankBool(PropertyInfo p)
    {
        if (p == null) return false;
        try { object v = p.GetValue(null, null); return v != null && (bool)v; }
        catch { return false; }
    }

    private static long BankNum(PropertyInfo p)
    {
        if (p == null) return 0L;
        try
        {
            object v = p.GetValue(null, null);
            return (v == null) ? 0L : Convert.ToInt64(v, CultureInfo.InvariantCulture);
        }
        catch { return 0L; }
    }

    private static string BankStr(PropertyInfo p)
    {
        if (p == null) return "";
        try { return (p.GetValue(null, null) as string) ?? ""; }
        catch { return ""; }
    }

    private static string BankMoney(long v)
    {
        try
        {
            if (_bankFmt != null) return (string)_bankFmt.Invoke(null, new object[] { v });
        }
        catch { }
        return v.ToString("#,0", CultureInfo.InvariantCulture);
    }

    private static long BankCall(MethodInfo m, object[] args)
    {
        if (m == null) return 0L;
        try
        {
            object r = m.Invoke(null, args);
            return (r == null) ? 0L : Convert.ToInt64(r, CultureInfo.InvariantCulture);
        }
        catch (Exception e)
        {
            XinLog.Warn(" 银行操作失败：" + e.Message);
            return 0L;
        }
    }

    /// <summary>
    /// v1.10.0：银行页。全部真实读写转发给 8_XinBank.dll 的 BankApi（与商人对话树共用同一份
    /// BankStore 权威余额），本页只负责显示与派发，不含任何业务规则 —— 金额粒度、对账、
    /// 堆叠拆分都在 BankOps 里，此处不复制一份逻辑。
    /// </summary>
    // ============================================================
    // v2.6.0 生涯页（页面编号 2 —— 原热键页空置后的编号，见 TabLabels 注释）
    //   大页签「生涯」→ 三个小页签：血月生涯 / 称号 / 宠物
    //   数据全部反射自 XinBloodMoonCareer.dll 的 BloodMoonCareerApi（只传 string[]/bool，不传自定义类型），
    //   未装该系统时各页显示占位文案，不抛异常。
    // ============================================================
    private int _careerSub;
    private static readonly string[] CareerSubLabels = { "血月生涯", "称号", "宠物" };

    private void DrawCareer(Rect view)
    {
        const float barH = 30f;
        const float bw = 96f;
        const float gap = 8f;
        for (int i = 0; i < CareerSubLabels.Length; i++)
        {
            Rect rb = new Rect(view.x + i * (bw + gap), view.y, bw, barH);
            if (HubUi.Button(rb, CareerSubLabels[i], i == _careerSub)) _careerSub = i;
        }
        Rect body = new Rect(view.x, view.y + barH + 10f, view.width,
                             Mathf.Max(60f, view.height - barH - 10f));
        if (_careerSub == 1) DrawCareerTitles(body);
        else if (_careerSub == 2) DrawCareerPets(body);
        else DrawCareerOverview(body);
    }

    private void DrawCareerOverview(Rect view)
    {
        string[] lines = BloodMoonBridge.Overview();
        if (lines == null || lines.Length == 0)
        {
            HubUi.Small(new Rect(view.x, view.y + 6f, view.width, 22f),
                "血月激励系统未加载：把 XinBloodMoonCareer.dll 放进 plugins 后重启游戏。");
            return;
        }
        float w = view.width - HubUi.ScrollbarW;
        // v2.8.2：原来每行固定 22px 高 + 单行样式（_small 不折行、clipping=Clip），
        // 长行（如「佩戴称号: …」）宽度一超就被裁掉尾巴，且高度不随内容变 ⇒ 看着被压扁、与邻行挤在一起。
        // 现改为**先实测再绘制**：组标题行按 Group 实际占用（28f），正文行用 SmallWrap 折行并按其返回高度推进 y；
        // totalH 由同一套实测值累加而来，绝不缩字号、绝不裁字。
        const float groupH = 28f * HubUi.LS;
        const float lineGap = 4f * HubUi.LS;
        float totalH = HubUi.Len(2f) + HubUi.Len(10f);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line == null) continue;
            if (line.StartsWith("—")) totalH += groupH;
            else totalH += HubUi.SmallWrapHeight(w, line) + lineGap;
        }

        _scrollCareer = HubUi.BeginScroll(view, _scrollCareer, totalH);
        try
        {
            float y = 2f;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line == null) continue;
                if (line.StartsWith("—"))
                {
                    HubUi.Group(new Rect(0f, y, w, 20f), line.Trim('—', ' '));
                    y += groupH;
                }
                else
                {
                    y += HubUi.SmallWrap(new Rect(HubUi.Len(0f), y, w, HubUi.Len(18f)), line) + lineGap;
                }
            }
        }
        finally
        {
            // hub-fix：BeginScroll 是 GUI.BeginScrollView，必须配对 EndScroll，否则 clip 不弹出，
            // 后续 DrawFooter 会被画进滚动内容坐标里（症状：刷新/关闭按钮跑到面板中间）
            HubUi.EndScroll();
        }
    }

    private void DrawCareerTitles(Rect view)
    {
        string[] rows = BloodMoonBridge.TitleRows();
        if (rows == null || rows.Length == 0)
        {
            HubUi.Small(new Rect(view.x, view.y + 6f, view.width, 22f),
                "血月激励系统未加载：把 XinBloodMoonCareer.dll 放进 plugins 后重启游戏。");
            return;
        }
        float w = view.width - HubUi.ScrollbarW;
        const float stepGap = 8f * HubUi.LS;
        const float headGap = 4f * HubUi.LS;   // 标题与简述之间
        float titleW = Mathf.Max(80f, w - 180f);   // 右侧给「佩戴/卸下」按钮让位（原口径不变）

        // v2.8.2：标题/简述原来是 RowTitle/RowDesc + 固定 30px/20px 高、宽度写死 w-180，
        // 长称号名（如「佩戴称号: 万户…」这类）一超出就被 Clip 裁掉尾巴（宿主截图即此因）。
        // v2.9.11：称号格改「单行定高」—— 标题超宽由 HubUi.TrimTo 补「…」，不再换行撑高行块（行高 = 标题行高 + 间距 + 简述行高）
        float headH0 = HubUi.Len(24f);
        float descH0 = HubUi.Len(18f);
        float totalH = HubUi.Len(2f) + HubUi.Len(12f);
        for (int i = 0; i < rows.Length; i++)
        {
            string[] pp = rows[i].Split('|');
            if (pp.Length < 5) continue;
            totalH += headH0 + headGap + descH0 + stepGap;
        }

        _scrollTitles = HubUi.BeginScroll(view, _scrollTitles, totalH);
        try
        {
            float y = 2f;
            for (int i = 0; i < rows.Length; i++)
            {
                string[] p = rows[i].Split('|');
                if (p.Length < 5) continue;
                string id = p[0], label = p[1], desc = p[2];
                bool unlocked = p[3] == "1";
                bool equipped = p[4] == "1";

                string head = TitleHead(p);
                float headH = headH0;
                float descH = descH0;
                HubUi.DrawRowTitleWrap(new Rect(0f, y, titleW, headH), head);   // 内部走 TrimTo 单行截断（超宽补「…」）
                HubUi.DrawRowDescWrap(new Rect(0f, y + headH + headGap, titleW, descH), desc);

                // 同组更高档**正在佩戴**时，本档按钮显示「已佩戴更高等级称号」而不是「佩戴」。
                // 仍可点击：点了就换成戴这一档（后端做同组互斥替换，不会重复佩戴）。
                bool hasHigher = p.Length >= 6 && p[5] == "1";
                Rect btn = new Rect(w - 168f, y + 2f, 160f, 26f);
                if (unlocked)
                {
                    string btnText = equipped ? "卸下" : (hasHigher ? "已佩戴更高等级称号" : "佩戴");
                    if (HubUi.Button(btn, btnText, equipped || hasHigher))
                        BloodMoonBridge.Equip(id);
                }
                else HubUi.Small(btn, "锁定");

                y += headH + headGap + descH + stepGap;
            }
        }
        finally
        {
            HubUi.EndScroll();   // hub-fix：与 BeginScroll 配对
        }
    }

    /// <summary>v2.8.2：称号行的显示名（名称 + 状态后缀），测量与绘制共用同一份拼装口径。</summary>
    private static string TitleHead(string[] p)
    {
        if (p == null || p.Length < 5) return string.Empty;
        return p[1] + (p[4] == "1" ? "   ★ 已佩戴" : (p[3] == "1" ? "   （可佩戴）" : "   （未解锁）"));
    }

    private void DrawCareerPets(Rect view)
    {
        string[] lines = BloodMoonBridge.Pets();
        if (lines == null || lines.Length == 0)
        {
            HubUi.Small(new Rect(view.x, view.y + 6f, view.width, 22f),
                "血月激励系统未加载：把 XinBloodMoonCareer.dll 放进 plugins 后重启游戏。");
            return;
        }
        float w = view.width - HubUi.ScrollbarW;
        // v2.8.2：同总览页口径 —— 固定 24px 单行改「实测折行高度」，长度超宽自动换行，不再被 Clip 裁尾。
        const float lineGap = 4f * HubUi.LS;
        float totalH = HubUi.Len(2f) + HubUi.Len(10f);
        for (int i = 0; i < lines.Length; i++)
            if (lines[i] != null) totalH += HubUi.SmallWrapHeight(w, lines[i]) + lineGap;

        _scrollPets = HubUi.BeginScroll(view, _scrollPets, totalH);
        try
        {
            float y = 2f;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null) continue;
                y += HubUi.SmallWrap(new Rect(HubUi.Len(0f), y, w, HubUi.Len(18f)), lines[i]) + lineGap;
            }
        }
        finally
        {
            HubUi.EndScroll();   // hub-fix：与 BeginScroll 配对
        }
    }

    /// <summary>
    /// 反射桥：控制中心（Hub 程序集）→ 血月激励系统（XinBloodMoonCareer 程序集）。
    /// 只走公开静态方法，取不到就返回 null 让页面显示占位（跨 DLL 缺件不允许崩）。
    /// </summary>
    internal static class BloodMoonBridge
    {
        internal static System.Type _t;   // v2.9.9：宠物页 PetBridge 复用同一缓存

        // 刻意不用「探测一次就锁死」的缓存：Hub 可能先于 BepInEx 插件加载，
        // 首次取不到若把 null 缓存下来，之后即使插件就绪也永远显示「未加载」。
        // 只在成功时缓存，失败下次重试。
        static System.Type T
        {
            get
            {
                if (_t == null)
                {
                    try { _t = System.Type.GetType("BloodMoonCareerApi, XinBloodMoonCareer", false); }
                    catch { _t = null; }
                }
                return _t;
            }
        }

        static string[] CallArray(string method)
        {
            try
            {
                var t = T;
                if (t == null) return null;
                var mi = t.GetMethod(method, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (mi == null) return null;
                return mi.Invoke(null, null) as string[];
            }
            catch { return null; }
        }

        public static string[] Overview() { return CallArray("GetOverviewLines"); }
        public static string[] TitleRows() { return CallArray("GetTitleRows"); }
        public static string[] Pets() { return CallArray("GetPetLines"); }

        public static void Equip(string id)
        {
            try
            {
                var t = T;
                if (t == null) return;
                var mi = t.GetMethod("EquipTitle", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (mi == null) return;
                mi.Invoke(null, new object[] { string.IsNullOrEmpty(id) ? "" : id });
            }
            catch { }
        }
    }

    private void DrawBank(Rect view)
    {
        float w = view.width - HubUi.ScrollbarW;
        // v2.8.4：银行页只剩四段（组标题 / 余额卡 / 方向分段 / 输入行 / 结果卡），高度逐段镜像实绘：
        //   组标题 28 / 余额卡 116 + 间距 20 / 方向分段 30 + 间距 10 / 输入行 36 + 间距 14 / 结果卡 40 + 20 / 段尾 10
        float totalH = HubUi.Len(28f) + HubUi.Len(116f) + HubUi.Len(20f) + HubUi.Len(30f) + HubUi.Len(10f)
                     + HubUi.Len(36f) + HubUi.Len(14f) + HubUi.Len(40f) + HubUi.Len(20f) + HubUi.Len(10f);
        _scrollBank = HubUi.BeginScroll(view, _scrollBank, totalH);
        try
        {
        float x = 0f, y = 2f;

        HubUi.Group(new Rect(x, y, w, 20f), "银行（公爵币账户）");
        y += HubUi.Len(28f);

        bool ok = EnsureBankApi();
        bool avail = ok && BankBool(_bankAvail);
        long bal = ok ? BankNum(_bankBal) : 0L;
        long cash = ok ? BankNum(_bankCash) : 0L;
        long maxStack = ok ? BankNum(_bankMax) : 0L;

        // —— 余额卡片 ——
        Rect card = new Rect(x, y, w, 116f);
        HubUi.Card(card);
        float cx = card.x + 16f;
        float cw = card.width - 32f;
        HubUi.Small(new Rect(cx, card.y + 14f, cw, 18f), "账户余额（购买时优先扣这里）");
        HubUi.Title(new Rect(cx, card.y + 34f, cw, 34f), BankMoney(bal));
        HubUi.Small(new Rect(cx, card.y + 74f, cw, 18f),
                    "身上实体币 " + BankMoney(cash) + "　·　单堆上限 " + maxStack);
        if (!ok)
        {
            HubUi.Small(new Rect(cx, card.y + 92f, cw, 18f), "8_XinBank.dll 未加载，银行功能不可用");
        }
        else if (!avail)
        {
            HubUi.Small(new Rect(cx, card.y + 92f, cw, 18f), "正在解析货币物品，请稍候（进入世界后自动就绪）");
        }
        y = card.yMax + HubUi.Len(20f);

        // ② 方向分段（两颗胶囊；选中态 primary；切换只改方向，不清空输入框）
        bool can = ok && avail;
        const float gap = 8f;
        const float segW = 96f;
        const float rowH = 36f * HubUi.LS;   // v2.8.9：输入行高随字号放大
        const float fieldW = 240f;
        if (HubUi.Button(new Rect(x, y, segW, 30f), "存入", _bankDir == 0, can)) _bankDir = 0;
        if (HubUi.Button(new Rect(x + segW + 6f, y, segW, 30f), "取出", _bankDir == 1, can)) _bankDir = 1;
        y += HubUi.Len(30f) + HubUi.Len(10f);

        // ③ 唯一输入栏 + 唯一执行按钮。
        //    输入：读现成的 HubUi.EditField（5 参重载 = 数字模式），内部 DigitsOnly 逐字符只放行 0~9，
        //    字母等非数字字符**不显示也不占位**；maxLen = 18（long 上限内 18 位必定可解析）。
        //    解析：页面内直接 long.TryParse，失败/为空 ⇒ 无有效金额（按钮禁用、不调后端）；
        //    **不做 clamp / 不取整 / 不加千分位**，参数就是用户输入的数值本身。
        bool editing;
        string txt = HubUi.EditField(new Rect(x, y, fieldW, rowH), _bankAmtText, BankAmtCtl, 18, out editing);
        if (txt != _bankAmtText) _bankAmtText = txt;
        long amt = 0L;
        bool amtOk = _bankAmtText.Length > 0 && long.TryParse(_bankAmtText, out amt);
        string actLabel = (_bankDir == 0 ? "存入 " : "取出 ")
                        + (amtOk ? amt.ToString(System.Globalization.CultureInfo.InvariantCulture) : "");
        // 回车 = 同一动作：EditField 在 Return/KeypadEnter 时把字段名写进 commit 槽，这里取用后即清零。
        bool enter = (HubUi.ConsumeCommit() == BankAmtCtl);
        if (HubUi.Button(new Rect(x + fieldW + gap, y, w - fieldW - gap, rowH), actLabel, true, can && amtOk)
            || (enter && can && amtOk))
        {
            if (_bankDir == 0)
            {
                if (_bankDepositBy != null) BankCall(_bankDepositBy, new object[] { amt });
            }
            else
            {
                BankCall(_bankWithdraw, new object[] { amt });
            }
            _bankAmtText = "";
        }
        y += rowH + HubUi.Len(14f);

        // ④ 结果卡（原位置、原数据源 BankApi.LastMessage；空态不新增控件，只在同一 msgR 里画一句占位）
        string msg = ok ? BankStr(_bankLast) : "";
        Rect msgR = new Rect(x, y, w, 40f);
        HubUi.Card(msgR);
        if (!string.IsNullOrEmpty(msg))
            HubUi.SmallWrap(new Rect(msgR.x + 12f, msgR.y + 10f, msgR.width - 24f, 20f), msg);
        else
        {
            // v2.9.11：空态占位 —— 用 TextFaint 直写（不是 Small 的固定色），卡高 40px 与 totalH 都不动
            Color oldFaint = GUI.color;
            GUI.color = HubUi.TextFaint;
            GUI.Label(new Rect(msgR.x + 12f, msgR.y + 10f, msgR.width - 24f, 20f), "操作结果会显示在这里");
            GUI.color = oldFaint;
        }
        y = msgR.yMax + HubUi.Len(20f);
        }
        finally
        {
            HubUi.EndScroll();   // v2.8.4：与 BeginScroll 配对，异常时也不漏弹出 GUIClip
        }
    }

    private void DrawHotkeys(Rect view)
    {
        // 只有"尚未扫描过"才走这里；若已扫描但无未关联项（cached 非空为空），
        // 仍要画下方①/②段（已注册热键），并在③段提示"无未关联配置热键"。
        if (!_hotkeyScanned)
        {
            if (Time.realtimeSinceStartup - lastScanTime > 2f)
            {
                Refresh();
                lastScanTime = Time.realtimeSinceStartup;
            }
            HubUi.Small(new Rect(view.x, view.y + 4f, view.width, 20f), "正在扫描热键…");
            return;
        }

        // —— 改键监听提示：固定在滚动区上方，不随内容滚走 ——
        float noticeH = 0f;
        if (HubKeys.Listening)
        {
            noticeH = 26f;
            string hint = HubKeys.ListenHint ?? "";
            bool bad = hint.Length > 0 && hint[0] == '✗';
            HubUi.Fill(new Rect(view.x, view.y + 3f, 2f, 18f), bad ? HubUi.Danger : HubUi.Accent);
            HubUi.Small(new Rect(view.x + 8f, view.y + 3f, view.width - 8f, 20f), hint);
        }
        Rect sv = new Rect(view.x, view.y + noticeH, view.width, Mathf.Max(60f, view.height - noticeH));

        float w = view.width - HubUi.ScrollbarW;
        float rowH = 28f;

        int editN = 0;
        for (int i = 0; i < HubKeys.All.Count; i++)
        {
            if (HubKeys.All[i].Editable) editN++;
        }
        // v2.8.2：删掉「只读热键」整段后，高度同步去掉该段（28 + readN*(ReadRowH+6) + 10），
        // 剩「可改热键」+「未关联的配置热键与冲突诊断」两段，口径与实绘逐项对齐。
        float totalH = HubUi.Len(28f) + editN * (EditRowH + HubUi.Len(8f)) + HubUi.Len(10f)
                     + HubUi.Len(28f) + cached.Count * rowH
                     + (cached.Count == 0 ? HubUi.Len(22f) : HubUi.Len(8f));

        if (_hotkeyCells == null || _hotkeyCells.Length != cached.Count
            || _keyEditCells == null || _keyReadCells == null
            || Mathf.Abs(_hotkeyWidth - w) > 0.5f)
            BuildHotkeyCells(w);

        _scrollKeys = HubUi.BeginScroll(sv, _scrollKeys, totalH);
        try
        {
        float x = 0f, y = 2f;

        // ① 可改热键
        HubUi.Group(new Rect(x, y, w, 20f), "可改热键（点右侧键位进入监听，按下新组合立即生效）");
        y += HubUi.Len(28f);
        for (int i = 0; i < HubKeys.All.Count; i++)
        {
            HotkeyBinding b = HubKeys.All[i];
            if (!b.Editable) continue;
            DrawKeyEditRow(x, y, w, b, (i < _keyEditCells.Length) ? _keyEditCells[i] : null);
            y += EditRowH + HubUi.Len(8f);
        }
        y += HubUi.Len(10f);

        // v2.8.2：原「② 只读热键（外部 DLL / 引擎，本面板不改）」整段撤销 —— 宿主反馈无价值：
        //   「镭射指示器开关 F」其实是引擎的「激活物品」键（Editable=false，本面板本来也改不了），
        //   「小地图显示切换」读的是 2_minimap.xml 出厂即为空的 ToggleKey，且面板已有小地图开关可代。
        // HubKeys 里的两条只读登记与 DrawKeyReadRow 方法体**保留不删**（删登记要动 PollAll/冲突检测，风险不划算），
        // 这里只是不再有调用点；登记数据仍参与冲突诊断与折旧检查。

        // ③ 仅列未接入注册表的配置热键；上面「可改热键」段不在此重复展示。
        HubUi.Group(new Rect(x, y, w, 20f), "未关联的配置热键与冲突诊断（已注册项见上方）");
        y += HubUi.Len(28f);
        if (cached.Count == 0)
        {
            HubUi.Small(new Rect(x + 14f, y, w - 28f, 18f), "无未关联配置热键（所有配置热键均已接入本面板注册表）");
            y += HubUi.Len(22f);
        }
        else
        {
            float col1 = 0f, col2 = 200f, col3 = 350f, col4 = w - 80f;
            float ly = y;
            bool alt = false;
            for (int idx = 0; idx < cached.Count; idx++)
            {
                HotkeyEntry e = cached[idx];
                string[] cell = _hotkeyCells[idx];
                Rect row = new Rect(0f, ly, w, rowH - 2f);
                if (e.Conflict) HubUi.Round(row, 4, new Color(HubUi.Danger.r, HubUi.Danger.g, HubUi.Danger.b, 0.14f));
                else if (alt) HubUi.Round(row, 4, new Color(1f, 1f, 1f, 0.025f));
                alt = !alt;

                Color tc = e.Conflict ? HubUi.Danger : HubUi.Text;
                Color old = GUI.color;
                GUI.color = tc;
                GUI.Label(new Rect(col1 + 8f, ly + 4f, col2 - col1 - 12f, 20f), cell[0], HotkeyTextStyle(tc));
                GUI.Label(new Rect(col2, ly + 4f, col3 - col2 - 8f, 20f), cell[1], HotkeyTextStyle(tc));
                GUI.Label(new Rect(col3, ly + 4f, col4 - col3 - 8f, 20f), cell[2], HotkeyDimStyle());
                GUI.Label(new Rect(col4, ly + 4f, 76f, 20f), cell[3], HotkeyTextStyle(e.Conflict ? HubUi.Danger : HubUi.Text));
                GUI.color = old;
                ly += rowH;
            }
        }
        }
        finally
        {
            HubUi.EndScroll();   // v2.8.2：与 BeginScroll 配对，异常时也不漏弹出 GUIClip
        }
    }

    /// <summary>可改热键的一行：名称/说明 + 键位按钮 + 恢复默认。</summary>
    private void DrawKeyEditRow(float x, float y, float w, HotkeyBinding b, string[] cell)
    {
        Rect row = new Rect(x, y, w, EditRowH);
        bool listening = HubKeys.Listening && HubKeys.ListeningId == b.Id;
        // v2.9.0：行 8 圆角；监听态用圆角描边（1.5 线宽）
        if (listening) HubUi.RoundBox(row, 8, HubUi.AccentSoft, HubUi.Accent, 1.5f);
        else HubUi.Round(row, 8, HubUi.BgRow);

        string name = cell != null ? cell[0] : b.Name;
        string desc = cell != null ? cell[1] : b.Owner;
        HubUi.RowTitle(new Rect(x + 14f, y + 7f, w - 316f, 24f), name);
        HubUi.RowDesc(new Rect(x + 14f, y + 29f, w - 316f, 20f), desc);

        string cur = HubKeys.SafeRead(b);
        if (string.IsNullOrEmpty(cur)) cur = "未设置";

        Rect keyBtn = new Rect(x + w - 300f, y + 12f, 180f, 28f);
        Rect defBtn = new Rect(x + w - 112f, y + 12f, 96f, 28f);
        if (HubUi.Button(keyBtn, listening ? "监听中…" : cur, false)) HubKeys.BeginListen(b);

        bool canDefault = !string.IsNullOrEmpty(b.Default) && cur != b.Default;
        if (HubUi.Button(defBtn, "恢复默认", false, canDefault)) RestoreDefaultKey(b);
    }

    /// <summary>只读热键的一行：名称/说明 + 键位文字。</summary>
    private void DrawKeyReadRow(float x, float y, float w, HotkeyBinding b, string[] cell)
    {
        Rect row = new Rect(x, y, w, ReadRowH);
        HubUi.Round(row, 6, HubUi.BgRowOff);   // cap = floor((ReadRowH-2)/2) ≥ 6，不会退回方角
        string name = cell != null ? cell[0] : b.Name;
        string desc = cell != null ? cell[1] : b.Owner;
        HubUi.RowTitle(new Rect(x + 14f, y + 4f, w - 316f, 22f), name);
        HubUi.RowDesc(new Rect(x + 14f, y + 23f, w - 316f, 18f), desc);
        string cur = HubKeys.SafeRead(b);
        if (string.IsNullOrEmpty(cur)) cur = "未设置";
        HubUi.Value(new Rect(x + w - 300f, y + 13f, 288f, 20f), cur);
        // v2.9.3：本行底框在文字之前画，这里只补一层真挖空圆环（环内透明，不会盖掉上面的文字）
        HubUi.RoundRing(row, 8, HubUi.Line, 1f);
    }

    /// <summary>恢复某一项的默认键位（同样过一遍冲突检测）。</summary>
    private void RestoreDefaultKey(HotkeyBinding b)
    {
        if (b == null || !b.Editable || string.IsNullOrEmpty(b.Default)) return;
        string conflict = HubKeys.CheckConflict(b.Default, b.Id);
        if (conflict != null)
        {
            XinLog.Info(" 恢复默认被拒：" + b.Name + " 默认键 " + b.Default + " —— " + conflict);
            return;
        }
        string old = HubKeys.SafeRead(b);
        try
        {
            if (b.Write != null) b.Write(b.Default);
            HubKeys.SetOverride(b.Id, b.Default);
            HubKeys.SaveOverrides();
            Refresh();
        }
        catch (Exception e)
        {
            XinLog.Err(" 恢复默认键位失败: " + e.Message);
            return;
        }
        XinLog.Info(" 热键已恢复默认：" + b.Name + " " + (old == null ? "(未设置)" : old)
                + " → " + b.Default + "（已写入配置，立即生效）");
    }

    private float _hotkeyWidth = -1f;
    private static readonly string[] HotkeyStateLabels = { "正常", "冲突" };

    /// <summary>把热键表每行的 4 列文本一次性算好（含 Ellipsis 截断），滚动与重绘时零分配。</summary>
    private void BuildHotkeyCells(float w)
    {
        float col2 = 200f, col3 = 350f, col4 = w - 80f;
        _hotkeyWidth = w;
        _hotkeyCells = new string[cached.Count][];
        for (int i = 0; i < cached.Count; i++)
        {
            HotkeyEntry e = cached[i];
            string mod = e.ModName + (string.IsNullOrEmpty(e.Section) ? "" : " / " + e.Section);
            _hotkeyCells[i] = new string[]
            {
                Ellipsis(e.Name, col2 - 12f, 13),
                Ellipsis(e.Display, col3 - col2 - 8f, 13),
                Ellipsis(mod, col4 - col3 - 8f, 13),
                HotkeyStateLabels[e.Conflict ? 1 : 0]
            };
        }

        // v1.9.0：注册表两段的静态文本（名称 / 说明）也一次算好，滚动时零分配
        int n = HubKeys.All.Count;
        _keyEditCells = new string[n][];
        _keyReadCells = new string[n][];
        float tw = w - 316f;
        for (int i = 0; i < n; i++)
        {
            HotkeyBinding b = HubKeys.All[i];
            string desc;
            if (!string.IsNullOrEmpty(b.Note)) desc = b.Owner + " · " + b.Note;
            else desc = "管辖方：" + b.Owner + " · 写入配置后立即生效，重启保持";
            string[] cell = new string[]
            {
                Ellipsis(b.Name, tw, 15),
                Ellipsis(desc, tw, 12)
            };
            if (b.Editable) _keyEditCells[i] = cell;
            else _keyReadCells[i] = cell;
        }
    }

    private static GUIStyle _hotKeyStyle, _hotKeyDim;

    private static GUIStyle HotkeyTextStyle(Color c)
    {
        if (_hotKeyStyle == null) { _hotKeyStyle = new GUIStyle(GUI.skin.label); _hotKeyStyle.fontSize = 12; }
        _hotKeyStyle.normal.textColor = c;
        return _hotKeyStyle;
    }

    private static GUIStyle HotkeyDimStyle()
    {
        if (_hotKeyDim == null)
        {
            _hotKeyDim = new GUIStyle(GUI.skin.label);
            _hotKeyDim.fontSize = 12;
            _hotKeyDim.normal.textColor = HubUi.TextDim;
        }
        return _hotKeyDim;
    }

    /// <summary>按字号粗估宽度做截断，避免 GUI.Label 把文字硬切掉（中文按 1em、西文按 0.55em）。</summary>
    private static string Ellipsis(string s, float width, int fontSize)
    {
        if (string.IsNullOrEmpty(s)) return "";
        float acc = 0f;
        int i = 0;
        for (; i < s.Length; i++)
        {
            float cw = (s[i] > 0x2E80) ? fontSize : fontSize * 0.55f;
            if (acc + cw > width - fontSize) break;   // 末尾给省略号留一格
            acc += cw;
        }
        if (i >= s.Length) return s;
        return s.Substring(0, Mathf.Max(1, i)) + "…";
    }
}

/// <summary>Alt 修饰键独占：按住 Alt 时，屏蔽游戏本体快捷键。</summary>
public static class AltGuard
{
    // —— v2.3.11：Alt「失焦毒化」防护 ——
    // 事故形态（用户报「无法放置方块」，且一行日志都没有）：
    //   Alt+Tab 之后 Windows/Unity 可能**持续**报 Alt 处于按下（GetKey 恒 true，直到再按一下 LeftAlt 再松开），
    //   于是 Block 恒真 → Patch_vpInput_* 全部返回 false、Patch_Hub_FreezeMove 跳过 MoveByInput、
    //   Patch_Hub_FreezePlayerMove 跳过 PlayerMoveController.Update ⇒ 攻击/放置/交互/移动全废，且静默。
    // 处理：失焦时若 Alt 仍报按下 → 标记 s_altPoisoned；毒化期间 AltDown 一律返回 false（当作没按 Alt），
    //       直到真的收到 Alt 的 KeyUp，或某一帧读到 Alt 已松开，才解除。
    private static bool s_altDown;        // 每帧在 Update 里刷新一次（本项目 OnGUI 不保证每帧跑，不能放 OnGUI）
    private static bool s_altPoisoned;    // Alt 被失焦毒化：忽略它，直到确认松开
    private static bool s_altFocus = true;
    private static float s_altWarnAt = -99f;
    private static int s_altWarnN;
    private static float s_altHeldSince = -1f;   // v2.3.12：Alt 连续按住的起点（<0 = 当前没按住）
    private static int s_altStuckWarnN;          // 超时判定 WARN 的单次会话计数（最多 3 条）

    /// <summary>Alt 当前是否真的"按着"（毒化期间恒为 false）。</summary>
    public static bool AltDown { get { return s_altDown && !s_altPoisoned; } }

    public static bool AltPoisoned { get { return s_altPoisoned; } }
    public static bool AltFocus { get { return s_altFocus; } }

    /// <summary>每帧刷新一次 Alt 缓存 + 毒化自愈。调用点：HubRenderer.Update 的第一行。</summary>
    public static void AltTick()
    {
        bool raw = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool up = Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt);
        if (s_altPoisoned)
        {
            // 解除：真的收到 KeyUp，或者某一帧读到它已经松开了
            if (up || !raw)
            {
                s_altPoisoned = false;
                s_altHeldSince = -1f;
                XinLog.Warn("[INPUT] Alt 卡住状态已解除（" + (up ? "收到 KeyUp" : "读到已松开") + "），输入恢复。");
            }
            s_altDown = false;      // 毒化期间当作没按
            return;
        }
        // v2.3.12：连续按住超过「Alt卡住上限」秒 ⇒ 判定为卡住并忽略（复用既有毒化路径）。
        // 正常 Alt+O / Alt+D 这类按键流不到 1 秒就松开了，永远够不着这条线（阈值最小 10 秒）。
        if (raw)
        {
            if (s_altHeldSince < 0f) s_altHeldSince = Time.unscaledTime;
            int lim = HubCfg.AltStuckSec;
            if (lim > 0 && Time.unscaledTime - s_altHeldSince >= lim)
            {
                s_altPoisoned = true;
                s_altDown = false;
                s_altHeldSince = -1f;
                if (s_altStuckWarnN < 3)
                {
                    s_altStuckWarnN++;
                    Log.Warning(string.Format(CultureInfo.InvariantCulture,
                        "[INPUT] Alt 连续按住超过 {0} 秒，判定为卡住并忽略；按一下再松开 LeftAlt 可彻底恢复。", lim));
                }
                return;
            }
        }
        else
        {
            s_altHeldSince = -1f;
        }

        s_altDown = raw;
    }

    /// <summary>焦点变化（MonoBehaviour 消息 OnApplicationFocus 转发进来）。</summary>
    public static void AltFocusChanged(bool focused)
    {
        s_altFocus = focused;
        if (focused) return;
        // 失焦那一刻 Alt 还"按着" ⇒ 几乎可以确定是 Alt+Tab 的残留，直接毒化
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
        {
            if (!s_altPoisoned)
            {
                s_altPoisoned = true;
                s_altDown = false;
                XinLog.Warn("[INPUT] 失焦时 Alt 仍报告按下 ⇒ 标记为卡住并忽略它；"
                    + "若输入仍被拦，按一下再松开 LeftAlt 即可恢复。");
            }
        }
    }

    /// <summary>「面板没开、却因为 Alt 在拦输入」时留痕（1 秒 1 条，单次会话最多 5 条，过限静默）。
    /// 面板打开时是正常拦截，不打这条。</summary>
    public static void AltWarnMaybe()
    {
        if (!Block) return;                       // 没在拦输入
        if (HubRenderer.PanelOpen) return;        // 面板开着 = 正常行为
        if (s_altWarnN >= 5) return;              // 单次会话上限
        float now = Time.unscaledTime;
        // 刚用过 Hub 热键（Alt+O / Alt+D 这类正常用法）⇒ 这是预期内的让位，不该告警
        if (now - HubKeys.LastFireAt < 2f) return;
        if (now - s_altWarnAt < 1f) return;       // 1 秒限流
        s_altWarnAt = now;
        s_altWarnN++;
        Log.Warning(string.Format(CultureInfo.InvariantCulture,
            "[INPUT] 检测到按住 Alt（Alt独占生效）：游戏快捷键暂时让位。若这是你在用 Alt 热键可忽略；若没按 Alt 却出现，按一下再松开 LeftAlt 即可恢复（altDown={0} poisoned={1} focus={2}）",
            AltDown, s_altPoisoned, s_altFocus));
    }

    /// <summary>
    /// v2.8.3：**输入冻结闸**（受面板开关「面板冻结输入」控制）。
    /// 面板打开且 FreezeInput=开 ⇒ 拦掉一切游戏输入；Alt 独占按住恒拦（与开关无关）。
    /// 关掉 FreezeInput 后本闸为 false ⇒ 移动/攻击/交互/界面热键重新回到游戏，
    /// 但光标与视角仍由 <see cref="Hold"/> 钉住，所以面板照样能用鼠标点、也能关掉。
    /// </summary>
    public static bool Block
    {
        get { return HubCfg.Enabled && ((HubCfg.AltExclusive && AltDown) || (HubRenderer.PanelOpen && HubCfg.FreezeInput)); }
    }

    /// <summary>
    /// v2.8.3：**面板可用性闸**（与「面板冻结输入」开关无关，恒按「Alt独占 或 面板打开」）。
    /// 光标钉住 / 软光标隐藏 / 光标锁跳过这三处必须用它：若跟着 FreezeInput 一起关，
    /// 游戏会立刻把光标锁回 Locked，鼠标点不到面板、也关不掉面板。
    /// </summary>
    public static bool Hold
    {
        get { return HubCfg.Enabled && ((HubCfg.AltExclusive && AltDown) || HubRenderer.PanelOpen); }
    }
}

// ① 拦截游戏动作快捷键（vp 框架的动作名抽象入口）
[HarmonyPatch(typeof(vp_Input), "GetButtonAny")]
internal static class Patch_vpInput_Any
{
    private static bool Prefix(ref bool __result)
    {
        if (AltGuard.Block) { __result = false; return false; }
        return true;
    }
}

[HarmonyPatch(typeof(vp_Input), "GetButton")]
internal static class Patch_vpInput_Get
{
    private static bool Prefix(ref bool __result)
    {
        if (AltGuard.Block) { __result = false; return false; }
        return true;
    }
}

[HarmonyPatch(typeof(vp_Input), "GetButtonDown")]
internal static class Patch_vpInput_Down
{
    private static bool Prefix(ref bool __result)
    {
        if (AltGuard.Block) { __result = false; return false; }
        return true;
    }
}

[HarmonyPatch(typeof(vp_Input), "GetButtonUp")]
internal static class Patch_vpInput_Up
{
    private static bool Prefix(ref bool __result)
    {
        if (AltGuard.Block) { __result = false; return false; }
        return true;
    }
}

// ② 拦截所有 XUi 界面快捷键
[HarmonyPatch(typeof(XUi), "OnUpdateInput")]
internal static class Patch_XUi_Input
{
    private static bool Prefix()
    {
        if (AltGuard.Block) return false;
        return true;
    }
}

// ④ 面板打开时冻结移动与视角（V2.6 的正确闸门）
[HarmonyPatch(typeof(EntityPlayerLocal), "MoveByInput")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_FreezeMove
{
    /// <summary>
    /// EntityPlayerLocal.MoveByInput()（:136803）是 InputMoveVector（:136968，移动）
    /// 与 InputSmoothLook（:136970，视角）的唯一写入点，跳过它 = 不移动 + 不转视角。
    /// 触发条件用 AltGuard.Block = 面板打开 或 Alt 独占按住：
    ///   · 面板打开 → 不许移动/转视角；
    ///   · 按住 Alt → 用户明确要求「ALT 期间任何按键都不许落到游戏」，WASD 也不能走。
    /// 顺手 ClearMovementInputs()：否则按住 W 打开时 movementInput 会攒着，
    /// 松手那一帧一起爆发，人会"炸"出去。
    /// </summary>
    private static bool Prefix(EntityPlayerLocal __instance)
    {
        if (!AltGuard.Block) return true;
        try
        {
            if (__instance != null)
            {
                __instance.ClearMovementInputs();
                if (__instance.moveController != null && __instance.moveController.isAutorun)
                    __instance.moveController.isAutorun = false;
            }
        }
        catch { }
        return false;
    }
}

// ⑤ 面板打开时冻结 PlayerMoveController 的全部输入处理（点击攻击 / 跳 / 蹲 / 交互 / 换弹 / 切枪 / 滚轮）
[HarmonyPatch(typeof(PlayerMoveController), "Update")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_FreezePlayerMove
{
    /// <summary>
    /// PlayerMoveController.Update()（Assembly-CSharp.decompiled.cs:499873）是玩家输入的唯一处理入口，
    /// 主/副攻击（:500506/:500507，Primary/Secondary.IsPressed && bAllowPlayerInput）、
    /// 跳跃（:500131/:500377）、蹲、交互（:500767）、换弹（:501006）、切枪（:501041）、
    /// 滚轮换格（:499939）、镜头切换（:499961）全在这里。
    /// 整个跳过它 = 面板期间 / 按住 Alt 期间不会有任何动作被触发，也不会去"模拟"任何输入。
    /// 移动/视角残留由 Patch_Hub_FreezeMove + EntityPlayerLocal.ClearMovementInputs 负责清理。
    /// v2.4.2：此处额外就地清空——Update 被跳过时 MoveByInput 不会执行，FreezeMove 里的
    ///         ClearMovementInputs 不会触发，残留的 InputSmoothLook 会让视角无限旋转。
    /// </summary>
    private static bool Prefix(PlayerMoveController __instance)
    {
        if (!AltGuard.Block) return true;
        try
        {
            EntityPlayerLocal p = __instance != null ? __instance.entityPlayerLocal : null;
            if (p != null) p.ClearMovementInputs();
        }
        catch { }
        return false;
    }
}

// ⑤c v2.3.9.2：面板打开期间钉住系统光标 —— 不让游戏每帧把 lockState 写回 Locked
[HarmonyPatch(typeof(SoftCursor), "SetVisible")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_CursorPin
{
    /// <summary>
    /// 反编译实证（Assembly-CSharp.decompiled.cs）：
    ///   · `vp_Utility.LockCursor` 的 getter 就是 `Cursor.lockState == Locked`（:564575-564579），
    ///     setter 一次改两样：`Cursor.visible = !value` + `Cursor.lockState = Locked/None`（:564581-564586）；
    ///   · `SoftCursor.SetVisible(bool _visible)`（:503932-503945）**每次调用**都写
    ///     `Cursor.lockState = (_visible ? DefaultCursorLockState : Locked)`（:503934），
    ///     键盘/鼠标输入法下还写 `Cursor.visible = _visible`（:503937）；
    ///   · `SoftCursor.DefaultCursorLockState` 恒为 `CursorLockMode.None`（:503566）。
    /// ⇒ 面板期间只要游戏那边还按自己的判断调 SetVisible(false)，我方 KeepInputFrozen 的
    ///   `if (vp_Utility.LockCursor) vp_Utility.LockCursor = false;` 就会**每帧命中一次**：
    ///   一秒 60 次「锁回 Locked → 又抢回 None」，系统光标被反复重定位 —— 主线程一点没慢，
    ///   帧率条当然不动，但鼠标看起来就是抖。这正好符合「帧率正常 + 光标卡顿」的观测。
    ///
    /// 修法（不是"你锁我解"，是从源头掐掉写入）：面板打开（AltGuard.Block）期间把入参钉成 true —
    /// SetVisible 自己的 bookkeeping 照常跑（软光标精灵、selectionBox 状态都还更新），
    /// 但锁状态永远落到「可见 + 未锁定」，我方那个 if 从此不再命中（每秒纠正 → 0~1）。
    /// 对软光标重影同样有效：键盘/鼠标输入法下强制走 `Cursor.visible = _visible` + `cursor.enabled = false`
    /// 分支，系统光标是唯一可见的那个，不会出现"两个光标各走一套"。
    /// </summary>
    private static void Prefix(ref bool _visible)
    {
        if (AltGuard.Hold) _visible = true;    // v2.8.3：光标可用性，不受「面板冻结输入」影响
    }
}

// ⑤d v2.3.9.2：面板打开期间钉住「系统光标可见」—— 不让软光标每帧把它藏起来（重影/抖动）
[HarmonyPatch(typeof(SoftCursor), "SetCursorHidden")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_CursorHidden
{
    /// <summary>
    /// `SoftCursor.SetCursorHidden(bool _hidden)`（Assembly-CSharp.decompiled.cs:503862-503876）里有一行
    /// `UnityEngine.Cursor.visible = CurrentInputStyle == Keyboard && !hidden`（:503870）——
    /// 键盘/鼠标输入法下它直接决定**系统光标显不显示**，而 `Update`→`HandleMovement`→`SetVisible(true)`
    /// 那条路（:503934/:503937）会把 `Cursor.visible` 写回 false 并打开软光标精灵。
    /// 两边一唱一和就是「两个光标各走一套」的视觉抖动，且完全不影响帧率。
    /// 面板期间（AltGuard.Block）把入参钉成 false：系统光标保持可见、软光标精灵保持关闭（
    /// 因为 `cursor.enabled` 只在非键盘分支才会被打开），只剩一个光标，不再抖。
    /// </summary>
    private static void Prefix(ref bool _hidden)
    {
        if (AltGuard.Hold) _hidden = false;    // v2.8.3：同上
    }
}

// ⑤e v2.3.9.2：面板/Alt 期间不跑 vp_FPInput 的光标锁定逻辑（它是第二个每帧写光标的地方）
[HarmonyPatch(typeof(vp_FPInput), "UpdateCursorLock")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_NoCursorLock
{
    /// <summary>
    /// `vp_FPInput.UpdateCursorLock()`（Assembly-CSharp :577885-577922，由 Update 的 :577702 每帧调用）
    /// 自己也是每帧写光标的地方：
    ///   · `MouseCursorForced` 分支 `vp_Utility.LockCursor = false; return;`（:577889-577891）→ 每帧都写一次；
    ///   · 按住任一鼠标键 → `vp_Utility.LockCursor = true`（:577911）→ 面板里拖滑条/滚动条会当场把光标锁走。
    /// 而这些 setter 一次改 `Cursor.visible` + `Cursor.lockState` 两个全局状态（:564581-564586）。
    /// 处理口径与本轮另外两处一致：面板/Alt 期间**整段跳过**，把这条路的每帧写入降成 0。
    /// 为什么不用 `MouseCursorForced = true` 那个"安全逃生口"（:577889）：它本身也每帧写一次光标，
    /// 属于"用一个每帧写入换掉另一个每帧写入"，不划算 —— 取舍记在交付说明里。
    /// v2.8.3：改走 Hold（可用性闸）—— 关掉「面板冻结输入」后仍要保证光标不被锁走、视角不被转动。
    /// </summary>
    private static bool Prefix()
    {
        return !AltGuard.Hold;
    }
}

// ⑤b 面板打开 / Alt 按住时，屏蔽所有全局热键动作（任务 O、背包 Tab、地图 M、技能 N …）
[HarmonyPatch(typeof(NGuiAction), "OnClick")]
[HarmonyPriority(Priority.First)]
internal static class Patch_Hub_FreezeNGuiAction
{
    /// <summary>
    /// 用户报「按住 Alt+O 还是会弹出 O 的画面」。查证结果（全部反编译实证）：
    ///   · `KeyCode.O` 在 Assembly-CSharp 里只有 1 处（阳光/测试类），与界面无关；
    ///   · 真正把 O 绑给「任务」界面的是
    ///     `PlayerActionsPermanent.CreateDefaultKeyboardBindings()`（:160342）里的
    ///     `Quests.AddDefaultBinding(Key.O);`（:160352）；
    ///     同一张表还给 Tab=Inventory(:160350)、N=Skills(:160351)、Y=Challenges(:160353)、
    ///     B=Character(:160354)、M=Map(:160355)、U=Creative(:160356)、I=Scoreboard(:160357)；
    ///   · 这些动作被包成 NGuiAction 塞进 globalActions（PlayerMoveController 里
    ///     :498955-498978 成片 `new NGuiAction(...)`），由 NGUI 的 Update 在
    ///     **无窗口的 else 分支**遍历 `globalActions[l].GetHotkey().WasPressed`
    ///     → `nGuiAction2.OnClick()`（:487084-487097）触发。
    ///   ⇒ 它和 PlayerMoveController.Update 是**两条独立通路**，跳过 Update 拦不住，
    ///     这就是「Alt+M 不弹地图、Alt+O 却弹任务」的原因（M 走哪条要看当时有无窗口）。
    ///   patch 基类 `NGuiAction.OnClick()`（:494302，virtual）即可一网打尽所有界面热键；
    ///   顺带也拦住「面板打开时点击界面按钮」这种误触，正是用户要的。
    /// </summary>
    private static bool Prefix()
    {
        return !AltGuard.Block;
    }
}

// ③ 面板开关与组件挂载
[HarmonyPatch(typeof(EntityPlayerLocal), "Update")]
[HarmonyPriority(Priority.Last)]
internal static class Patch_Hub_PlayerUpdate
{
    private static HubRenderer renderer;
    private static float applyDeadline = -1f;
    private static bool appliedOnce = false;
    // v2.3.24：面板热键（默认 K）「打开后不再关闭」改动的首次生效日志门闩。
    private static bool s_kCloseFixLogged = false;
    // v2.4.1：界面互斥拦截的首次提示门闩（避免每帧按 K 刷日志）。
    private static bool s_uiBusyLogged = false;

    private static void Postfix()
    {
        try
        {
            // 总开关关闭时仍保留“面板热键用于恢复”的入口，但不重开面板、不驱动业务热键。
            if (!HubCfg.Enabled)
            {
                HubCfg.ShowPanel = false;
                if (!HubKeys.InputBlocked() && HubKeys.PanelDown())
                {
                    HubCfg.Enabled = true;
                    HubCfg.Save();
                    XinLog.Info(" 已通过面板热键恢复控制中心；总开关=开，其它功能未被重置");
                }
                return;
            }

            if (renderer == null)
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.gameObject == null) return;
                renderer = gm.gameObject.GetComponent<HubRenderer>();
                if (renderer == null) renderer = gm.gameObject.AddComponent<HubRenderer>();
                HubRenderer.s_inst = renderer;   // v2.9.6：登记实例，RequestTab 改 _tab 用
                renderer._tab = HubRenderer.ConsumePendingTab(renderer._tab);   // v2.9.7：待切页签落地（Update 每帧还会再兜一次）
            }

            // 进世界后延迟几秒应用一次持久化开关：等小地图绘制层、爆头 feed 等
            // MonoBehaviour 全部创建完毕再写，避免「实例还没建、开关没落上」。
            if (!appliedOnce)
            {
                if (applyDeadline < 0f) applyDeadline = Time.time + 5f;
                else if (Time.time >= applyDeadline)
                {
                    UiSwitch.ApplyAll();
                    appliedOnce = true;
                    XinLog.Info(" 已应用界面功能开关：小地图=" + (HubCfg.UIMiniMap ? "开" : "关")
                        + " 爆头伤害数字=" + (HubCfg.UIBetterHit ? "开" : "关")
                        + " 伤害预测=" + (HubCfg.UICombatForecast ? "开" : "关")
                        + " 精确耐久=" + (HubCfg.UIDurability ? "开" : "关")
                                + " 任务僵尸点=" + (HubCfg.UITaskDots ? "开" : "关"));
                }
            }

            // —— v1.9.0：面板热键改走统一热键注册表（HubKeys）——
            // 相对 v1.8.1 的内联实现修掉两处：
            //  ① 字符串解析改为「HubCfg.PanelKey 变了才重解析」（原来每帧 split + ToLower + Enum.TryParse）；
            //  ② 修饰键改成严格相等 —— 原来配成单键 K 时，按 Alt+K 也会触发。
            // 面板热键也因此支持在「热键」页签里改键，写完立刻生效，不用重启。
            //
            // v2.0.0：外部 DLL 注册的热键改由 PollAll() 统一驱动（功能 DLL 不再自己写
            // Input.GetKeyDown）。输入态过滤（聊天/控制台/模态窗/输入锁）走同一道闸，
            // 面板热键也一并过滤 —— 否则在聊天框里打 K 会把面板弹出来。
            if (!HubKeys.InputBlocked())
            {
                HubKeys.PollAll();
                // v2.3.24：面板热键（默认 K）只负责「打开」面板，**不再关闭**。
                // 根因：原 `HubCfg.ShowPanel = !HubCfg.ShowPanel` 在面板已打开时按 K
                // （或在输入框里打字误按 K）会把整个 hub 关掉——输入框聚焦时 Unity 旧输入系统
                // 的 Input.GetKeyDown(KeyCode.K) 仍会每帧触发，IMGUI 文本框拦不住这个关闭语义。
                // 现改为：面板关闭时按 K 才打开；面板已打开时按 K 一律忽略（关闭只能按 ESC）。
                // ⇒ 输入框打字时 K 只当普通字符写入输入框，绝不关闭 hub。
                if (HubKeys.PanelDown())
                {
                    if (!HubCfg.ShowPanel)
                    {
                        // v2.4.1 · 界面互斥（用户报「商人对话开着按 K 还会叠出 hub」）：
                        // Hub 是 IMGUI 自绘，不经过 GUIWindowManager，原生那套
                        // 「Open 时 CloseAllOpenWindows」的互斥对它完全不生效 ⇒ 必须自己让路。
                        // 判据统一收在 HubKeys.GuiBusy() 一处（屏幕已有其它界面就为真），
                        // 有界面时 K 一律不响应：不设 ShowPanel、不抢光标、不改任何输入态。
                        if (HubKeys.GuiBusy())
                        {
                            if (!s_uiBusyLogged)
                            {
                                s_uiBusyLogged = true;
                                XinLog.Info(" 面板热键「" + HubCfg.PanelKey
                                    + "」本次未响应：屏幕上已有其它界面（商人对话 / 工作台 / 背包 / 容器等）。"
                                    + "关闭当前界面后再按一次即可打开控制中心。");
                            }
                        }
                        else
                        {
                            s_uiBusyLogged = false;
                            HubCfg.ShowPanel = true;
                        }
                    }
                    else if (!s_kCloseFixLogged)
                    {
                        s_kCloseFixLogged = true;
                        XinLog.Info(" 面板热键「" + HubCfg.PanelKey
                            + "」已生效：仅用于打开面板，关闭请按 ESC（输入框打字时 K 直接写进输入框，不再误关 hub）");
                    }
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 面板更新出错: " + e.Message);
        }
    }
}

public class HubInit : IModApi
{
    /// <summary>
    /// 当前版本号（v2.0.0：总控热键总线；启动日志与面板标题共用这一处）。
    /// v2.3.4：修「改键后清尸热键失效」（HubKeys.Init 抹掉先注册的外部项）+ 页签按刚需重排。
    /// v2.3.22：仓库网络分类树的每一类字体改染成与世界箱子标签同源的颜色（反射 TagColorTable.Of）。
    /// v2.3.23：自绘输入框光标竖线订正——恒在末字符后一个字符位（左/中/右对齐都跟随文字），
    ///          修掉旧版把含 padding 的 CalcSize 又叠加 padding.left 导致的恒定右偏约 20px；
    ///          竖线高度改取样式真实行高并垂直居中。
    /// v2.4.0：按需求梳理开关并合并页签——①「热键」与「功能开关」合并为「开关与热键」（两个子分区）；
    ///          ②删除不必要的开关（面板自身与各功能 DLL 的实现细节/调试/纯视觉项），
    ///          保留「用户会在游戏内按需切换」的开关（判据见 docs\控制中心\开关梳理_20261107.md）。
    /// v2.4.1：修界面互斥——屏幕上已有其它界面（商人对话 / 工作台 / 背包 / 容器…）时，
    ///          面板热键一律不响应，不再叠出第二个界面；判据集中在 HubKeys.GuiBusy() 一处。
    /// v2.4.2：修 Alt 独占视角无限旋转——按住 Alt（面板未开）时 PlayerMoveController.Update 被整体跳过，
    ///          MoveByInput 不再执行、Patch_Hub_FreezeMove 里的 ClearMovementInputs 永不触发，
    ///          上一帧视角增量残留在 InputSmoothLook 里，vp_FPCamera.UpdateInput 每帧累加 ⇒ 无限旋转。
    ///          修法：跳过 Update 之前就地清空该玩家的移动/视角输入（与面板路径 KeepInputFrozen 同责）。
    /// v2.4.3：开关二次梳理——按「只保留快捷键/显示/音效，移除模组功能/子弹功能开关」新判据，
    ///          删掉面板上的「模组总开关」与「尸体速清·搜完即消失」两行（功能自身与配置键保留、维持常开）。
    /// v2.8.0：界面现代化 —— ①统一圆角设计令牌 RadiusXs/Sm/Md/Lg（3/6/10/14，纹理与九宫格同步）；
    ///          ②按钮/行/页签四态（常规/悬停/按下/不可用）各有底色·描边·1px 位移差异，primary 改 Accent 实底深色字；
    ///          ③开关改圆角胶囊 + 圆滑块；④音量滑条圆角细轨道 + 圆把手，拖动全程跟手、仅松手落盘一次。
    ///          功能逻辑、数值口径、7 个通道顺序与 cfg 格式一律未变。
    /// v2.8.1：「开关」页收敛为**唯一一个总开关**（模组总开关 = HubCfg.Enabled），
    ///          小地图/爆头伤害数字/伤害预测/精确耐久/任务僵尸点 5 行、Alt 独占行、外部开关分类
    ///          全部不再显示（配置字段与 UiSwitch/HubSwitches 登记链路原样保留）；说明文字改折行，
    ///          折行高度先实测再计入 totalH，不调字号、不额外缩放、不裁字。
    /// v2.8.2：①文字完整性收尾 —— 生涯总览/称号/宠物三页改「先实测折行高度、再按同一高度绘制」（长称号名不再被裁），
    ///          音量页说明同样改折行并计入 totalH；②开关按功能拆回：总开关置顶 + 「界面显示」5 行 +
    ///          「控制中心自身」Alt 独占 + 「外部功能开关」分类（配置键全部沿用既有，无新增键）；
    ///          ③热键页撤销「只读热键」段（登记与 DrawKeyReadRow 保留，仅不再渲染），滚动高度同步缩减。
    /// v2.8.3：①新增三个面板开关 —— 热键总开关(HubCfg.BusinessKeys，HubKeys.PollAll 早退)、
    ///          面板冻结输入(HubCfg.FreezeInput，只收窄 AltGuard.Block；光标/视角改用新增的 AltGuard.Hold 保持可用)、
    ///          性能诊断(HubCfg.PerfDiag，仅加界面入口)；②落实设计原则「用图形与交互表达含义」——
    ///          开关行说明一律留空、行首加程序化语义图标（18×18，Ensure 里生成一次）、不可用改成小三角感叹号 +
    ///          悬停尾注（≤20 字）、页顶只留一条极短提示；音量页 70 字说明、银行 4 句说明、外部开关长描述全部删除。
    /// v2.8.4：银行页按宿主最终口径重写 —— 「方向分段（存入/取出）+ 唯一输入栏 + 唯一执行按钮」：
    ///          删掉 1/3·一半·全部·填入全部余额 四个比例档位与两颗「清空」；输入 0~18 位纯数字、页面内直接
    ///          long.TryParse（不 clamp/不取整/不加千分位）、原值直传 Deposit(long)/Withdraw(long)；
    ///          回车（Return/KeypadEnter）与点执行按钮等价（接 HubUi.ConsumeCommit）；结果卡只显示 LastMessage 原文。
    /// v2.8.5：仓储页三项 —— ①物品名字体按分类着色（色源仍是 SnHub.TagColor，行底色不变，颜色在刷新时算一次缓存）；
    ///          ②取出成功后立刻走 SnRefreshList（与「刷新」同一路径，不动滚动/展开态）并强制下一帧重算可取出态；
    ///          ③取出数量改成「唯一输入栏 + 唯一执行按钮（取出 N）+ 回车执行」，删掉 −/+ 步进与 1件/10件/一半/全部
    ///          四个档位；数量原值直传、不 clamp（限由后端提示）。
    /// v2.8.6：①仓储重扫改「合并请求」—— SnRefreshList 只登记时刻，SnRefreshPump 在 200ms 静默窗口后
    ///          执行一次全量重扫（连续多次取出只重扫一次，最后一次生效；手动「刷新」按钮仍走即时路径）；
    ///          ②状态列从纯文字改成「语义图标 + 极短词」，判定用 StartsWith 前缀匹配（插件追加的
    ///          「（M/N 箱可开）」不影响判定，括号内容移到悬停尾注）。
    /// v2.8.7：仓储重扫节流改「首次立即执行 + 窗口内后续合并」（单次操作零延迟、连续操作最多 2 次扫描）；
    ///          另把模组根目录 15 个历史 .bak 移入 _backup/dll/_legacy_root（移不删，代码行为不变）。
    /// v2.8.8：①ESC 统一归 Hub —— 新增「Menu 动作吞拦」（任何自绘窗口开着时 NGuiAction("Menu") 直接不执行，
    ///          连 CloseAllOpenWindows 都不跑）+ ESC 一帧一认领（只关最上面那一层）；面板自身 ESC 优先级保持原样。
    ///          ②界面缩放自适应 —— HubUi.Begin 由「只缩不放」改为「高约屏高 82%、宽 ≤92%」并夹 0.5~2.0，
    ///          2K 下 Scale=1.64；新增 2_Hub.cfg 键「界面缩放」(auto|100|125|150|200)，面板「控制中心自身」组内 5 颗胶囊。
    /// v2.8.9：字体与行高整体放大 —— 引入单一系数 HubUi.LS=1.25 与 HubUi.Len()，
    ///          字号、设计基准常量（1280×720 → 1600×900）、圆角与滚动条宽全部过它；
    ///          Hub.cs 里承载文本的竖向节奏字面量（组标题 28、行距 8、说明 22、输入 36、按钮 30/34/38、
    ///          结果卡 40、滑条 44、卡片内偏移 12/14/18/26、开关行 RowH+8 等）统一包 HubUi.Len(...)；
    ///          自适应公式改为 0.94×屏宽 / 0.88×屏高（等比，不变形）。
    /// </summary>
    internal const string Version = "2.9.15";

    public void InitMod(Mod _modInstance)
    {
        try
        {
            string dir = null;
            if (_modInstance != null && !string.IsNullOrEmpty(_modInstance.Path)
                && File.Exists(Path.Combine(_modInstance.Path, "ModInfo.xml")))
            {
                dir = _modInstance.Path;
            }
            if (string.IsNullOrEmpty(dir))
            {
                string b = ModManager.ModsBasePath;
                string f = _modInstance?.FolderName;
                if (!string.IsNullOrEmpty(b) && !string.IsNullOrEmpty(f))
                {
                    string c = Path.Combine(b, f);
                    if (Directory.Exists(c)) dir = c;
                }
            }
            HubCfg.ModPath = dir;
            HubCfg.Load();
            // 性能页签（原 ULPerfTuner）：解析热键、恢复上次预设
            Hub.Perf.PerfHost.Init();
            // v1.9.0：热键注册表（必须在 HubCfg.Load 与 PerfHost.Init 之后，
            // 因为它读的是两者规范化后的当前键位）
            HubKeys.Init();
            // v2.7.2：音量页签的配置落点（9_audio_mix.cfg，UTF-8 BOM）——由 02-006_XinAudioMix 热加载生效
            AudioMixCfg.Load();
            // 2026-11-20：「日志」页的数据侧 —— 订阅引擎日志回调（只收本模组行，环形缓冲 400 行）
            HubLogHook.Attach();

            // 逐个挂载 + 独立 try/catch：任何一个 patch 失配都不会连累其它
            var harmony = new Harmony("com.zzz.hub");
            int ok = 0, total = 0;
            total++; try { harmony.PatchAll(typeof(Patch_vpInput_Any)); ok++; }
            catch (Exception e) { XinLog.Err(" patch vp_Input.GetButtonAny 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_vpInput_Get)); ok++; }
            catch (Exception e) { XinLog.Err(" patch vp_Input.GetButton 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_vpInput_Down)); ok++; }
            catch (Exception e) { XinLog.Err(" patch vp_Input.GetButtonDown 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_vpInput_Up)); ok++; }
            catch (Exception e) { XinLog.Err(" patch vp_Input.GetButtonUp 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_XUi_Input)); ok++; }
            catch (Exception e) { XinLog.Err(" patch XUi.OnUpdateInput 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_PlayerUpdate)); ok++; }
            catch (Exception e) { XinLog.Err(" patch EntityPlayerLocal.Update 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_FreezeMove)); ok++; }
            catch (Exception e) { XinLog.Err(" patch EntityPlayerLocal.MoveByInput 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_FreezePlayerMove)); ok++; }
            catch (Exception e) { XinLog.Err(" patch PlayerMoveController.Update 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_FreezeNGuiAction)); ok++; }
            catch (Exception e) { XinLog.Err(" patch NGuiAction.OnClick 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_CursorPin)); ok++; }
            catch (Exception e) { XinLog.Err(" patch SoftCursor.SetVisible 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_CursorHidden)); ok++; }
            catch (Exception e) { XinLog.Err(" patch SoftCursor.SetCursorHidden 挂载失败: " + e.Message); }
            total++; try { harmony.PatchAll(typeof(Patch_Hub_NoCursorLock)); ok++; }
            catch (Exception e) { XinLog.Err(" patch vp_FPInput.UpdateCursorLock 挂载失败: " + e.Message); }

            XinLog.Info(" 已加载 v" + Version + "：v2.9.15 音量页行尾「细分」开关改 36×20 且圆角按高度取半（原来 18×22 竖立矩形，16px 把手溢出轨道）；传送成功后自动收起面板；输入框光标按 TextAnchor 真值定位，紧贴字尾（原来把 MiddleLeft 当居中）；v2.9.14 页签列宽 220→80（只容圆形图标），内容区自动左移 140；v2.9.13 指南针页空态改占位卡（标题行/说明行定高，页脚 lastmsg 另起一行，不再与空态文字叠压）；v2.9.12 页签不再显示任何文字（含悬浮提示）、标题栏副标题按标题实测宽度排布（签名不再被「控制中心」遮挡）；v2.9.11 修 P2/P3 八项：动画范围行右值按 MeasureSmall 实测单行（轨道保底 120，过窄退「Nm」并在页尾 tooltip 补全）；称号格单行定高（新增 HubUi.TrimTo 按 CalcW 二分截断补「…」）；仓库分类行名称左对齐、箭头紧贴名称右侧（命中区仍整行）；音量「其他」子类显示到末位（引擎编号与 cfg 键不动）；页签显示序 玩法→工具→性能→设置（TabOrder 重排、TabLabels 与页面编号不变、旧 UiTab 读入夹紧）；未选中页签图标向 Text 提亮一档（Mix(TextDim,Text,0.65)），仓库/银行/生涯三枚重画 ≤3 图元；传送网络页头去掉与组标题重复的计数（对比度提回 TextDim）；银行结果卡空态在同一 40px 卡内用 TextFaint 画「操作结果会显示在这里」。上一版：圆角改真像素九宫格（GUI.Box + border，四角不再随矩形放大成椭圆；半径夹紧 2r+2≤min(w,h)，半径≤2 退回方角）；半径层级 面板18/对话框13/卡片13/热键行8/控件8；面板、对话框、监听行三处描边改圆角（无双层加深）；卡片高光线随半径改 13/26。智能仓储大标签行/物品行底改圆角 13、数字框焦点环与 EditField 环改圆角描边（新增 StrokeRound，直条 Stroke 不再用于圆角底）。上一版 StrokeRound 改成显式底色环（环内传 BgRow/BgRowEdit，不再拿中心不透明的圆角纹理当挖空，白块问题已消除）上一版：描边改「真挖空圆环」ring=9-slice（新增 RingTex/RoundRing，alpha=outer-inner，环内透明，不再用实心圆角盖住输入框文字；样式缓存键扩为 texID#radius#bw）；DigitsField/EditField 焦点环走 RoundRing，智能仓储物品行与热键行/热键只读行改用装饰层或补环；面板18/对话框13/卡片13/行13/控件8。上一版：性能页新增「实体降载」区块（动画范围/AI 范围两条滑条 0~200m 步进5、0=关闭 + 降AI 开关），默认值跟随视野（动画=视野×16、AI=×1.6 取整到5），落点 2_EntityLod.cfg，运行时改字段即时生效。上一版：音量页接上两级细分 UI（爆炸/枪声/丧尸/载具 4 个大类行尾带「细分」开关，小类滑条缩进 18 插在大类行下方；模式=整类时小类显示「继承大类」不可拖、模式=细分时大类变灰只显示「单独区分」、没设过值的小类显示 100%）；细分键写入 9_audio_mix.cfg（<大类>_模式=整类/细分、<大类>_<小类>=0~100），读-改-写保留原有注释与其它键，松手才落盘一次，插件 0.5 秒内按 mtime 重载。。 上一版：v2.9.10：音量页行尾「细分」按内容实测宽度（开关 Len(18)+Len(4)+实测字宽，取整 4）单行显示，轨道不够时按 8 的网格下压名称区（160→136→120，轨道恒 ≥120）；左侧页签去掉文字，只留 42px 圆形图标（未选中取 TextDim 与 Text 的 6:4 混合亮度），悬停时由 HubUi 登记待绘条目、帧末在页签列右侧画 BgCard 圆角 8 提示；v2.9.9：新增「宠物护卫」页（页签 10 / 页面编号 9，反射 XinBloodMoonCareer 的 BloodMoonCareerApi：GetPetRows 十段契约 entityId/name/species/tier/loyalty/kills/standby/lost/health/maxHealth、ToggleStandby 切待命；每宠一卡 高116 圆角13：左 42 圆内画 Pet 图标、右上 跟随/待命/已失去 chip、忠诚与血量两条进度条（轨道8/填充4，≥80 Ok、50-79 Accent、20-49 Warn、<20 Danger；血量 ≤25% Danger、≤50% Warn），数值宽度一律实测不写死，health=-1 画「未加载」不画空血，已失去卡整卡 40% alpha 且无动作钮，hover 0.15s 淡入，图标/阶级/两条进度条 hover 自绘 tooltip 写具体数值，模块缺席整页占位且不进滚动区）；新增 HubIcons Pet 图案（脚垫三角 + 3 趾线，按风格指南线性细描 线宽2/间距≥3px）；HubUi 新增 MeasureSmall（小字实测宽）v2.9.9：新增「宠物护卫」页（页签 10 / 页面编号 9，反射 XinBloodMoonCareer 的 BloodMoonCareerApi（宠物行与待命切换，只走 string[]/bool 通道）；每宠一卡 高116 圆角13：左 42 圆内画 Pet 图标、右上 跟随/待命/已失去 chip、忠诚与血量两条进度条（轨道8/填充4，≥80 Ok、50-79 Accent、20-49 Warn、<20 Danger；血量 ≤25% Danger、≤50% Warn），数值宽度一律实测不写死，血量未加载画「未加载」不画空血，已失去卡整卡 40% alpha 且无动作钮，hover 0.15s 淡入，图标/阶级/两条进度条 hover 自绘 tooltip 写具体数值，模块缺席整页占位且不进滚动区）；新增 HubIcons Pet 图案（脚垫三角 + 3 趾线，按风格指南线性细描 线宽2/间距≥3px）；HubUi 新增 MeasureSmall（小字实测宽）。"+ "；面板热键 " + HubCfg.PanelKey
                + "；Alt独占=" + (HubCfg.AltExclusive ? "开" : "关")
                + "；页签 " + string.Join(" / ", HubRenderer.TabLabels) + "（「开关与热键」页含按钮开关/热键两个子分区；按钮开关仅保留快捷键/显示/音效类，功能开关已移除）"
                + "；打开面板时释放光标 + 锁定视角 + 冻结移动/攻击/交互/界面热键（落点 EntityPlayerLocal.MoveByInput + PlayerMoveController.Update + NGuiAction.OnClick）"
                + "；Harmony patch " + ok + "/" + total
                + "。控制台命令：hub（状态/scan/keys/alt on|off/trace on|off）");
        }
        catch (Exception e)
        {
            XinLog.Err(" 初始化失败: " + e.Message);
        }
    }
}

public class ConsoleCmdHub : ConsoleCmdAbstract
{
    public override string[] getCommands() { return new string[] { "hub" }; }

    public override string getDescription() { return "控制中心：热键注册表 / 扫描 / Alt 独占 / 开关链路诊断"; }

    public override string getHelp()
    {
        return "hub              查看状态\n"
             + "hub scan         重新扫描所有模组的热键并输出冲突\n"
             + "hub keys         列出热键注册表（可改 / 只读，含默认键）\n"
             + "hub alt on|off   Alt 独占开关\n"
             + "hub trace on|off 开关链路诊断日志（默认关，不写配置，重启即关）";
    }

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        try
        {
            string cmd = ((_params == null || _params.Count == 0) ? "" : _params[0].ToLowerInvariant());
            if (cmd == "scan")
            {
                List<HotkeyEntry> list = HotkeyScanner.Scan();
                XinLog.Info(" ===== 热键扫描结果（" + list.Count + " 项）=====");
                int c = 0;
                foreach (HotkeyEntry e in list)
                {
                    if (e.Conflict) c++;
                    XinLog.Info(" " + (e.Conflict ? "⚠ 冲突" : "  正常") + " | " + e.Name.PadRight(14)
                        + " | " + e.Display.PadRight(14) + " | " + e.ModName + (string.IsNullOrEmpty(e.Section) ? "" : " / " + e.Section));
                }
                XinLog.Info(" 扫描完成：共 " + list.Count + " 项，冲突 " + c + " 项");
            }
            else if (cmd == "alt" && _params.Count >= 2)
            {
                string v = _params[1].ToLowerInvariant();
                HubCfg.AltExclusive = (v == "on" || v == "1" || v == "true");
                HubCfg.Save();
                XinLog.Info(" Alt 独占已设为 " + (HubCfg.AltExclusive ? "开" : "关"));
            }
            else if (cmd == "trace" && _params.Count >= 2)
            {
                string v = _params[1].ToLowerInvariant();
                HubDiag.SwitchTrace = (v == "on" || v == "1" || v == "true");
                XinLog.Info(" 开关链路诊断已" + (HubDiag.SwitchTrace
                    ? "开启：现在点面板上任意开关，会打印 ①收到点击 ②③状态翻转+写盘 ④目标DLL是否收到"
                    : "关闭"));
            }
            else if (cmd == "keys")
            {
                XinLog.Info(" ===== 热键注册表（" + HubKeys.All.Count + " 项）=====");
                for (int i = 0; i < HubKeys.All.Count; i++)
                {
                    HotkeyBinding b = HubKeys.All[i];
                    string cur = HubKeys.SafeRead(b);
                    XinLog.Info(" " + (b.Editable ? "可改" : "只读")
                        + " | " + (b.Name ?? "").PadRight(18)
                        + " | 当前 " + (string.IsNullOrEmpty(cur) ? "(未设置)" : cur).PadRight(18)
                        + " | 默认 " + (string.IsNullOrEmpty(b.Default) ? "(无)" : b.Default).PadRight(12)
                        + " | " + b.Owner);
                }
            }
            else
            {
                XinLog.Info(" 面板热键 " + HubCfg.PanelKey + "；Alt独占=" + (HubCfg.AltExclusive ? "开" : "关")
                    + "；热键注册表 " + HubKeys.All.Count + " 项（hub keys 查看）"
                    + "；打开面板点「热键」页可改键、看全部热键与冲突");
            }
        }
        catch (Exception e)
        {
            XinLog.Err(" 命令出错: " + e.Message);
        }
    }
}

/// <summary>
/// 「日志」页的数据侧（A1 捕获方式）：订阅引擎日志回调，**不 patch Log.Out**。
///   · 只放行本模组行：新格式 `「XinMod_` 前缀 或 任一历史方括号标签；
///   · 环形缓冲上限 400 行（超出丢最旧），每条只存 `HH:mm:ss 正文`，不存 trace；
///   · 回调里只做「判前缀 + 拼接 + 入队」，不分配大对象、不碰 UI。
/// </summary>
internal static class HubLogHook
{
    internal const int MaxLines = 400;

    private static readonly object Lock = new object();
    private static readonly List<string> Lines = new List<string>(MaxLines + 1);
    private static bool _attached;
    internal static bool Paused;
    internal static int Generation;          // 每次内容变化 +1（绘制侧据此作废测高/快照缓存）

    /// <summary>历史方括号标签（源码里仍可能出现在旧 DLL 的日志里，一并放行以免漏行）。</summary>
    private static readonly string[] LegacyTags =
    {
        "[Hub]", "[StorageNet]", "[AxeSemiAuto]", "[EntityLodBridge]", "[XinCompass]", "[XinAudioMix]",
        "[XinRandomEvents]", "[LootPickup]", "[AutoBackup]", "[QuestCooldown]", "[XinTraderHoverSell]",
        "[XinSaveMetaGuard]", "[XinScopeNV]", "[XinEnchVuln]", "[XinEnch]", "[XinBloodMoonCareer]",
        "[BloodMoonCareer]", "[AcidGrowth]", "[JunkSeed]", "[Titles]", "[自动补弹]", "[空仓换弹]"
    };

    private const string NewTag = "「XinMod_";

    internal static void Attach()
    {
        if (_attached) return;
        try
        {
            Log.LogCallbacksExtended += OnLineExtended;
            _attached = true;
        }
        catch (Exception)
        {
            try { Log.LogCallbacksExtended += OnLineExtended; _attached = true; } catch (Exception) { }
        }
    }

    /// <summary>引擎扩展回调（LogCallback 同款签名，见 Assembly-CSharp.decompiled.cs:68094）。</summary>
    private static void OnLineExtended(string formattedMessage, string plainMessage, string trace,
                                       LogType type, DateTime timestamp, long uptime)
    {
        try
        {
            if (Paused) return;
            string msg = plainMessage;
            if (string.IsNullOrEmpty(msg)) msg = formattedMessage;
            if (string.IsNullOrEmpty(msg)) return;
            if (!IsOurs(msg)) return;
            int nl = msg.IndexOf('\n');                 // 只留首行：多行堆栈不进缓冲
            if (nl >= 0) msg = msg.Substring(0, nl);
            string line = timestamp.ToString("HH:mm:ss") + " " + msg.Trim();
            lock (Lock)
            {
                Lines.Add(line);
                if (Lines.Count > MaxLines) Lines.RemoveAt(0);
                Generation++;
            }
        }
        catch (Exception) { }
    }

    private static bool IsOurs(string msg)
    {
        if (msg.StartsWith(NewTag, StringComparison.Ordinal)) return true;
        for (int i = 0; i < LegacyTags.Length; i++)
            if (msg.StartsWith(LegacyTags[i], StringComparison.Ordinal)) return true;
        return false;
    }

    internal static void Clear()
    {
        lock (Lock)
        {
            Lines.Clear();
            Generation++;
        }
    }

    internal static string[] Snapshot(string filter, ref int snapGen, ref string snapFilter, ref string[] snapRows)
    {
        if (snapGen == Generation && ReferenceEquals(snapFilter, filter) && snapRows != null) return snapRows;
        lock (Lock)
        {
            int n = Lines.Count;
            string[] all = new string[n];
            Lines.CopyTo(all, 0);
            if (string.IsNullOrEmpty(filter)) snapRows = all;
            else
            {
                int k = 0;
                string[] hit = new string[n];
                for (int i = 0; i < n; i++)
                    if (all[i].IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) hit[k++] = all[i];
                if (k != n)
                {
                    string[] trimmed = new string[k];
                    Array.Copy(hit, trimmed, k);
                    snapRows = trimmed;
                }
                else snapRows = hit;
            }
            snapGen = Generation;
            snapFilter = filter;
        }
        return snapRows;
    }
}
