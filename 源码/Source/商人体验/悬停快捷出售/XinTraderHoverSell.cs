using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · 03-008 XinTraderHoverSell v1.0.0
// 商人交易界面「悬停长按自动出售」：长按热键（默认 A）≥ 0.4 秒进入悬停自动出售模式，
// 鼠标划过/停在哪个可卖物品格就整堆卖掉哪一格；松手立即退出；短按保持原版行为不变。
//
// 两个挂点（全部反编译 Assemblv-CSharp 实证，行号基于 DecompileCache\Assembly-CSharp.decompiled.cs）：
//   A. XUiC_ItemStack.OnHovered(bool)            :389462  (protected override → Harmony 可 patch)
//      Postfix → 只记录 StackLocation 为 Backpack/ToolBelt 的 XUiC_ItemStack；离开时清空。
//   B. XUiC_ItemInfoWindow.Update(float)         :387154  (public override，每帧调用)
//      Postfix → 长按状态机 + 按出售间隔对悬停格执行一次出售。
//   C. ItemActionEntrySell.OnActivated()         :357027  (public override)
//      Prefix → 自身调用放行；mode==true 时拦截原版同帧重复卖（mode==false 一律放行）。
//
// 致命注意（publicize 甄别）：itemStack(:388357 protected)、isOver(:388360 private)、
// hoverEntry(:386958 private) 在真实 Assembly-CSharp.dll 里仍是 private/protected，
// 直接写 __instance.itemStack 会 CS0122，全部走反射（SetupReflection 逐项校验，缺一项即中止）。
// ============================================================================

public class XinTraderHoverSellInit : IModApi
{
    /// <summary>版本常量；反编译核对时以此处为准（ilspycmd 输出里应出现 Version = "1.0.0"）。</summary>
    public const string Version = "1.0.3";

    internal const string CfgName = "3_trader_hoversell.cfg";

    // 原版枚举实证值（Assembly-CSharp.decompiled.cs:388341-388354 StackLocationTypes 顺序）
    const int LocBackpack = 0;
    const int LocToolBelt = 1;

    // ── 配置（cfg 可改，重启游戏生效）────────────────────────────────────
    static bool CfgEnabled = true;
    static KeyCode Hotkey = KeyCode.A;
    static bool NeedAlt = false;
    static bool NeedCtrl = false;
    static bool NeedShift = false;
    static float LongPressSec = 0.4f;
    static float SellIntervalSec = 0.12f;
    static bool SellWholeStack = true;
    static bool SkipLocked = true;
    static bool SkipHolding = true;
    static bool DebugLog = true;
    static string HotkeyText = "A";

    // ── 运行状态（全静态：挂点 A / B / C 共用同一份）────────────────────
    static XUiC_ItemStack HoverStack;      // 当前悬停的可卖格
    static bool Mode;                      // true = 已进入悬停自动出售模式
    static float HoldStart = -1f;          // 热键按下起始时刻；-1 = 没按
    static float LastSellAt = -999f;       // 上一次出售时刻
    static bool Informed = false;          // 生效日志只打一次
    static bool SelfCall = false;          // 自己调 OnActivated 的标志
    static int FrameStamp = -1;            // 同一帧只处理一次（InfoWindow 可能有多个实例）
    static object CachedXui;               // 最近一次在商人界面里看到的 XUi（供 SellPrefix 兜底复位）
    static bool LoggedInputFocus = false;   // 「热键被输入焦点抑制」只提示一次
    // 失败处置分两种，语义不同：只有「原版判定不可卖 / 价格为 0」才允许永久拉黑该格；
    // 「商人库存上限 / 经济堆叠倍数 / 背包无空位」属于可恢复原因，只做限频冷却，绝不永久拦截。
    static XUiC_ItemStack BlockedStack;   // 永久拉黑（同格 + 同 type + 同 count 才命中）
    static int BlockedType = -1;
    static int BlockedCount = -1;
    static XUiC_ItemStack CooldownStack;  // 临时冷却格（可恢复原因拒卖后限频重试）
    static float CooldownUntil = 0f;
    static float NoticeUntil = 0f;        // 「本轮未成交」日志的提示节流

    // 整堆被原版拒卖时最多再重试几拍：原版可能先裁到「商人可收量」（:357117 Stacknumber*3），
    // 再裁到「经济堆叠倍数」（:357131），两次裁剪各发生一次之后才轮到成交；
    // 每拍都要求原版给的可卖量严格变小，因此不会死循环。
    const int MaxSellAttempts = 3;
    const float RetryCooldownSec = 1.5f;
    static bool ExceptionLogged = false;   // 异常只打第一条，禁止刷屏

    // ── 反射缓存（InitMod 一次性建立并校验）──────────────────────────────
    static FieldInfo F_ItemStack;      // XUiC_ItemStack.itemStack（protected）
    static PropertyInfo P_StackLoc;    // XUiC_ItemStack.StackLocation
    static PropertyInfo P_SlotNum;     // XUiC_ItemStack.SlotNumber
    static PropertyInfo P_UserLocked;  // XUiC_ItemStack.UserLockedSlot（玩家锁/收藏）
    static PropertyInfo P_StackLock;   // XUiC_ItemStack.StackLock（系统锁 Assemble/Quest/Tool/Hidden）
    static PropertyInfo P_InfoWindow;  // XUiC_ItemStack.InfoWindow
    static PropertyInfo P_HoverEntry;  // XUiC_ItemInfoWindow.HoverEntry（引擎权威悬停指针，兜底用）
    static FieldInfo F_BuySellCounter; // XUiC_ItemInfoWindow.BuySellCounter（public 字段）
    static PropertyInfo P_Count;       // XUiC_Counter.Count（整堆出售用）
    static PropertyInfo P_Xui;         // XUiController.xui
    static FieldInfo F_XuiTrader;      // XUi.Trader（XUiM_Trader）
    static FieldInfo F_TraderData;     // XUiM_Trader.Trader（TraderData，null 即不在商人界面）
    static PropertyInfo P_PlayerUI;    // XUi.playerUI
    static PropertyInfo P_EntityPlayer; // LocalPlayerUI.entityPlayer
    static FieldInfo F_Inventory;      // EntityAlive.inventory
    static PropertyInfo P_HoldingIdx;  // Inventory.holdingItemIdx（public virtual）
    static bool ReflectionReady;

    // ── 降级判定用的可选反射（缺项只关掉对应降级路径，绝不影响主功能）──
    static PropertyInfo P_IsLocked;        // XUiC_ItemStack.IsLocked（:388631 public getter）
    static FieldInfo F_IsOver;             // XUiC_ItemStack.isOver（:388360 private）
    static PropertyInfo P_ViewComponent;   // XUiController.ViewComponent
    static PropertyInfo P_IsVisible;       // XUiView.IsVisible
    static PropertyInfo P_GuiWindowManager; // LocalPlayerUI.windowManager（GUIWindowManager）
    static MethodInfo M_IsInputActive;     // GUIWindowManager.IsInputActive()（:487109）
    static bool FallbackReady;             // 悬停兜底三重校验是否可用
    static bool InputFocusCheckReady;      // 输入焦点判定是否可用

    // ========================================================================
    public void InitMod(Mod _modInstance)
    {
        try
        {
            string cfgPath = null;
            try { cfgPath = Path.Combine(_modInstance.Path, CfgName); }
            catch (Exception e) { XinLog.Warn("无法解析模组路径，使用内置默认配置：" + e.Message); }
            LoadConfig(cfgPath);

            if (!SetupReflection())
            {
                XinLog.Err("未挂载：关键成员反射失败（详见上方逐项日志）");
                return;
            }

            MethodInfo hoverM = AccessTools.Method(typeof(XUiC_ItemStack), "OnHovered", new Type[] { typeof(bool) });
            if (hoverM == null)
            {
                XinLog.Err("未找到 XUiC_ItemStack.OnHovered(bool)，未挂载");
                return;
            }
            MethodInfo updateM = AccessTools.Method(typeof(XUiC_ItemInfoWindow), "Update", new Type[] { typeof(float) });
            if (updateM == null)
            {
                XinLog.Err("未找到 XUiC_ItemInfoWindow.Update(float)，未挂载");
                return;
            }
            MethodInfo sellM = AccessTools.Method(typeof(ItemActionEntrySell), "OnActivated", Type.EmptyTypes);
            if (sellM == null)
            {
                XinLog.Err("未找到 ItemActionEntrySell.OnActivated，未挂载（否则长按会一直重复卖选中格）");
                return;
            }

            Harmony h = new Harmony("zz.xin.trader.hoversell");
            h.Patch(hoverM, postfix: new HarmonyMethod(typeof(XinTraderHoverSellInit).GetMethod("OnHoveredPostfix", BindingFlags.Public | BindingFlags.Static)));
            h.Patch(updateM, postfix: new HarmonyMethod(typeof(XinTraderHoverSellInit).GetMethod("UpdatePostfix", BindingFlags.Public | BindingFlags.Static)));
            h.Patch(sellM, prefix: new HarmonyMethod(typeof(XinTraderHoverSellInit).GetMethod("SellPrefix", BindingFlags.Public | BindingFlags.Static)));

            if (!CfgEnabled)
                XinLog.Warn("开启=false：补丁已挂载但不会触发任何出售，仅保留原版行为");

            XinLog.Info("v" + Version + " 已加载：长按 " + HotkeyText + " 悬停自动出售"
                + "（长按 " + LongPressSec.ToString("0.##", CultureInfo.InvariantCulture)
                + "s / 间隔 " + SellIntervalSec.ToString("0.##", CultureInfo.InvariantCulture)
                + "s / 整堆=" + (SellWholeStack ? "开" : "关")
                + " / 跳过锁定=" + (SkipLocked ? "开" : "关")
                + " / 跳过手持=" + (SkipHolding ? "开" : "关")
                + " / 调试日志=" + (DebugLog ? "开" : "关")
                + "）[新版·悬停格接管]");
        }
        catch (Exception e)
        {
            XinLog.Err("挂载失败：" + e);
        }
    }

    // ========================================================================
    // 挂点 A：XUiC_ItemStack.OnHovered(bool) Postfix —— 维护静态「当前悬停格」
    // ========================================================================
    public static void OnHoveredPostfix(XUiC_ItemStack __instance, bool __0)
    {
        if (!CfgEnabled || !ReflectionReady || __instance == null) return;
        try
        {
            if (!__0)
            {
                if (HoverStack == __instance) ClearHover();
                return;
            }
            int loc = GetLoc(__instance);
            if (loc != LocBackpack && loc != LocToolBelt)
            {
                if (HoverStack == __instance) ClearHover();
                return;
            }
            HoverStack = __instance;
            ClearFailMarks();
        }
        catch (Exception e)
        {
            LogOnce("OnHovered 异常：" + e.Message);
        }
    }

    // ========================================================================
    // 挂点 B：XUiC_ItemInfoWindow.Update(float) Postfix —— 长按状态机 + 定时出售
    // ========================================================================
    public static void UpdatePostfix(XUiC_ItemInfoWindow __instance)
    {
        if (!CfgEnabled || !ReflectionReady) return;
        try
        {
            object xuiObj = ReadInst(P_Xui, __instance);
            if (xuiObj == null || !IsTraderOpen(xuiObj))
            {
                ResetState(true);
                return;
            }
            // 缓存当前 XUi：窗口组一关，本挂点就不再被调度（XUi.Update 门控 + AlwaysUpdate()==false），
            // 届时只剩 SellPrefix 能跑，靠这个缓存判定"窗口已关"并复位状态机。
            CachedXui = xuiObj;

            // 同一帧只处理一次：XUiC_ItemInfoWindow 可能有多个实例（背包 / 商人各一）
            int frame = Time.frameCount;
            if (FrameStamp == frame) return;
            FrameStamp = frame;

            RefreshHoverFallback(__instance);

            bool held = ReadHotkey(xuiObj);
            float now = Time.realtimeSinceStartup;
            if (held)
            {
                if (HoldStart < 0f) HoldStart = now;
                if (!Mode && now - HoldStart >= LongPressSec)
                {
                    Mode = true;
                    XinLog.Info("已进入悬停自动出售模式（长按满 " + LongPressSec.ToString("0.##", CultureInfo.InvariantCulture)
                        + " 秒）；保持按住并用鼠标划过背包/腰带格子即整堆卖出，松手立即退出");
                }
            }
            else
            {
                if (Mode) XinLog.Info("已退出悬停自动出售模式（松手）");
                Mode = false;
                HoldStart = -1f;
                ClearFailMarks();
                return;
            }

            if (!Mode) return;
            if (now - LastSellAt < SellIntervalSec) return;
            LastSellAt = now;
            TrySellHover(xuiObj);
        }
        catch (Exception e)
        {
            LogOnce("Update 异常：" + e.Message + " | " + e.StackTrace);
        }
    }

    // ========================================================================
    // 挂点 C：ItemActionEntrySell.OnActivated Prefix
    //   mode == false → 放行（短按/点按钮的原版行为完全不变）
    //   mode == true  → 拦截原版调用，改由本插件的定时器卖「悬停格」
    // ========================================================================
    public static bool SellPrefix()
    {
        try
        {
            if (SelfCall) return true;
            if (Mode)
            {
                // 关窗 / 死亡 / 传送后 XUiC_ItemInfoWindow.Update 不再被调度，ResetState 跑不到，
                // Mode 会残留 true 并继续吞掉原版调用。这里做窗口失效检测：只有确实已离开商人界面才复位，
                // 并且只在复位这一下打日志（不会每帧刷）。
                object xu = CachedXui;
                if (xu == null || !IsTraderOpen(xu))
                {
                    Mode = false;
                    HoldStart = -1f;
                    ClearFailMarks();
                    XinLog.Info("已退出悬停自动出售模式（离开商人界面）");
                    return true;
                }
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            // qa-A：任何意外都必须退回原版行为，绝不允许把原版出售拦死
            Mode = false;
            HoldStart = -1f;
            ClearFailMarks();
            LogOnce("SellPrefix 异常（已退回原版行为）：" + e.Message);
            return true;
        }
    }

    // ========================================================================
    // 出售执行
    // ========================================================================
    static void TrySellHover(object xuiObj)
    {
        XUiC_ItemStack ctl = HoverStack;
        if (ctl == null) return;
        ItemStack st = ReadStack(ctl);
        if (st == null) return;
        if (st.count <= 0) return;
        if (st.itemValue == null) return;

        int type = st.itemValue.type;
        int cnt = st.count;

        // 永久拉黑只在「原版判定不可卖 / 价格为 0」时使用，且必须同格 + 同 type + 同 count 才命中
        if (BlockedStack == ctl && BlockedType == type && BlockedCount == cnt) return;

        // 临时冷却：库存上限 / 倍数 / 空位这类可恢复原因，冷却到点后允许重试（不再永久拦截）
        if (CooldownStack == ctl && Time.realtimeSinceStartup < CooldownUntil) return;

        int loc = GetLoc(ctl);
        if (loc != LocBackpack && loc != LocToolBelt) return;
        int slot = ReadInt(P_SlotNum, ctl);

        // 保护 1/2：玩家锁（收藏）与系统锁（组装/任务/工具/隐藏）
        if (SkipLocked)
        {
            if (ReadBool(P_UserLocked, ctl)) return;
            if (ReadBool(P_StackLock, ctl)) return;
        }
        // 保护 3：腰带正在手持的那一格
        if (SkipHolding && loc == LocToolBelt)
        {
            object inv = GetPlayerInventory(xuiObj);
            if (inv != null && ReadInt(P_HoldingIdx, inv) == slot) return;
        }

        object iwObj = ReadInst(P_InfoWindow, ctl);
        if (iwObj == null) return;
        object counterObj = F_BuySellCounter.GetValue(iwObj);
        if (counterObj == null) return;
        int originalCount = ReadInt(P_Count, counterObj);
        int target = SellWholeStack ? cnt : originalCount;
        if (target <= 0) target = 1;

        ItemActionEntrySell entry = new ItemActionEntrySell(ctl);
        bool sold = false;
        bool notSellable = false;
        bool degradedPriceZero = false;
        int attempts = 0;
        int attemptCount = target;
        try
        {
            // 第 1 拍按整堆数量；若被原版裁成更小的可卖量（suggested），下一拍就用 suggested 再卖，
            // 直到成交、或原版不再给出更小的量（最多 MaxSellAttempts 拍，保证「商人能收 N 件就卖 N 件」）。
            while (attempts < MaxSellAttempts)
            {
                attempts++;
                if (attemptCount <= 0) break;
                P_Count.SetValue(counterObj, attemptCount, null);
                entry.RefreshEnabled();
                if (!entry.Enabled)
                {
                    // qa-F：RefreshEnabled 的 PriceTooLow 是**按 count 算总价**
                    // （XUiM_Trader.GetSellPrice(xui, itemValue, count, itemClass) <= 0，:356999-357002）。
                    // 第 2/3 拍把 Count 换成更小的 suggested 后，低价可堆叠物品的总价可能取整为 0 ⇒
                    // 这**不是**"不可卖"，只是"这个量太小"。所以：
                    //   · 首拍（attempts == 1，按整堆原量判）不可卖 → 才算真的不可卖，永久拉黑；
                    //   · 降级拍不可卖 → 绝不拉黑，改走可恢复的 1.5 秒冷却通道。
                    if (attempts == 1) notSellable = true;
                    else degradedPriceZero = true;
                    break;
                }
                SelfCall = true;
                try { entry.OnActivated(); }
                finally { SelfCall = false; }
                // 原版直接把同一个 ItemStack 对象的 count 扣减：没被扣减 = 这一拍没成交
                sold = st.count < cnt;
                if (sold) break;
                // 未成交 ⇒ 原版很可能已把计数框改成它算出的可收量/合法量（:357117 上限、:357131 倍数）
                int suggested = ReadInt(P_Count, counterObj);
                if (suggested <= 0 || suggested >= attemptCount) break;
                attemptCount = suggested;
            }
        }
        catch (Exception e)
        {
            LogOnce("出售异常：" + e.Message);
        }
        finally
        {
            try
            {
                P_Count.SetValue(counterObj, originalCount, null);
                XUiController counterCtl = counterObj as XUiController;
                if (counterCtl != null) counterCtl.RefreshBindings();
            }
            catch { }
        }

        float now = Time.realtimeSinceStartup;
        string locName = LocName(loc);
        if (sold)
        {
            ClearFailMarks();
            if (!Informed)
            {
                Informed = true;
                XinLog.Info("已生效：悬停自动出售完成首件 —— 格位 " + locName + "#" + slot
                    + " 物品 " + SafeName(st) + " ×" + cnt
                    + (attempts > 1 ? "（第 " + attempts + " 拍按原版可收量成交）" : ""));
            }
            if (DebugLog)
                XinLog.Info("自动出售：" + locName + "#" + slot + " " + SafeName(st) + " ×" + cnt
                    + "（" + (SellWholeStack ? "整堆" : "按计数框数量")
                    + (attempts > 1 ? "；第 " + attempts + " 拍降级为原版可收量" : "") + "）");
        }
        else
        {
            if (notSellable)
            {
                // 只有「首拍按整堆原量就判不可卖 / 价格为 0」才永久拉黑该格（同格 + 同 type + 同 count）
                BlockedStack = ctl; BlockedType = type; BlockedCount = cnt;
                if (DebugLog) XinLog.Info("跳过（原版判定不可卖或价格为 0）：" + SafeName(st) + " ×" + cnt);
            }
            else
            {
                // 可恢复原因（商人库存上限 / 经济堆叠倍数 / 背包无空位 / 降级拍总价为 0）：只做限频冷却，绝不永久拦截
                CooldownStack = ctl; CooldownUntil = now + RetryCooldownSec;
            }
            if (now >= NoticeUntil)
            {
                NoticeUntil = now + RetryCooldownSec;
                if (degradedPriceZero)
                    XinLog.Info("降级拍总价为 0（量太小，不是不可卖）：" + SafeName(st) + " ×" + cnt
                        + " @ " + locName + "#" + slot + "；已冷却 "
                        + RetryCooldownSec.ToString("0.#", CultureInfo.InvariantCulture) + " 秒后重试该格");
                else
                    XinLog.Info("本轮未成交（原版规则拦截，可恢复）：" + SafeName(st) + " ×" + cnt
                        + " @ " + locName + "#" + slot + "；已尝试 " + attempts + " 拍，"
                        + RetryCooldownSec.ToString("0.#", CultureInfo.InvariantCulture) + " 秒后再试该格");
            }
        }
    }

    // ========================================================================
    // 反射 / 取值助手
    // ========================================================================
    static bool SetupReflection()
    {
        int missing = 0;
        F_ItemStack = Req(AccessTools.Field(typeof(XUiC_ItemStack), "itemStack"), "XUiC_ItemStack.itemStack", ref missing);
        P_StackLoc = Req(AccessTools.Property(typeof(XUiC_ItemStack), "StackLocation"), "XUiC_ItemStack.StackLocation", ref missing);
        P_SlotNum = Req(AccessTools.Property(typeof(XUiC_ItemStack), "SlotNumber"), "XUiC_ItemStack.SlotNumber", ref missing);
        P_UserLocked = Req(AccessTools.Property(typeof(XUiC_ItemStack), "UserLockedSlot"), "XUiC_ItemStack.UserLockedSlot", ref missing);
        P_StackLock = Req(AccessTools.Property(typeof(XUiC_ItemStack), "StackLock"), "XUiC_ItemStack.StackLock", ref missing);
        P_InfoWindow = Req(AccessTools.Property(typeof(XUiC_ItemStack), "InfoWindow"), "XUiC_ItemStack.InfoWindow", ref missing);
        P_HoverEntry = Req(AccessTools.Property(typeof(XUiC_ItemInfoWindow), "HoverEntry"), "XUiC_ItemInfoWindow.HoverEntry", ref missing);
        F_BuySellCounter = Req(AccessTools.Field(typeof(XUiC_ItemInfoWindow), "BuySellCounter"), "XUiC_ItemInfoWindow.BuySellCounter", ref missing);
        P_Count = Req(AccessTools.Property(typeof(XUiC_Counter), "Count"), "XUiC_Counter.Count", ref missing);
        P_Xui = Req(AccessTools.Property(typeof(XUiController), "xui"), "XUiController.xui", ref missing);
        F_XuiTrader = Req(AccessTools.Field(typeof(XUi), "Trader"), "XUi.Trader", ref missing);
        F_TraderData = Req(AccessTools.Field(typeof(XUiM_Trader), "Trader"), "XUiM_Trader.Trader", ref missing);
        P_PlayerUI = Req(AccessTools.Property(typeof(XUi), "playerUI"), "XUi.playerUI", ref missing);
        P_EntityPlayer = Req(FindProp(typeof(LocalPlayerUI), "entityPlayer"), "LocalPlayerUI.entityPlayer", ref missing);
        F_Inventory = Req(FindField(typeof(EntityPlayerLocal), "inventory"), "EntityAlive.inventory", ref missing);
        P_HoldingIdx = Req(AccessTools.Property(typeof(Inventory), "holdingItemIdx"), "Inventory.holdingItemIdx", ref missing);

        ReflectionReady = missing == 0;
        if (!ReflectionReady) XinLog.Err("反射校验未通过：共 " + missing + " 项缺失（上方已逐项列出）");

        // ── 可选降级路径：任一缺失只关闭该路径并打 Warning，绝不 abort 主功能 ──
        P_IsLocked = FindProp(typeof(XUiC_ItemStack), "IsLocked");          // :388631 public getter
        F_IsOver = FindField(typeof(XUiC_ItemStack), "isOver");             // :388360 private
        P_ViewComponent = FindProp(typeof(XUiController), "ViewComponent"); // :358140 public
        P_IsVisible = FindProp(typeof(XUiView), "IsVisible");
        FallbackReady = P_IsLocked != null && F_IsOver != null && P_ViewComponent != null && P_IsVisible != null;
        if (!FallbackReady)
            XinLog.Warn("悬停兜底已关闭（IsLocked/isOver/ViewComponent/IsVisible 反射不全），悬停格只由 OnHovered 挂点维护");

        P_GuiWindowManager = FindProp(typeof(LocalPlayerUI), "windowManager");
        M_IsInputActive = AccessTools.Method(typeof(GUIWindowManager), "IsInputActive", Type.EmptyTypes);
        InputFocusCheckReady = P_GuiWindowManager != null && M_IsInputActive != null;
        if (!InputFocusCheckReady)
            XinLog.Warn("输入焦点判定不可用（打字时热键仍会响应，非致命）");

        return ReflectionReady;
    }

    static T Req<T>(T member, string name, ref int missing) where T : MemberInfo
    {
        if (member == null)
        {
            missing++;
            XinLog.Err("未找到 " + name);
        }
        return member;
    }

    static FieldInfo FindField(Type t, string name)
    {
        for (Type b = t; b != null; b = b.BaseType)
        {
            FieldInfo f = b.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }
        return null;
    }

    static PropertyInfo FindProp(Type t, string name)
    {
        for (Type b = t; b != null; b = b.BaseType)
        {
            PropertyInfo p = b.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (p != null) return p;
        }
        return null;
    }

    static object ReadInst(PropertyInfo p, object o) { return p.GetValue(o, null); }
    static int ReadInt(PropertyInfo p, object o) { object v = p.GetValue(o, null); return v == null ? -1 : Convert.ToInt32(v); }
    static bool ReadBool(PropertyInfo p, object o) { object v = p.GetValue(o, null); return v is bool && (bool)v; }

    static ItemStack ReadStack(XUiC_ItemStack ctl)
    {
        object v = F_ItemStack.GetValue(ctl);
        return v as ItemStack;
    }

    static int GetLoc(XUiC_ItemStack ctl)
    {
        object v = P_StackLoc.GetValue(ctl, null);
        return v == null ? -1 : Convert.ToInt32(v);
    }

    static string LocName(int loc)
    {
        if (loc == LocBackpack) return "Backpack";
        if (loc == LocToolBelt) return "ToolBelt";
        return "Loc" + loc;
    }

    static object GetPlayerInventory(object xuiObj)
    {
        try
        {
            object pui = P_PlayerUI.GetValue(xuiObj, null);
            if (pui == null) return null;
            object epl = P_EntityPlayer.GetValue(pui, null);
            if (epl == null) return null;
            return F_Inventory.GetValue(epl);
        }
        catch { return null; }
    }

    static string SafeName(ItemStack st)
    {
        try
        {
            ItemClass ic = st.itemValue == null ? null : st.itemValue.ItemClass;
            return ic == null ? ("type#" + (st.itemValue == null ? 0 : st.itemValue.type)) : ic.GetItemName();
        }
        catch { return "unknown"; }
    }

    // ========================================================================
    // 状态维护
    // ========================================================================
    static void ClearHover()
    {
        HoverStack = null;
        ClearFailMarks();
    }

    /// <summary>清掉「永久拉黑」与「临时冷却」两种失败标记（换格 / 松手 / 离开商人界面 / 成交后都调用）。</summary>
    static void ClearFailMarks()
    {
        BlockedStack = null; BlockedType = -1; BlockedCount = -1;
        CooldownStack = null; CooldownUntil = 0f;
    }

    static void ResetState(bool allowLog)
    {
        if (Mode && allowLog && DebugLog) XinLog.Info("已退出悬停自动出售模式（离开商人界面）");
        Mode = false;
        HoldStart = -1f;
        FrameStamp = -1;
        ClearHover();
    }

    /// <summary>
    /// 兜底：若挂点 A 因错序/被吞没丢掉了悬停记录，回读引擎权威指针 HoverEntry(:387020)。
    /// 危险在于 OnHovered 只在 `!IsLocked && InfoWindow.ViewComponent.IsVisible` 时才设/清 HoverEntry
    /// （:389466-389496），锁定格或窗口隐藏时会残留"上一个非锁格"的指针 ⇒ 直接拿来卖会误卖旧格。
    /// 因此这里必须三重校验：① InfoWindow 自身可见 ② 该格未锁定 ③ 该格 isOver == true
    /// （isOver 是 :388360 private 字段，反射取不到就整条兜底关闭 —— 宁可没有兜底，也不留误卖路径）。
    /// </summary>
    static void RefreshHoverFallback(XUiC_ItemInfoWindow iw)
    {
        if (HoverStack != null || !FallbackReady) return;
        try
        {
            // ① 信息窗自身必须可见（窗口隐藏时 HoverEntry 不会被清，指针是陈旧的）
            if (P_ViewComponent == null) return;
            object vc = P_ViewComponent.GetValue(iw, null);
            if (vc == null) return;
            PropertyInfo vis = P_IsVisible ?? FindProp(vc.GetType(), "IsVisible");
            if (vis == null) return;
            object visVal = vis.GetValue(vc, null);
            if (!(visVal is bool) || !(bool)visVal) return;

            object v = P_HoverEntry.GetValue(iw, null);
            XUiC_ItemStack ctl = v as XUiC_ItemStack;
            if (ctl == null) return;

            // ② 锁定格不参与（原版此时压根不会更新 HoverEntry，留下来的必然不是它）
            object lockedVal = P_IsLocked.GetValue(ctl, null);
            if (lockedVal is bool && (bool)lockedVal) return;

            // ③ 必须真的"鼠标正停在这一格"（isOver 由 OnHovered 无条件写入 :389465）
            object overVal = F_IsOver.GetValue(ctl);
            if (!(overVal is bool) || !(bool)overVal) return;

            int loc = GetLoc(ctl);
            if (loc == LocBackpack || loc == LocToolBelt) HoverStack = ctl;
        }
        catch { }
    }

    static bool IsTraderOpen(object xuiObj)
    {
        object traderModel = F_XuiTrader.GetValue(xuiObj);
        if (traderModel == null) return false;
        return F_TraderData.GetValue(traderModel) != null;
    }

    /// <summary>
    /// 当前是否有输入焦点（商人界面里在搜索框/控制台打字时不该触发长按热键）。
    /// 语义已实证：GUIWindowManager.IsInputActive()（:487109）= `UIInput.selection` 激活 / 顶层窗口
    /// `isInputActive`（仅控制台 :486514 与截图窗 :487892 会置 true）/ UGUI InputField·TMP_InputField
    /// 聚焦 / 控制台显示 —— 都是"有输入焦点"，不是"窗口可响应输入"，因此商人界面未打字时为 false，
    /// 不会把功能一刀杀死。原版范式同款：:372280 / :412388 / :448672 都是"无输入焦点才处理按键"。
    /// 任何异常一律按"无焦点"处理（宁可不拦，也不能让判定失效功能）。
    /// </summary>
    static bool InputFocusActive(object xuiObj)
    {
        if (!InputFocusCheckReady) return false;
        try
        {
            object pui = P_PlayerUI.GetValue(xuiObj, null);
            if (pui == null) return false;
            object wm = P_GuiWindowManager.GetValue(pui, null);
            if (wm == null) return false;
            object r = M_IsInputActive.Invoke(wm, null);
            return r is bool && (bool)r;
        }
        catch (Exception e)
        {
            // 运行期异常不再静默（静默会让"打字时误触发"无法归因）；只打一次，且仍按"无焦点"处理
            LogOnce("输入焦点判定异常（按无焦点处理）：" + e.Message);
            return false;
        }
    }

    /// <summary>
    /// 热键是否按住。无修饰键时每帧只调用 1 次 Input.GetKey（热路径零分配）；
    /// 配置了修饰键时才额外查询 Alt/Ctrl/Shift 的左右键。
    /// 输入焦点优先：有焦点直接返回 false（不累计长按、不进模式）。
    /// </summary>
    static bool ReadHotkey(object xuiObj)
    {
        if (InputFocusActive(xuiObj))
        {
            if (!LoggedInputFocus && DebugLog)
            {
                LoggedInputFocus = true;
                XinLog.Info("热键被输入焦点抑制（当前在输入框/控制台打字，不算长按；本条只提示一次）");
            }
            return false;
        }
        if (NeedAlt || NeedCtrl || NeedShift)
        {
            bool alt = !NeedAlt || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool ctrl = !NeedCtrl || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = !NeedShift || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!(alt && ctrl && shift)) return false;
        }
        return Input.GetKey(Hotkey);
    }

    static void LogOnce(string msg)
    {
        if (ExceptionLogged) return;
        ExceptionLogged = true;
        XinLog.Err("" + msg + "（后续同类异常不再重复输出）");
    }

    // ========================================================================
    // 配置
    // ========================================================================
    static void LoadConfig(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            if (!string.IsNullOrEmpty(path)) WriteDefaultConfig(path);
            return;
        }
        try
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Length == 0) continue;

                if (k == "开启") CfgEnabled = ParseBool(v, true);
                else if (k == "热键") { HotkeyText = v; ParseHotkey(v); }
                else if (k == "长按秒数") LongPressSec = Clamp(ParseFloat(v, LongPressSec), 0.1f, 3.0f);
                else if (k == "出售间隔秒") SellIntervalSec = Clamp(ParseFloat(v, SellIntervalSec), 0.05f, 2.0f);
                else if (k == "整堆出售") SellWholeStack = ParseBool(v, true);
                else if (k == "跳过锁定") SkipLocked = ParseBool(v, true);
                else if (k == "跳过手持") SkipHolding = ParseBool(v, true);
                else if (k == "调试日志") DebugLog = ParseBool(v, true);
            }
        }
        catch (Exception e)
        {
            XinLog.Warn("读取配置失败，使用默认值：" + e.Message);
        }
    }

    static void ParseHotkey(string v)
    {
        NeedAlt = NeedCtrl = NeedShift = false;
        KeyCode main = KeyCode.A;
        string[] parts = (v ?? "").Split('+');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i].Trim().ToLowerInvariant();
            if (p.Length == 0) continue;
            if (p == "alt") { NeedAlt = true; continue; }
            if (p == "ctrl" || p == "control") { NeedCtrl = true; continue; }
            if (p == "shift") { NeedShift = true; continue; }
            string ks = char.ToUpperInvariant(p[0]) + p.Substring(1);
            try { main = (KeyCode)Enum.Parse(typeof(KeyCode), ks, true); }
            catch { XinLog.Warn("无法解析主键 '" + p + "'，退回 A"); main = KeyCode.A; }
        }
        Hotkey = main;
        HotkeyText = (NeedCtrl ? "Ctrl+" : "") + (NeedAlt ? "Alt+" : "") + (NeedShift ? "Shift+" : "") + main.ToString();
    }

    static void WriteDefaultConfig(string path)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# ZZZ_XinMod_UL · 商人悬停长按自动出售（03-008 XinTraderHoverSell）v" + Version + "\r\n");
            sb.Append("# 只在商人交易界面打开时生效；改完保存并重启游戏。\r\n");
            sb.Append("# 长按热键达到「长按秒数」后进入悬停自动出售模式：鼠标划到哪个可卖格就整堆卖掉哪一格，松手立即退出。\r\n");
            sb.Append("# 短按（不足「长按秒数」）保持原版行为不变。\r\n");
            sb.Append("\r\n");
            sb.Append("开启=true\r\n");
            sb.Append("热键=A\r\n");
            sb.Append("长按秒数=0.4\r\n");
            sb.Append("出售间隔秒=0.12\r\n");
            sb.Append("整堆出售=true\r\n");
            sb.Append("跳过锁定=true\r\n");
            sb.Append("跳过手持=true\r\n");
            sb.Append("调试日志=true\r\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            XinLog.Info("未找到配置文件，已写出默认配置：" + CfgName);
        }
        catch (Exception e)
        {
            XinLog.Warn("写出默认配置失败：" + e.Message);
        }
    }

    static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        string s = v.Trim().ToLowerInvariant();
        if (s == "true" || s == "1" || s == "是" || s == "on" || s == "yes") return true;
        if (s == "false" || s == "0" || s == "否" || s == "off" || s == "no") return false;
        return def;
    }

    static float ParseFloat(string v, float def)
    {
        float f;
        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
        if (float.TryParse(v, out f)) return f;
        return def;
    }

    static float Clamp(float v, float lo, float hi)
    {
        if (v < lo) return lo;
        if (v > hi) return hi;
        return v;
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "TRADERHOVER";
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
        Log.Warning("「XinMod_TRADERHOVER_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

