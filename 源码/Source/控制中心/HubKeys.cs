//  HubKeys.cs —— 控制中心 · 热键注册表（v1.9.0 新增）
//  作者：Xinyu莘禹
//  为什么需要它：
//   v1.8.x 的热键是「散装」的——面板热键在 Patch_Hub_PlayerUpdate 里每帧内联
//   解析字符串，尸体清除键在
//   2_CorpseCleanup.dll 里另一份。三份解析各有各的毛病（修饰键判定不一致、
//   改配置后不重解析、多余修饰键不校验），面板也没法统一列出/修改。
//   这里做一个登记表，每个热键一条记录，UI 只认这张表。
//
//  设计约束（都是踩过的坑，别改）：
//   ① 键位一律沿用**既有**配置键，不新增 2_Hub.cfg 键：
//        · 2_Hub.cfg「面板热键」      = 控制中心面板
//        · 2_CorpseCleanup.cfg「清除热键」= 尸体速清一键清除
//      这样旧配置直接可用，不存在「旧 cfg 缺新键」的兼容问题（P113）。
//   ② 改键后必须**立刻生效**，不能等重启：
//        · 面板热键：改 HubCfg.PanelKey 即可（本类缓存按字符串变化自动重解析）
//        · 尸体清除键：CorpseCleanup 的解析有 keyParsed 门闩（CorpseCleanup.cs:344），
//          改字段不会自动重解析 → 反射调私有 ParseClearKey()（CorpseCleanup.cs:374）
//   ③ 按键捕获必须自己遍历 KeyCode 判 GetKeyDown：Unity 的
//      Input.GetKeyDown(string) 不接受 "Alt+K" 这种组合写法，会每帧抛
//      "Input Key named: Alt+K is unknown" 刷爆日志（SPEC 已实锤）。
//   ④ 游戏默认键表只收录**有实证**的键（见 GameDefaults 注释），不猜。
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>一条热键登记项。</summary>
public sealed class HotkeyBinding
{
    /// <summary>稳定标识（日志与监听状态都用它）</summary>
    public string Id;
    /// <summary>面板上显示的功能名</summary>
    public string Name;
    /// <summary>默认键位（KeyCode 写法，如 LeftAlt+K）；空表示无默认</summary>
    public string Default;
    /// <summary>管辖方：Hub 自身 / 外部 DLL 名 / 游戏引擎</summary>
    public string Owner;
    /// <summary>是否允许面板内改键</summary>
    public bool Editable;
    /// <summary>只读原因 / 生效时机说明（可空）</summary>
    public string Note;
    /// <summary>读当前键位（返回 null 或空表示未设置）</summary>
    public Func<string> Read;
    /// <summary>写新键位（内部负责落盘 + 立即生效）</summary>
    public Action<string> Write;

    /// <summary>
    /// 触发回调（v2.10.0 总控调度新增）。
    /// 外部 DLL 注册时提供；null = 该项只做展示/只读，不参与 PollAll 轮询。
    /// </summary>
    public Action Trigger;

    /// <summary>
    /// 功能是否启用（v2.11.0 补：任务书要求「Hub 关闭某功能 = 调用其回调立即停止监听并恢复默认行为」）。
    /// PollAll 每帧触发前先问它；false 则直接跳过，连 Down() 都不算。
    /// null = 视为始终启用（内置项与未提供者走这条）。
    /// </summary>
    public Func<bool> Enabled;

    // 触发检测的解析缓存（PollAll 每帧调，绝不能每帧 split 字符串）
    private string _cRaw;
    private bool _cAlt, _cCtrl, _cShift;
    private KeyCode _cMain = KeyCode.None;

    /// <summary>
    /// 这一帧是否按下了本项热键（修饰键严格相等，防「配成 K 时按 Alt+K 也触发」的老毛病）。
    /// rawCombo = 当前生效键位；键位字符串变化时自动重解析。
    /// </summary>
    public bool Down(string rawCombo)
    {
        if (string.IsNullOrEmpty(rawCombo)) { _cMain = KeyCode.None; _cRaw = rawCombo; return false; }
        if (_cRaw != rawCombo)
        {
            _cRaw = rawCombo;
            bool a, c, s;
            KeyCode m;
            if (HubKeys.TryParse(rawCombo, out a, out c, out s, out m))
            {
                _cAlt = a; _cCtrl = c; _cShift = s; _cMain = m;
            }
            else
            {
                _cMain = KeyCode.None;
                XinLog.Err(" 热键「" + Name + "」写法无法识别：" + rawCombo + "（该项本次运行不可用）");
            }
        }
        if (_cMain == KeyCode.None) return false;
        if (!Input.GetKeyDown(_cMain)) return false;
        bool ga = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool gc = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool gs = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        return ga == _cAlt && gc == _cCtrl && gs == _cShift;
    }
}

/// <summary>控制中心统一热键注册表 + 改键监听。</summary>
public static class HubKeys
{
    /// <summary>全部登记项（Init 后有效）</summary>
    public static readonly List<HotkeyBinding> All = new List<HotkeyBinding>();

    // 监听状态

    /// <summary>是否正在等待用户按下新组合键</summary>
    public static bool Listening { get; private set; }
    /// <summary>正在改的登记项 Id</summary>
    public static string ListeningId { get; private set; }
    /// <summary>监听状态下的提示文案（冲突/取消等）</summary>
    public static string ListenHint { get; private set; }

    private static float _listenStart;

    // 面板热键解析缓存

    private static string _panelRaw;
    private static bool _panelAlt;
    private static bool _panelCtrl;
    private static bool _panelShift;
    private static KeyCode _panelMain = KeyCode.None;

    // v2.10.0 总控调度（HotkeyBus）
    //
    // 目标（用户 2026-10-28 定的架构）：所有模组功能的快捷键统一在 Hub 内登记、改键、
    // 触发判定，功能 DLL 不再各自写 Input.GetKeyDown —— 改键只改这一处，
    // 冲突只在注册时判定一次，输入态（聊天/控制台/模态窗/输入锁）统一过滤。
    //
    // 与 v1.9.0 的关系：v1.9.0 只有「登记 + 改键」两张表，触发判定还散在各处
    // （PanelDown / PerfHost / CorpseCleanup 各一份）。这里补上第三件事：Trigger 回调
    // 轮询，并把键位统一落到 Config\2_hub_hotkeys.xml（不再依赖各功能自己的 cfg 键）。

    /// <summary>2_hub_hotkeys.xml 的键位覆盖表（id → combo），优先级高于各功能自己的 cfg。</summary>
    private static readonly Dictionary<string, string> _overrides =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private static string _overridePath;
    private static bool _overrideLoaded;

    /// <summary>最近一次 Hub 热键真正触发的时刻（unscaledTime）。供 Alt 告警降噪：刚用过 Alt+O 就不该报「被拦截」。</summary>
    public static float LastFireAt = -99f;

    /// <summary>已挂上触发回调的登记项数量（日志/自检用）。</summary>
    public static int TriggerCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < All.Count; i++) { if (All[i].Trigger != null) n++; }
            return n;
        }
    }

    // 尸体清除键的默认值
    // 注意：CorpseCleanup.cs:56 的字段初始值是 "Alt+F7"（历史遗留），
    // 但出厂 2_CorpseCleanup.cfg 与 README 2.2 都是 Alt+O，且游戏内实际生效的
    // 也是 cfg 里那个值。"恢复默认"按出厂配置理解，取 Alt+O。
    private const string CorpseDefaultKey = "Alt+O";

    // 游戏默认键表（只收实证过的）
    // 来源①：Hub.cs 文件头注释记录的反编译实证
    //        PlayerActionsPermanent.CreateDefaultKeyboardBindings()
    //        Inventory=Tab(:160350) Skills=N(:160351) Quests=O(:160352)
    //        Challenges=Y(:160353) Character=B(:160354) Map=M(:160355)
    //        Creative=U(:160356) Scoreboard=I(:160357)
    // 来源②：README 13.3 实证——镭射指示器靠配件 onSelfItemActivate 触发，
    //        走的是游戏「激活物品」键，默认 F。
    // 不收录 WASD/鼠标/其它动作键（没有实证出处，不猜）。
    private static readonly Dictionary<KeyCode, string> GameDefaults = new Dictionary<KeyCode, string>
    {
        { KeyCode.Tab, "背包" },
        { KeyCode.N,   "技能" },
        { KeyCode.O,   "任务" },
        { KeyCode.Y,   "挑战" },
        { KeyCode.B,   "角色" },
        { KeyCode.M,   "地图" },
        { KeyCode.U,   "创造模式" },
        { KeyCode.I,   "记分板" },
        { KeyCode.F,   "激活物品（镭射开关走这条）" },
    };

    // 初始化

    /// <summary>
    /// 内置登记项的 Id 白名单。重建注册表时只动这些，外部 DLL 的登记项一律保留。
    /// "尸体速清一键清除" 已从内置表摘除（v2.13.4，改由 CorpseCleanup 自己注册 corpse.clean），
    /// 仍列在这里是为了把旧版本留在 All 里的那条残留清掉。
    /// </summary>
    private static readonly string[] BuiltinIds =
    {
        "控制中心面板", "镭射指示器", "小地图显示切换", "尸体速清一键清除",
    };

    /// <summary>只移除内置登记项，外部 RegisterExternal 进来的条目原样保留。</summary>
    private static void RemoveBuiltins()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            for (int j = 0; j < BuiltinIds.Length; j++)
            {
                if (All[i].Id != BuiltinIds[j]) continue;
                All.RemoveAt(i);
                break;
            }
        }
    }

    /// <summary>构建注册表。必须在 HubCfg.Load() 之后调用。</summary>
    public static void Init()
    {
        // v2.13.4 修（用户报「改键后清尸热键失效」的根因）：
        // 功能 DLL 可能在 Hub.Init 之前就 RegisterExternal（先后取决于 MODS 目录加载顺序），
        // 这里原来是无条件 All.Clear()，会把先注册的项连同 Trigger 回调一起抹掉。
        // 后果特别隐蔽：CorpseCleanup 注册成功后立刻置 HubDrivesKey=true 停止自己判键，
        // 登记项又被 Hub 清掉 ⇒ 两边都不判键 = 热键永久失效，2_hub_hotkeys.xml 里也不会出现该条目。
        // 修法：只重建内置项，外部登记项保留；Init 重复调用也不会让内置项翻倍。
        RemoveBuiltins();

        // ① 控制中心面板 —— Hub 自身，可改
        All.Add(new HotkeyBinding
        {
            Id = "控制中心面板",
            Name = "控制中心面板",
            Default = "K",
            Owner = "Hub 自身",
            Editable = true,
            Read = delegate { return HubCfg.PanelKey; },
            Write = delegate(string v)
            {
                HubCfg.PanelKey = v;
                HubCfg.Save();
                _panelRaw = null;          // 强制下一次 PanelDown() 重解析
            }
        });

        // ③ 尸体速清 —— **v2.13.4 起不再内置**
        //
        // 原来这里有一条内置项（id=「尸体速清一键清除」），而 2_CorpseCleanup.dll 自己又会
        // RegisterExternal("corpse.clean", …, Trigger=DoClear) 登记同一个功能，于是面板上出现
        // 两个同名条目：内置那条只能改键、不参与 PollAll 轮询（Trigger 为 null），外部那条才真驱动清除。
        // 日志实证用户改的正是内置中文 id 那条，所以「改了键但不生效」在两条都在时也成立。
        // 现在只保留带回调的 corpse.clean 一条，改键与触发同源。

        // ④ 镭射指示器 —— 游戏物品激活键，只读
        All.Add(new HotkeyBinding
        {
            Id = "镭射指示器",
            Name = "镭射指示器开关",
            Default = "F",
            Owner = "游戏引擎",
            Editable = false,
            Note = "配件 onSelfItemActivate 触发，属游戏「激活物品」键，本模组不可改",
            Read = delegate { return "F（游戏激活物品键）"; },
            Write = null
        });

        // ⑤ 小地图显示切换 —— 2_AlwaysMiniMap.dll，只读
        All.Add(new HotkeyBinding
        {
            Id = "小地图显示切换",
            Name = "小地图显示切换",
            Default = "未设置",
            Owner = "2_AlwaysMiniMap.dll",
            Editable = false,
            Note = "改 2_minimap.xml 的 ToggleKey 后重启生效；面板内「小地图」开关可即时代替",
            Read = delegate { return ReadMiniMapToggleKey(); },
            Write = null
        });

        _panelRaw = null;

        // 2_Hub.cfg 的 [热键] 节里若写过尸体清除键（HubCfg.CorpseKeyOverride 非 null），
        // 以它为准同步给 CorpseCleanup —— 本节是权威来源，旧 cfg 没有该节时它就是 null，
        // 什么也不做，行为与 v1.8.1 一致。
        if (!string.IsNullOrEmpty(HubCfg.CorpseKeyOverride))
        {
            string cur = null;
            try { cur = CorpseCfg.ClearKey; } catch { }
            if (!string.Equals(cur, HubCfg.CorpseKeyOverride, StringComparison.OrdinalIgnoreCase))
            {
                XinLog.Info(" 2_Hub.cfg [热键] 节指定尸体清除键 = " + HubCfg.CorpseKeyOverride
                        + "（2_CorpseCleanup.cfg 里是 " + (cur == null ? "(读不到)" : cur) + "），以 2_Hub.cfg 为准同步");
                ApplyCorpseKey(HubCfg.CorpseKeyOverride);
            }
        }

        // v2.10.0：最后读 2_hub_hotkeys.xml —— 它优先于上面所有 cfg 默认值。
        LoadOverrides();
        XinLog.Info(" 热键注册表就绪：登记 " + All.Count + " 条，其中带触发回调 "
                + TriggerCount + " 条，覆盖文件 " + (_overrides.Count > 0 ? _overrides.Count + " 条" : "未创建"));
    }

    /// <summary>外部登记项上限（防异常膨胀；超限直接拒绝并告警）。</summary>
    public const int MaxExternalItems = 64;

    /// <summary>登记/重置的互斥锁：并发或快速重复登记时不得把同一 id 叠加进表。</summary>
    private static readonly object _gate = new object();

    /// <summary>
    /// 清空全部**外部**登记项（热重载 / 换世界后调用，避免状态残留）。
    /// 内置项原样保留 —— 内置项由 Init() 负责重建。
    /// </summary>
    public static void ResetExternal()
    {
        lock (_gate)
        {
            int n = 0;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (!IsExternal(All[i])) continue;
                All.RemoveAt(i);
                n++;
            }
            if (n > 0) XinLog.Info(" 外部热键登记已重置（清掉 " + n + " 条，防止状态残留）");
        }
    }

    /// <summary>这条登记项是不是外部 DLL 登记进来的（内置项有固定的 Owner 标签）。</summary>
    private static bool IsExternal(HotkeyBinding _b)
    {
        if (_b == null) return false;
        return _b.Id != null
            && _b.Id.IndexOf("corpse.clean", StringComparison.OrdinalIgnoreCase) >= 0
            || (_b.Owner != null && _b.Owner.IndexOf("Hub 自身", StringComparison.Ordinal) < 0
                && _b.Owner.IndexOf("游戏引擎", StringComparison.Ordinal) < 0
                && _b.Owner.IndexOf("AlwaysMiniMap", StringComparison.Ordinal) < 0);
    }

    // v2.10.0 外部注册 / 总控轮询

    /// <summary>
    /// 外部 DLL 注册一条可改热键 + 触发回调。
    /// 回调由 PollAll() 每帧驱动，功能 DLL 不要再自己写 Input.GetKeyDown。
    /// 键位默认值来自 defaultKey；用户在面板里改过的值存 Config\2_hub_hotkeys.xml。
    /// 返回 true = 登记成功（含「id 已存在 → 就地更新回调」的幂等情形）；false = 参数非法。
    /// </summary>
    public static bool RegisterExternal(string id, string name, string defaultKey, string owner,
                                        Action trigger, Func<bool> isEnabled)
    {
        if (string.IsNullOrEmpty(id)) return false;
        // v2.3.25：登记项上限（防异常膨胀：循环注册 / 热重载风暴）。
        // 重复 id 走下面的幂等更新分支，不受此限（那是"已登记"，不是新增）。
        if (All.Count >= MaxExternalItems)
        {
            XinLog.Warn(" 外部热键登记被拒绝（已达上限 " + MaxExternalItems + " 条）：id=" + id);
            return false;
        }
        HotkeyBinding old = Find(id);
        if (old != null)
        {
            // v2.13.4：重复注册改成「幂等更新回调」，而不是丢弃。
            // 原实现直接 return false，功能侧看到 false 就不知道该不该交出判键权：
            // 交出去 = Hub 里那条可能是旧的死回调；不交 = 两边都不判。就地更新最稳。
            old.Trigger = trigger;
            old.Enabled = isEnabled;
            if (!string.IsNullOrEmpty(defaultKey)) old.Default = defaultKey;
            if (!string.IsNullOrEmpty(name)) old.Name = name;
            XinLog.Info(" 外部热键重复注册，已就地更新回调：" + old.Name + "（" + old.Id + "，归属 " + owner + "）");
            return true;
        }
        All.Add(new HotkeyBinding
        {
            Id = id,
            Name = string.IsNullOrEmpty(name) ? id : name,
            Default = defaultKey,
            Owner = owner,
            Editable = true,
            Trigger = trigger,
            Enabled = isEnabled,
            Read = delegate { return defaultKey; },
            Write = null          // 外部项的键位只走 2_hub_hotkeys.xml，不写回功能自己的 cfg
        });
        // v2.13.4：注册时若覆盖表已加载且没有该 id，先落一份默认值。
        // 好处有两点：① 2_hub_hotkeys.xml 从首次启动起就完整列出外部项，不会「有功能没条目」；
        // ② 之后读键位一律走 _overrides 这一条路径，不再依赖 Read 那个注册时快照，避免漂移。
        if (_overrideLoaded && !_overrides.ContainsKey(id) && !string.IsNullOrEmpty(defaultKey))
            _overrides[id] = defaultKey;
        XinLog.Info(" 外部热键已注册：" + (string.IsNullOrEmpty(name) ? id : name)
                + "（默认 " + defaultKey + "，归属 " + owner + "）");
        return true;
    }

    /// <summary>注销一条外部热键（功能被禁用时用；不会动内置项）。</summary>
    public static void UnregisterExternal(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i].Id != id) continue;
            All.RemoveAt(i);
            _overrides.Remove(id);
            XinLog.Info(" 外部热键已注销：" + id);
            return;
        }
    }

    /// <summary>
    /// 屏幕是否已被某个原生 XUi 界面占用（商人对话 / 工作台 / 背包 / 容器 / 角色面板 / 制作…）。
    /// **统一互斥判据**：凡是"要不要再开一个界面"的入口，一律只调这一个方法，
    /// 不要再各自拼 IsWindowOpen 条件（v2.4.1 集中化）。
    ///
    /// 为什么不用 <c>IsWindowOpen("windowTrader")</c> 这种逐 id 判断：
    ///   UL 把大量窗口重命名/替换（`ULM_CraftingListInfo`、`ulmHeaderWorkstation`…），
    ///   列 id 必然漏，且 V2.x 的窗口 id 会随版本变。
    /// 为什么 <c>IsCursorWindowOpen()</c> 是正确口径（反编译实证）：
    ///   `GUIWindowManager.OnGUI()` 每帧按 `isShowing &amp;&amp; alwaysUsesMouseCursor` 重算它，
    ///   而 `alwaysUsesMouseCursor` 就是 windows.xml 的 `cursor_area="true"`
    ///   （`windowTrader` / `windowBackpack` / `windowLooting` / 工作台制作列表 / 角色面板 全部是 true）；
    ///   常驻 HUD（小地图、状态条）不写 cursor_area ⇒ 天然不会被当成"界面"，不会把 K 焊死。
    /// 另外两条兜底：
    ///   ① 模态窗（设置、确认框）本来就不该被盖住；
    ///   ② `vp_Utility.LockCursor == false` 说明光标已被某个界面接管，覆盖
    ///      `alwaysUsesMouseCursor=false` 的自绘/第三方窗口。
    ///
    /// 调用前提：控制中心面板**尚未打开**（面板自己会释放光标，开着时本方法恒为 true）。
    /// 拿不到 UI 时返回 false —— 宁可多开一次（还有 Patch_XUi_Input 等闸兜底），也不要静默失效。
    /// </summary>
    public static bool GuiBusy()
    {
        try
        {
            LocalPlayerUI ui = LocalPlayerUI.primaryUI;
            if (ui == null) return false;
            GUIWindowManager wm = ui.windowManager;
            if (wm == null) return false;
            if (wm.IsModalWindowOpen()) return true;
            if (wm.IsCursorWindowOpen()) return true;
            if (!vp_Utility.LockCursor) return true;
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// 是否有输入态正在吃键盘（聊天 / 控制台 / 模态窗 / 输入锁）。
    /// 拿不到 UI 时返回 false —— 宁可多触发一次，也不要静默失效。
    /// 分工：本方法管**键盘输入态**（聊天框/控制台/输入锁），<see cref="GuiBusy"/> 管**屏幕界面占用**；
    /// 打开面板要两者都过，功能热键只过本方法（在背包里仍允许清尸等）。
    /// </summary>
    public static bool InputBlocked()
    {
        try
        {
            LocalPlayerUI ui = LocalPlayerUI.primaryUI;
            if (ui == null) return false;
            GUIWindowManager wm = ui.windowManager;
            if (wm == null) return false;
            if (wm.IsInputLocked) return true;
            if (wm.IsWindowOpen("chat")) return true;
            if (wm.IsWindowOpen("console")) return true;
            if (wm.IsModalWindowOpen()) return true;
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// 总控轮询：每帧调一次（挂 Patch_Hub_PlayerUpdate.Postfix）。
    /// 只驱动带 Trigger 的登记项；面板/小地图/尸体等内置项仍走各自既有路径。
    /// </summary>
    public static void PollAll()
    {
        if (Listening) return;
        if (All.Count == 0) return;
        // v2.13.4：面板打开期间不吃任何功能热键。
        // 面板是 IMGUI 自绘、不经过 GUIWindowManager，InputBlocked() 看不见它，
        // 不在这里单独拦一道就会出现「在面板上点按钮，手一抖同时触发清尸/倾倒」。
        if (HubCfg.ShowPanel) return;
        // v2.8.3：热键总开关 —— 关掉后本模组全部业务热键停摆，只保留面板热键。
        // 面板热键不在 PollAll 里（它走 Hub.cs 的 Patch_Hub_PlayerUpdate 本体分支），所以这里早退不影响开关面板。
        if (!HubCfg.BusinessKeys) return;
        if (InputBlocked()) return;
        if (GameManager.Instance == null || GameManager.Instance.World == null) return;
        if (GameManager.Instance.World.GetPrimaryPlayer() == null) return;

        for (int i = 0; i < All.Count; i++)
        {
            HotkeyBinding b = All[i];
            if (b.Trigger == null) continue;
            // 功能被 Hub 关掉 ⇒ 立即停止监听（不等功能内部自己拦）
            if (b.Enabled != null)
            {
                bool on;
                try { on = b.Enabled(); }
                catch (Exception e) { XinLog.Err(" 热键「" + b.Name + "」启用状态查询异常: " + e.Message); on = false; }
                if (!on) continue;
            }
            string raw = SafeRead(b);
            if (string.IsNullOrEmpty(raw)) continue;
            if (!b.Down(raw)) continue;
            LastFireAt = UnityEngine.Time.unscaledTime;
            try { b.Trigger(); }
            catch (Exception e) { XinLog.Err(" 热键「" + b.Name + "」回调异常: " + e.Message); }
        }
    }

    // 2_hub_hotkeys.xml 持久化

    private static string OverridePath()
    {
        if (_overridePath != null) return _overridePath;
        try { _overridePath = System.IO.Path.Combine(HubCfg.ModPath, "Config", "2_hub_hotkeys.xml"); }
        catch (Exception) { _overridePath = null; }
        return _overridePath;
    }

    /// <summary>从 Config\2_hub_hotkeys.xml 读键位覆盖。Init() 末尾自动调。</summary>
    public static void LoadOverrides()
    {
        _overrides.Clear();
        _overrideLoaded = true;
        string p = OverridePath();
        if (p == null || !System.IO.File.Exists(p)) return;
        try
        {
            string text = System.IO.File.ReadAllText(p);
            int i = 0;
            while (true)
            {
                int a = text.IndexOf("<key ", i, StringComparison.OrdinalIgnoreCase);
                if (a < 0) break;
                int b = text.IndexOf('>', a);
                if (b < 0) break;
                string tag = text.Substring(a, b - a);
                i = b + 1;
                string id = XmlAttr(tag, "id");
                string combo = XmlAttr(tag, "combo");
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(combo)) _overrides[id] = combo;
            }
            if (_overrides.Count > 0) XinLog.Info(" 已加载热键覆盖 " + _overrides.Count + " 条 ← " + p);
        }
        catch (Exception e) { XinLog.Err(" 读 2_hub_hotkeys.xml 失败: " + e.Message); }

        MigrateLegacyOverrides();
    }

    /// <summary>
    /// v2.13.4：旧版本把「尸体速清」同时登记成内置项（id=中文）与外部项（id=corpse.clean），
    /// 用户在面板上改的可能是中文 id 那条。把它的值搬到 corpse.clean 再删旧 id，
    /// 否则升级后 corpse.clean 会回落到默认键，用户以为自己改的键「又失效了」。
    /// 迁移不依赖 All 当前内容——CorpseCleanup 晚于 Hub 注册时同样成立。
    /// </summary>
    private static void MigrateLegacyOverrides()
    {
        string legacy;
        if (!_overrides.TryGetValue("尸体速清一键清除", out legacy)) return;
        if (!_overrides.ContainsKey("corpse.clean")) _overrides["corpse.clean"] = legacy;
        _overrides.Remove("尸体速清一键清除");
        XinLog.Info(" 热键覆盖已迁移：尸体速清一键清除 → corpse.clean（" + legacy + "）");
    }

    /// <summary>把当前所有可改热键写回 Config\2_hub_hotkeys.xml（改键后自动调）。</summary>
    public static void SaveOverrides()
    {
        string p = OverridePath();
        if (p == null) return;
        try
        {
            string dir = System.IO.Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                System.IO.Directory.CreateDirectory(dir);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<!-- 整合模组 · 热键统一注册表。改键请看 Hub 控制中心面板，不要手改本文件后指望立即生效。");
            sb.AppendLine("     combo 写法：K / LeftAlt+D / LeftControl+F9。 -->");
            sb.AppendLine("<HubHotkeys>");
            for (int i = 0; i < All.Count; i++)
            {
                HotkeyBinding b = All[i];
                if (!b.Editable) continue;
                string v = SafeRead(b);
                if (string.IsNullOrEmpty(v)) continue;
                sb.AppendLine("  <key id=\"" + XmlEsc(b.Id) + "\" name=\"" + XmlEsc(b.Name)
                              + "\" combo=\"" + XmlEsc(v) + "\" />");
            }
            sb.AppendLine("</HubHotkeys>");
            System.IO.File.WriteAllText(p, sb.ToString(), new System.Text.UTF8Encoding(false));
        }
        catch (Exception e) { XinLog.Err(" 写 2_hub_hotkeys.xml 失败: " + e.Message); }
    }

    private static string XmlAttr(string tag, string name)
    {
        int a = tag.IndexOf(name + "=\"", StringComparison.OrdinalIgnoreCase);
        if (a < 0) return null;
        a += name.Length + 2;
        int b = tag.IndexOf('"', a);
        if (b < 0) return null;
        return tag.Substring(a, b - a);
    }

    private static string XmlEsc(string s)
    {
        if (s == null) return "";
        return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }

    public static HotkeyBinding Find(string id)
    {
        if (id == null) return null;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Id == id) return All[i];
        }
        return null;
    }

    /// <summary>写入有效键位覆盖；用于外部项恢复默认及面板统一改键。</summary>
    public static void SetOverride(string id, string combo)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(combo)) return;
        if (!_overrideLoaded) LoadOverrides();
        _overrides[id] = combo;
    }

    /// <summary>安全读当前键位（反射/外部调用炸了不影响面板）。</summary>
    public static string SafeRead(HotkeyBinding b)
    {
        if (b == null) return null;
        // 兜底：外部 DLL 的注册发生在 Hub Init 之后，若此时 overrides 还没读过，
        // 这里补一次，避免「改过键但功能 DLL 后注册 → 读到默认键」的错位。
        if (!_overrideLoaded) LoadOverrides();
        string ov;
        if (_overrides.TryGetValue(b.Id, out ov)) return ov;   // 2_hub_hotkeys.xml 优先
        if (b.Read == null) return null;
        try { return b.Read(); }
        catch { return null; }
    }

    // 键位格式化 / 解析

    /// <summary>把「修饰键状态 + 主键」拼成配置写法，如 LeftAlt+K。</summary>
    public static string Format(bool alt, bool ctrl, bool shift, KeyCode main)
    {
        string s = "";
        if (alt) s += "LeftAlt+";
        if (ctrl) s += "LeftControl+";
        if (shift) s += "LeftShift+";
        return s + main.ToString();
    }

    /// <summary>解析配置写法。失败返回 false（main = KeyCode.None）。</summary>
    public static bool TryParse(string combo, out bool alt, out bool ctrl, out bool shift, out KeyCode main)
    {
        alt = false; ctrl = false; shift = false; main = KeyCode.None;
        if (string.IsNullOrEmpty(combo)) return false;
        string[] parts = combo.Split('+');
        if (parts.Length == 0) return false;
        for (int i = 0; i < parts.Length; i++)
        {
            string t = parts[i].Trim();
            if (t.Length == 0) return false;
            if (i == parts.Length - 1)
            {
                if (!TryParseKeyName(t, out main)) return false;
            }
            else
            {
                string m = t.ToLowerInvariant();
                if (m == "alt" || m == "leftalt" || m == "rightalt") alt = true;
                else if (m == "ctrl" || m == "control" || m == "leftctrl" || m == "rightctrl"
                         || m == "leftcontrol" || m == "rightcontrol") ctrl = true;
                else if (m == "shift" || m == "leftshift" || m == "rightshift") shift = true;
                else return false;
            }
        }
        return main != KeyCode.None;
    }

    private static bool TryParseKeyName(string name, out KeyCode key)
    {
        key = KeyCode.None;
        try
        {
            key = (KeyCode)Enum.Parse(typeof(KeyCode), name, true);
        }
        catch (Exception)
        {
            return false;
        }
        return key != KeyCode.None;
    }

    // 冲突检测

    /// <summary>
    /// 检查 combo 能不能用。返回 null = 可用；否则返回中文冲突说明。
    /// selfId：正在改的那一项，检查时跳过它自己。
    /// </summary>
    public static string CheckConflict(string combo, string selfId)
    {
        bool alt, ctrl, shift;
        KeyCode main;
        if (!TryParse(combo, out alt, out ctrl, out shift, out main))
            return "键位写法无法识别（应形如 LeftAlt+K / LeftControl+F9）";

        string norm = HotkeyScanner.Normalize(combo);
        if (norm == null) return "键位写法无法识别";

        // ① 与其它可改热键重复
        for (int i = 0; i < All.Count; i++)
        {
            HotkeyBinding b = All[i];
            if (b.Id == selfId) continue;
            if (!b.Editable) continue;
            string cur = SafeRead(b);
            if (string.IsNullOrEmpty(cur)) continue;
            if (HotkeyScanner.Normalize(cur) == norm)
                return "与「" + b.Name + "」（" + cur + "）重复";
        }

        // ② 与游戏默认键冲突：只在「没有 Alt 修饰」时算冲突。
        //    原因：Alt 独占开关（HubCfg.AltExclusive）会在按住 Alt 期间把游戏输入全断，
        //    带 Alt 的组合键天然不会漏到游戏里；Ctrl/Shift 没有这层保护，会同时触发游戏动作。
        if (!alt && GameDefaults.ContainsKey(main))
            return "与游戏默认键 " + main + "（" + GameDefaults[main] + "）冲突，建议加 Alt 修饰，如 LeftAlt+" + main;

        return null;
    }

    // 改键监听

    /// <summary>进入监听状态。返回 false 表示该项不支持改键。</summary>
    public static bool BeginListen(HotkeyBinding b)
    {
        if (b == null || !b.Editable) return false;
        Listening = true;
        ListeningId = b.Id;
        ListenHint = "监听中… 请按下新的组合键（ESC 取消）";
        _listenStart = Time.realtimeSinceStartup;
        MainKeyPool();      // 预热主键表，避免第一次按键时现算
        XinLog.Info(" 进入热键监听：等待为「" + b.Name + "」录入新键位（当前 " + SafeRead(b) + "）");
        return true;
    }

    public static void CancelListen()
    {
        if (!Listening) return;
        Listening = false;
        ListeningId = null;
        ListenHint = null;
    }

    /// <summary>
    /// 监听期间每帧调用一次（放在 HubRenderer.Update 里）。
    /// 返回 true = 这一帧的键盘输入已被改键监听消费，调用方不要再处理 ESC 等。
    /// </summary>
    public static bool Tick()
    {
        if (!Listening) return false;

        // 防抖：进入监听那一下的 MouseDown / 按键不算数（否则点「改键」按钮可能
        // 直接被同一次鼠标事件或残留的修饰键状态污染）
        if (Time.realtimeSinceStartup - _listenStart < 0.15f) return true;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelListen();
            XinLog.Info(" 热键改键已取消（ESC）");
            return true;
        }

        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        KeyCode[] pool = MainKeyPool();
        for (int i = 0; i < pool.Length; i++)
        {
            if (!Input.GetKeyDown(pool[i])) continue;

            string combo = Format(alt, ctrl, shift, pool[i]);
            string conflict = CheckConflict(combo, ListeningId);
            if (conflict != null)
            {
                ListenHint = "✗ " + conflict + "　（未保存，原键位不变；ESC 取消）";
                XinLog.Info(" 热键冲突已拒绝：" + combo + " —— " + conflict);
                return true;
            }

            HotkeyBinding b = Find(ListeningId);
            string old = SafeRead(b);
            CancelListen();
            if (b == null) return true;
            try
            {
                if (b.Write != null) b.Write(combo);
                _overrides[b.Id] = combo;      // v2.10.0：2_hub_hotkeys.xml 是权威存储
                SaveOverrides();
            }
            catch (Exception e)
            {
                XinLog.Err(" 写入新热键失败: " + e.Message);
                return true;
            }
            XinLog.Info(" 热键已修改：" + b.Name + " " + (old == null ? "(未设置)" : old)
                    + " → " + combo + "（已写入配置，立即生效）");
            return true;
        }

        return true;
    }

    // 可捕获主键表

    private static KeyCode[] _mainPool;

    private static KeyCode[] MainKeyPool()
    {
        if (_mainPool != null) return _mainPool;
        List<KeyCode> list = new List<KeyCode>(160);
        KeyCode[] all;
        try { all = (KeyCode[])Enum.GetValues(typeof(KeyCode)); }
        catch (Exception) { all = new KeyCode[0]; }
        for (int i = 0; i < all.Length; i++)
        {
            if (IsCapturable(all[i])) list.Add(all[i]);
        }
        _mainPool = list.ToArray();
        return _mainPool;
    }

    /// <summary>某个 KeyCode 能不能当热键主键。</summary>
    public static bool IsCapturable(KeyCode k)
    {
        if (k == KeyCode.None) return false;
        if (k < KeyCode.Backspace) return false;                   // 枚举头部空洞
        if (IsModifier(k)) return false;                           // 修饰键只做前缀，不做主键
        if (k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6) return false;  // 鼠标键
        if (k >= KeyCode.JoystickButton0) return false;            // 手柄段整段排除
        if (k == KeyCode.Escape) return false;                     // ESC 保留给「取消」
        if (k == KeyCode.Tab) return false;                        // Tab 会切窗口焦点 + 是游戏背包键
        return true;
    }

    public static bool IsModifier(KeyCode k)
    {
        return k == KeyCode.LeftShift || k == KeyCode.RightShift
            || k == KeyCode.LeftControl || k == KeyCode.RightControl
            || k == KeyCode.LeftAlt || k == KeyCode.RightAlt
            || k == KeyCode.LeftCommand || k == KeyCode.RightCommand
            || k == KeyCode.LeftWindows || k == KeyCode.RightWindows;
    }

    // 面板热键（严格匹配）

    /// <summary>
    /// 面板热键是否这一帧被按下。
    /// 与 v1.8.1 的内联实现相比修了两处：
    ///  ① 字符串解析做了缓存（只在 HubCfg.PanelKey 变化时重解析）——原来每帧 split；
    ///  ② 修饰键改成**严格相等**——原来配成单键 K 时按 Alt+K 也会触发。
    /// </summary>
    public static bool PanelDown()
    {
        string raw = HubCfg.PanelKey;
        if (_panelRaw != raw)
        {
            _panelRaw = raw;
            bool alt, ctrl, shift;
            KeyCode main;
            if (!TryParse(raw, out alt, out ctrl, out shift, out main))
            {
                _panelAlt = false; _panelCtrl = false; _panelShift = false;
                _panelMain = KeyCode.None;
                XinLog.Err(" 面板热键写法无法识别：" + (raw == null ? "(空)" : raw)
                          + "（应形如 LeftAlt+K），本次运行面板热键不可用");
            }
            else
            {
                _panelAlt = alt; _panelCtrl = ctrl; _panelShift = shift; _panelMain = main;
            }
        }

        if (_panelMain == KeyCode.None) return false;
        if (!Input.GetKeyDown(_panelMain)) return false;

        bool a = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool c = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool s = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        return a == _panelAlt && c == _panelCtrl && s == _panelShift;
    }

    // 外部 DLL 热键桥

    /// <summary>
    /// 把新的尸体清除键写进 CorpseCleanup 并让它立刻生效。
    /// CorpseCleanup.OnPlayerUpdate()（CorpseCleanup.cs:339）里是
    /// `if (!keyParsed) ParseClearKey();` —— 一辈子只解析一次，
    /// 所以光改 CorpseCfg.ClearKey 不会生效，必须反射调私有 ParseClearKey()。
    /// 返回 false = 找不到方法（对方版本变了），此时只能重启生效。
    /// </summary>
    private static bool ApplyCorpseKey(string combo)
    {
        try
        {
            CorpseCfg.ClearKey = combo;
            CorpseCfg.Save();      // 写 2_CorpseCleanup.cfg 的「清除热键=」
            HubCfg.Save();         // 同步 2_Hub.cfg [热键] 节里的那一条镜像（v1.9.0）
            MethodInfo mi = typeof(CorpseCleanup).GetMethod(
                "ParseClearKey", BindingFlags.NonPublic | BindingFlags.Static);
            if (mi == null) return false;
            mi.Invoke(null, null);
            return true;
        }
        catch (Exception e)
        {
            XinLog.Err(" 应用尸体清除热键失败: " + e.Message);
            return false;
        }
    }

    /// <summary>
    /// 读 2_minimap.xml 的 ToggleKey（AlwaysMiniMap 自带切换键，出厂为空）。
    /// 带 5 秒 TTL 缓存 —— 面板每帧都会读这一项，不能每帧开文件。
    /// </summary>
    private static string ReadMiniMapToggleKey()
    {
        float now = Time.realtimeSinceStartup;
        if (_miniMapKeyCached != null && now - _miniMapKeyAt < 5f) return _miniMapKeyCached;
        _miniMapKeyAt = now;
        _miniMapKeyCached = ReadMiniMapToggleKeyRaw();
        return _miniMapKeyCached;
    }

    private static string _miniMapKeyCached;
    private static float _miniMapKeyAt = -1000f;

    private static string ReadMiniMapToggleKeyRaw()
    {
        try
        {
            string p = System.IO.Path.Combine(HubCfg.ModPath, "2_minimap.xml");
            if (!System.IO.File.Exists(p)) return "未设置";
            string text = System.IO.File.ReadAllText(p);
            const string open = "<ToggleKey>";
            const string close = "</ToggleKey>";
            int a = text.IndexOf(open, StringComparison.OrdinalIgnoreCase);
            if (a < 0) return "未设置";
            a += open.Length;
            int b = text.IndexOf(close, a, StringComparison.OrdinalIgnoreCase);
            if (b < 0) return "未设置";
            string v = text.Substring(a, b - a).Trim();
            return v.Length == 0 ? "未设置" : v;
        }
        catch (Exception)
        {
            return "未设置";
        }
    }
}
