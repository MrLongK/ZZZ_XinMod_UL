using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 指南针操作窗口（IMGUI 自绘，v1.3.0 改造）。
    ///
    /// 交互流程（按需求）：
    ///   1) 点矿种按钮 → 后台分帧搜索 → 结束后列出**全部**坐标（按距离排序）；
    ///   2) 列表默认只展示，点某行的「指引」才开始指向那个坐标；
    ///   3) 点「收藏」把坐标放进收藏夹（落盘，下次进同一世界直接可用）；
    ///      收藏夹里点「指引」同样开始指向，点「移除」删掉。
    ///
    /// 打开期间按项目铁律 9 三件事全做：光标弹出 / 视角不转 / 人物不移动。
    /// </summary>
    public class CompassGui : MonoBehaviour
    {

        // v1.4.0（2026-11-15）：宿主铁律「屏幕正中央的弹窗式 GUI 统一按 1280×720 基准尺寸」。
        // 旧值 800×580 与 Hub（原 1120×630）、仓库标签浮层（640×470）三套口径并存，现统一到 1280×720。
        // 策略与 HubUi 同源：基准 = 1280×720 像素，屏幕装得下就原样画，装不下才用 GUI.matrix 等比缩小。
        const float WinW = 1280f;
        const float WinH = 720f;
        const float RowH = 24f;

        // 热键（v1.4.0）：开/关登记进控制中心 Hub 热键表（Config\2_hub_hotkeys.xml），面板内可任意改键；
        // 默认 LeftAlt+E。原实现（:138 / :141）硬编码 KeyCode.E，E 既开关窗口、又会被游戏本体当交互键，
        // 且改不了键 —— 按宿主铁律 1 改为 Hub 统一注册。E 不再直接开关。
        internal const string HotkeyId = "compass.toggle";
        internal const string HotkeyDefault = "LeftAlt+E";
        static bool hubDrivesHotkey;      // true = 判键权已交给 HubKeys.PollAll
        static string comboLabel = HotkeyDefault;
        static float comboReadAt = -9f;
        static MethodInfo _hubFind, _hubSafeRead;
        static MethodInfo hubRequestTab;       // v1.4.5：Hub 侧 HubApi.RequestTab(string)，只缓存命中
        static MethodInfo _regTouch, _regRelease;
        static bool _regProbed, _regOk;

        static GameObject host;
        internal static CompassGui instance;

        bool visible;
        EntityPlayerLocal player;
        bool stylesReady;
        static readonly Dictionary<int, Font> fonts = new Dictionary<int, Font>();
        GUIStyle styleBox, styleTitle, styleLabel, styleSmall, styleStatus, styleHead;

        Vector2 resultScroll = Vector2.zero;
        Vector2 favScroll = Vector2.zero;

        static int suppressFrame = -1;

        // ── 配色：与「控制中心」Hub 面板同一套取值 ──────────────────────
        // 基准来源：Source\控制中心\HubUi.cs 第 36~55 行的颜色常量（不是估的，是抄的）。
        // 以后 Hub 调色，这里同步改这几行即可。
        static readonly Color ColPanel = new Color(0.031f, 0.040f, 0.052f, 0.94f);   // HubUi.BgPanel（逐位同值，不再自调不透明度）
        static readonly Color ColCard = new Color(0.094f, 0.113f, 0.141f, 0.98f);    // HubUi.BgCard
        static readonly Color ColRow = new Color(0.106f, 0.125f, 0.153f, 1f);         // HubUi.BgRow
        static readonly Color ColLine = new Color(0.145f, 0.168f, 0.196f, 1f);        // HubUi.Line
        static readonly Color ColText = new Color(0.902f, 0.929f, 0.953f, 1f);        // HubUi.Text
        static readonly Color ColTextDim = new Color(0.545f, 0.596f, 0.659f, 1f);     // HubUi.TextDim
        static readonly Color ColTextFaint = new Color(0.400f, 0.447f, 0.502f, 1f);   // HubUi.TextFaint
        static readonly Color ColAccent = new Color(0.247f, 0.714f, 0.910f, 1f);      // HubUi.Accent
        static readonly Color ColAccentSoft = new Color(0.247f, 0.714f, 0.910f, 0.16f);

        static Texture2D whiteTex;

        static Texture2D WhiteTex
        {
            get
            {
                if (whiteTex == null)
                {
                    whiteTex = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                    whiteTex.SetPixel(0, 0, Color.white);
                    whiteTex.Apply();
                    whiteTex.hideFlags = HideFlags.HideAndDontSave;
                }
                return whiteTex;
            }
        }

        static void FillRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, WhiteTex, ScaleMode.StretchToFill, false);
            GUI.color = old;
        }

        // ── v1.4.2：真像素九宫格圆角 ───────────────────────────────────────
        // 范式与 Source\控制中心\HubUi.cs:761-791 / :797-814 同源：四角保持纹理原始像素尺寸，
        // 边与心才被拉伸；旧 RoundButton 用 GUI.DrawTexture 把整幅 r=6 纹理拉满矩形，圆角随尺寸变椭圆。
        // 档位与 HubUi 一致：4 / 8 / 13 / 18（纹理边长 2*radius+4，border = radius+1，中段留 2px 拉伸余量）。
        static readonly int[] RoundStops = { 4, 8, 13, 18 };
        static readonly Dictionary<int, GUIStyle> roundStyles = new Dictionary<int, GUIStyle>();

        /// <summary>半径夹紧：九宫格要求 2*radius+2 ≤ min(w,h)，0 表示放不下任何圆角（调用方退回方角）。</summary>
        static int ClampRadius(Rect r, int radius)
        {
            if (r.width <= 0f || r.height <= 0f) return 0;
            int cap = Mathf.FloorToInt((Mathf.Min(r.width, r.height) - 2f) * 0.5f);
            return Mathf.Clamp(radius, 0, Mathf.Max(0, cap));
        }

        /// <summary>夹紧后取「≤ effectiveRadius 的最大可用档」，并保证 border 双边不超过矩形。</summary>
        static GUIStyle RoundStyleFor(Rect r, int effectiveRadius)
        {
            float dim = Mathf.Min(r.width, r.height);
            int pick = 4;
            for (int i = 0; i < RoundStops.Length; i++)
            {
                int stop = RoundStops[i];
                if (stop > effectiveRadius || (float)(stop * 2 + 4) > dim) break;   // v1.4.3：纹理边 2r+4，取档校验同步放宽 2px；档位单调递增，可提前退出
                pick = stop;
            }
            GUIStyle st;
            if (roundStyles.TryGetValue(pick, out st) && st != null && st.normal.background != null) return st;
            Texture2D tex = RoundTex(pick);
            st = new GUIStyle();
            st.normal.background = tex;
            st.hover.background = tex;
            st.active.background = tex;
            st.focused.background = tex;
            st.border = new RectOffset(pick + 1, pick + 1, pick + 1, pick + 1);
            st.margin = new RectOffset(0, 0, 0, 0);
            st.padding = new RectOffset(0, 0, 0, 0);
            roundStyles[pick] = st;
            return st;
        }

        /// <summary>圆角纯色矩形（九宫格）。夹紧到 0 时退回方角 FillRect。</summary>
        static void RoundRect(Rect r, int radius, Color c)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            int er = ClampRadius(r, radius);
            GUIStyle st = (er <= 0) ? null : RoundStyleFor(r, er);
            if (st == null)
            {
                FillRect(r, c);
                return;
            }
            Color old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none, st);
            GUI.color = old;
        }

        /// <summary>圆角描边：外层画边框色（九宫格，半径 radius），内缩 w 再画填充色（同心，半径 radius-w）。</summary>
        /// <summary>直条 DrawBorder 画在圆角底上会在四角留下直角缺口，凡圆角底上的描边一律走这里。</summary>
        static void RoundBox(Rect r, int radius, Color fill, Color border, float w)
        {
            int bw = Mathf.Max(0, Mathf.RoundToInt(w));
            if (bw <= 0 || border.a <= 0f)
            {
                RoundRect(r, radius, fill);
                return;
            }
            int outer = ClampRadius(r, radius);
            RoundRect(r, outer, border);
            if (fill.a > 0f)
            {
                Rect inner = new Rect(r.x + bw, r.y + bw, r.width - bw * 2f, r.height - bw * 2f);
                RoundRect(inner, Mathf.Max(0, outer - bw), fill);
            }
        }

        internal static bool IsOpen { get { return instance != null && instance.visible; } }

        internal static void EnsureHost()
        {
            if (host != null) return;
            host = new GameObject("XinCompassGuiHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.DontSave;
            instance = host.AddComponent<CompassGui>();
            XinLog.Info(" 操作窗口宿主已创建");
        }

        internal static void Open(EntityPlayerLocal _player)
        {
            EnsureHost();
            if (instance == null) return;
            instance.player = _player;
            instance.visible = true;
            instance.resultScroll = Vector2.zero;
            instance.favScroll = Vector2.zero;
            instance.ApplyCursor();
            instance.SetInput(false);
            suppressFrame = Time.frameCount;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            XinLog.Info(" 窗口已打开（再按 " + ComboLabel() + " 或 Esc 关闭）");
        }

        internal static void Close()
        {
            if (instance != null)
            {
                instance.visible = false;
                instance.SetInput(true);
            }
            SetModal(false);      // v1.4.0：立刻解除模态登记，ESC 恢复正常语义（下一帧即可弹暂停菜单）
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>
        /// 每帧由插件入口调用。判键权归控制中心 Hub 时本方法整体退场（HubKeys.PollAll 每帧驱动 Toggle）；
        /// Hub 缺席（未装 2_Hub.dll）时退化成内置默认 LeftAlt+E 自判，功能不受影响。
        /// </summary>
        /// <summary>
        /// v1.4.5：热键命中的统一入口——反射调 Hub 侧 HubApi.RequestTab("compass")（Hub 面板打开并切到
        /// 指南针页签）。**不再回退自带搜索面板**：v1.4.4 的回退会把「Hub 入口没接上」这类缺陷
        /// 藏起来（热键照样弹出旧全屏窗，看上去一切正常），现在找不到或调用失败只记错误日志。
        /// 世界内指针 HUD 不经过这里，行为不变。
        /// </summary>
        static void ToggleFromHotkey()
        {
            RequestHubCompassTab();
        }

        static bool RequestHubCompassTab()
        {
            try
            {
                MethodInfo req = FindHubRequestTab();
                if (req == null)
                {
                    XinLog.Err(" Hub entry point missing; the compass hotkey cannot open the Hub tab");
                    return false;
                }
                req.Invoke(null, new object[] { "compass" });
                XinLog.Info(" menu handed over to hub tab 'compass'");
                return true;
            }
            catch (Exception e)
            {
                XinLog.Err(" handing over to hub tab 'compass' failed: " + e.Message);
                hubRequestTab = null;
                return false;
            }
        }

        /// <summary>
        /// v1.4.5：按**简单名**找 HubApi。Hub 侧类型全名是 Hub.Api.HubApi，v1.4.4 用
        /// asm.GetType("HubApi") 是按全名查，永远查不到——这就是热键一直停在旧面板的根因。
        /// 只缓存命中，绝不缓存「没找到」：Hub 程序集由模组加载器按自己的顺序加载，
        /// 首次按热键时可能还没载入，缓存一次 miss 会毁掉整个会话。
        /// </summary>
        static MethodInfo FindHubRequestTab()
        {
            if (hubRequestTab != null) return hubRequestTab;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm == null) continue;
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    // 程序集解析不全时 ex.Types 里仍有可用的类型，继续扫而不是整段放弃。
                    types = ex.Types;
                }
                catch (Exception)
                {
                    continue;
                }
                if (types == null) continue;
                foreach (Type t in types)
                {
                    if (t == null || !t.IsClass || t.Name != "HubApi") continue;
                    MethodInfo m = t.GetMethod("RequestTab", BindingFlags.Public | BindingFlags.Static,
                        null, new Type[] { typeof(string) }, null);
                    if (m != null)
                    {
                        XinLog.Info(" hub entry point found in assembly " + asm.GetName().Name);
                        hubRequestTab = m;
                        return m;
                    }
                }
            }
            return null;
        }

        internal static void TickKey()
        {
            try
            {
                if (hubDrivesHotkey) return;
                if (Time.frameCount == suppressFrame) return;
                if (!FallbackHotkeyDown()) return;
                // v1.4.5：命中热键只走 Hub 页签，失败也不再弹旧全屏窗（回退会把缺陷藏起来）。
                RequestHubCompassTab();
            }
            catch (Exception e)
            {
                XinLog.Warn(" 按键检测异常：" + e.Message);
            }
        }

        /// <summary>Hub 缺席时的降级判键：修饰键严格相等（配成 LeftAlt+E 时单按 E 不触发）。</summary>
        static bool FallbackHotkeyDown()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!Input.GetKeyDown(KeyCode.E)) return false;
            return alt && !ctrl && !shift;
        }

        /// <summary>开/关切换（Hub 热键回调与降级路径共用这一个入口）。</summary>
        internal static void Toggle()
        {
            try
            {
                World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                if (world == null) return;
                EntityPlayerLocal p = world.GetPrimaryPlayer();
                if (p == null) return;

                if (IsOpen) { Close(); return; }                      // 面板开着 → 只关自己
                if (!IsHoldingCompass(p))
                {
                    XinLog.Info(" 手上没拿指南针（" + ComboLabel() + " 打开窗口需要手持指南针；也可用 ore gui）");
                    return;
                }
                Open(p);
            }
            catch (Exception e)
            {
                XinLog.Warn(" 开关窗口异常：" + e.Message);
            }
        }

        /// <summary>当前生效的热键写法（优先读 Hub 覆盖表，0.5 秒缓存；读不到回退默认）。</summary>
        internal static string ComboLabel()
        {
            float now = Time.unscaledTime;
            if (!string.IsNullOrEmpty(comboLabel) && now - comboReadAt < 0.5f) return comboLabel;
            comboReadAt = now;
            string v = ReadHubCombo();
            comboLabel = string.IsNullOrEmpty(v) ? HotkeyDefault : v;
            return comboLabel;
        }

        static string ReadHubCombo()
        {
            try
            {
                if (_hubFind == null || _hubSafeRead == null) return null;
                object b = _hubFind.Invoke(null, new object[] { HotkeyId });
                if (b == null) return null;
                return _hubSafeRead.Invoke(null, new object[] { b }) as string;
            }
            catch { return null; }
        }

        /// <summary>
        /// 把「指南针开/关」登记进控制中心 Hub 热键表（反射调用 HubKeys.RegisterExternal，
        /// 与 XinStorageNet / LootPickup 同法：不形成 DLL 间编译期依赖，Hub 缺席时功能照样能用）。
        /// 键位存 Config\2_hub_hotkeys.xml，用户在 Hub「开关与热键」页可随意改，改完立即生效。
        /// </summary>
        internal static void RegisterWithHub()
        {
            try
            {
                Type t = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    t = asm.GetType("HubKeys", false);
                    if (t != null) break;
                }
                if (t == null)
                {
                    XinLog.Info(" 未找到控制中心 Hub，热键走内置默认 " + HotkeyDefault + "（改键需装 2_Hub.dll）");
                    return;
                }
                _hubFind = t.GetMethod("Find", BindingFlags.Public | BindingFlags.Static);
                _hubSafeRead = t.GetMethod("SafeRead", BindingFlags.Public | BindingFlags.Static);
                MethodInfo reg = t.GetMethod("RegisterExternal", BindingFlags.Public | BindingFlags.Static);
                if (reg == null)
                {
                    XinLog.Warn(" Hub 版本过旧（无 HubKeys.RegisterExternal），热键走内置默认 " + HotkeyDefault);
                    return;
                }

                object ret = reg.Invoke(null, new object[]
                {
                    HotkeyId, "矿脉指南针 · 打开/关闭", HotkeyDefault, "XinCompass",
                    (Action)ToggleFromHotkey, (Func<bool>)null
                });
                if (ret is bool && !(bool)ret)
                {
                    XinLog.Warn(" Hub 未接受 compass.toggle 登记，热键走内置默认 " + HotkeyDefault);
                    return;
                }

                hubDrivesHotkey = true;
                XinLog.Info(" 热键已交给控制中心统一驱动（" + ComboLabel()
                        + "，可在 Hub「开关与热键」页改键；E 不再直接开关）");
            }
            catch (Exception e)
            {
                XinLog.Warn(" 注册到 Hub 失败（热键走内置默认 " + HotkeyDefault + "）：" + e.Message);
            }
        }

        /// <summary>
        /// 把自己登记进 Hub 的模态面板表（ModalUiRegistry）。
        /// ESC 守卫靠这张表拒绝打开 ingameMenu，否则面板开着按 ESC 会弹游戏暂停菜单。
        /// Hub 缺席 / 旧版时静默跳过（面板自己的 ESC 关闭逻辑仍然有效）。
        /// </summary>
        private const string ModalId = "compass.panel";

        internal static void SetModal(bool _on)
        {
            try
            {
                ModalRegType();
                if (!_regOk) return;
                MethodInfo m = _on ? _regTouch : _regRelease;
                m.Invoke(null, new object[] { ModalId });
            }
            catch { }
        }

        /// <summary>v2.8.8 收口：ESC 归属仲裁（同一帧只关最上面那层）。表不在时装作可用，行为回到旧版。</summary>
        static bool ClaimEsc()
        {
            ModalRegType();
            if (_regClaim == null) return true;
            try { return (bool)_regClaim.Invoke(null, new object[] { ModalId }); }
            catch (Exception) { return true; }
        }

        static MethodInfo _regClaim;

        static void ModalRegType()
        {
            if (!_regProbed)
            {
                _regProbed = true;
                Type t = FindRegistry();
                if (t == null)
                {
                    XinLog.Info(" 未找到 ModalUiRegistry（Hub 缺席或旧版），ESC 暂停菜单守卫不可用");
                    return;
                }
                _regTouch = t.GetMethod("Touch", BindingFlags.Public | BindingFlags.Static);
                _regRelease = t.GetMethod("Release", BindingFlags.Public | BindingFlags.Static);
                _regClaim = t.GetMethod("ClaimEsc", BindingFlags.Public | BindingFlags.Static);
                _regOk = _regTouch != null && _regRelease != null;
                if (!_regOk) XinLog.Info(" 未找到 ModalUiRegistry（Hub 缺席或旧版），ESC 暂停菜单守卫不可用");
            }
            if (_regClaim == null)
            {
                Type t2 = FindRegistry();
                if (t2 != null) _regClaim = t2.GetMethod("ClaimEsc", BindingFlags.Public | BindingFlags.Static);
            }
        }

        static Type FindRegistry()
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("ModalUiRegistry", false);
                if (t != null) return t;
            }
            return null;
        }

        static bool IsHoldingCompass(EntityPlayerLocal _p)
        {
            try
            {
                if (_p.inventory == null) return false;
                ItemClass ic = _p.inventory.holdingItem;
                return ic != null && ic.GetItemName() == "xinCompass";
            }
            catch { return false; }
        }

        // ------------------------------------------------------------------ 每帧
        // v1.4.0：打开期间每帧续期模态登记（心跳式，面板异常退出时 0.75 秒后自动作废）。
        void Update() { ApplyCursor(); ApplyInputLock(); if (visible) SetModal(true); }
        void LateUpdate() { ApplyCursor(); ApplyInputLock(); if (visible) SetModal(true); }

        void OnDestroy()
        {
            if (visible)
            {
                visible = false;
                SetInput(true);
            }
            SetModal(false);
        }

        void ApplyInputLock()
        {
            if (!visible) return;
            SetInput(false);
        }

        void SetInput(bool _enabled)
        {
            if (player == null) return;
            try
            {
                var input = player.playerInput;
                if (input == null) return;
                if (input.Enabled != _enabled) input.Enabled = _enabled;
                if (!_enabled)
                {
                    if (input.Look != null) input.Look.ClearInputState();
                    if (input.Move != null) input.Move.ClearInputState();
                }
            }
            catch { }
        }

        void ApplyCursor()
        {
            if (!visible) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        // ------------------------------------------------------------------ 绘制
        void OnGUI()
        {
            if (!visible) return;
            ApplyCursor();
            // v1.4.0：1280×720 是「像素基准」。屏幕装得下就原样画（Scale=1）；
            // 装不下（<1288×728）才用 GUI.matrix 等比缩小，保证永不越界/裁切。
            float s = UiScale();
            Matrix4x4 prevMatrix = GUI.matrix;
            bool scaled = s < 0.999f;
            try
            {
                if (scaled) GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
                DrawWindow();
            }
            catch (Exception e)
            {
                XinLog.Info(" 界面绘制失败：" + e.Message);
                visible = false;
                SetInput(true);
                SetModal(false);
            }
            finally
            {
                if (scaled) GUI.matrix = prevMatrix;
            }
        }

        /// <summary>设计空间缩放：只缩不放（与 HubUi.Begin 同口径，留 8px 余量）。</summary>
        static float UiScale()
        {
            return Mathf.Max(0.5f, Mathf.Min(1f,
                Mathf.Min((Screen.width - 8f) / WinW, (Screen.height - 8f) / WinH)));
        }

        Vector3 PlayerPos
        {
            get
            {
                try { if (player != null) return player.position; } catch { }
                return Vector3.zero;
            }
        }

        void DrawWindow()
        {
            EnsureStyles();
            if (Event.current != null && Event.current.type == EventType.KeyDown
                && Event.current.keyCode == KeyCode.Escape)
            {
                if (ClaimEsc())
                {
                    Event.current.Use();
                    Close();
                    return;
                }
            }

            // 设计空间里屏宽 = Screen.width / Scale（Scale=1 时为原样），居中算式保持一致
            float s = UiScale();
            float x = (Screen.width / s - WinW) * 0.5f;
            float y = (Screen.height / s - WinH) * 0.5f;

            Rect win = new Rect(x, y, WinW, WinH);
            // v1.4.2：整窗改真像素九宫格圆角（半径 18）—— 原 FillRect(win) + DrawBorder(win) 是四根直条，四角永远是直角。
            RoundBox(win, 18, ColPanel, ColLine, 1f);
            // 顶部强调条必须横向内缩 18（原 x+1 .. WinW-2 会压掉上沿两个圆角）
            FillRect(new Rect(x + 18f, y + 6f, WinW - 36f, 2f), ColAccent);

            GUI.Label(new Rect(x + 18, y + 12, WinW - 36, 28), "矿脉指南针 · 搜索 / 坐标 / 收藏", styleTitle);
            GUI.Label(new Rect(x + 18, y + 42, WinW - 36, 22), StatusLine(), styleStatus);

            // ── 矿种按钮（一行六个）────────────────────────────────────
            // v1.4.0：按钮行随 1280 基准重算 —— 六个矿种按钮等分整条可用宽度（不再固定 120px 留大片空白）
            const float btnGap = 10f;
            float btnW = (WinW - 36f - btnGap * (CompassScan.OreKeys.Length - 1)) / CompassScan.OreKeys.Length;
            for (int i = 0; i < CompassScan.OreKeys.Length; i++)
            {
                string key = CompassScan.OreKeys[i];
                string zh = CompassScan.OreChinese.ContainsKey(key) ? CompassScan.OreChinese[key] : key;
                bool active = (CompassScan.ResultsOre == key);
                string label = (active ? "▶ " : "") + zh;
                Color oreBg = active ? ColAccent : ColRow;
                bool pressed = RoundButton(new Rect(x + 18 + i * (btnW + btnGap), y + 70f, btnW, 34f), label, oreBg);
                if (pressed)
                {
                    World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                    EntityPlayerLocal p = (world != null) ? world.GetPrimaryPlayer() : null;
                    if (world == null || p == null) XinLog.Info(" 世界未加载，无法搜索");
                    else CompassScan.Request(world, p, key);
                    return;
                }
            }

            // 纵向分段，逐段互不重叠：
            //   标题 y+10..38 / 状态 y+42..64 / 矿种按钮 y+70..104 / 栏标题 y+108..128 /
            //   列表 y+130..(720-62=658) / 底部 y+670
            // v1.4.0：1280 基准下的两栏算式（旧值按 800 宽算：452 + 缝隙 + 304）
            //   左栏 620（搜索结果，7 列坐标 + 两枚按钮）｜缝 24｜右栏 604（收藏夹）｜左右边距 16
            float listTop = y + 130f;
            float listH = WinH - 130f - 62f;          // 130 = 按钮行底，62 = 底部按钮行 + 分隔线
            float leftX = x + 16f;
            float leftW = 620f;
            float rightX = x + 660f;
            float rightW = WinW - 676f;              // = 604

            GUI.Label(new Rect(leftX, listTop - 22f, leftW, 20f),
                "搜索结果（" + CompassScan.Results.Count + " 个坐标）", styleHead);
            GUI.Label(new Rect(rightX, listTop - 22f, rightW, 20f),
                "收藏夹（" + CompassFavorites.Count + " 条）", styleHead);

            if (DrawResults(leftX, listTop, leftW, listH)) return;
            if (DrawFavorites(rightX, listTop, rightW, listH)) return;

            // ── 底部 ───────────────────────────────────────────────────
            float footY = y + WinH - 50f;
            FillRect(new Rect(x + 18f, footY - 10f, WinW - 36f, 1f), ColLine);   // v1.4.2：随整窗圆角内缩
            if (CompassScan.HasTarget)
            {
                GUI.Label(new Rect(x + 18, footY + 4f, 380f, 24f),
                    "指引中：" + TargetText(), styleSmall);
                Color stopBg = ColAccent;
                bool stop = RoundButton(new Rect(x + 404f, footY, 110f, 32f), "停止指引", stopBg);
                // 圆角自绘按钮不使用 GUI.backgroundColor
                if (stop)
                {
                    CompassScan.ClearTarget();
                    return;
                }
            }
            else
            {
                GUI.Label(new Rect(x + 18, footY + 4f, WinW - 320f, 24f),
                    "点了列表里的「指引」才会开始指向　｜　开关键 " + ComboLabel() + "（可在控制中心改键）", styleSmall);
            }

            // v1.4.0：按钮文案随 Hub 配置显示（原来写死「关闭 (E / Esc)」），宽度放到来装得下组合键
            Color closeBg = ColRow;
            bool closed = RoundButton(new Rect(x + WinW - 252f, footY, 236f, 32f),
                "关闭 (" + ComboLabel() + " / Esc)", closeBg);
            // 圆角自绘按钮不使用 GUI.backgroundColor
            if (closed)
            {
                Close();
                return;
            }
        }

        string StatusLine()
        {
            if (CompassScan.IsBusy)
                return "正在搜索 " + CompassScan.BusyChinese() + " … " + CompassScan.Progress01().ToString("P0");
            if (CompassScan.LastSearchEmpty && CompassScan.Results.Count == 0 && CompassScan.ResultsOre.Length > 0)
                return "半径内没找到" + CompassScan.ResultsChinese + "（可靠近或爬高再搜一次）";
            if (CompassScan.Results.Count > 0)
                return CompassScan.ResultsChinese + "：找到 " + CompassScan.Results.Count + " 个坐标，已按距离排序";
            return "选一种矿开始搜索（只扫已加载的区块，约 7×7 区块、地下 1~80 层）";
        }

        string TargetText()
        {
            return CompassScan.TargetBlock.x + "," + CompassScan.TargetBlock.y + "," + CompassScan.TargetBlock.z
                + "（" + Mathf.Round(CompassScan.TargetDist) + " 米 " + CompassScan.DirName(CompassScan.TargetDir) + "）";
        }

        // ── 结果列表 ────────────────────────────────────────────────
        bool DrawResults(float px, float py, float pw, float ph)
        {
            int n = CompassScan.Results.Count;
            if (n == 0)
            {
                GUI.Label(new Rect(px + 6, py + 6, pw - 12, 40),
                    CompassScan.ResultsOre.Length == 0 ? "（还没搜索）" : "（没有结果）", styleSmall);
                return false;
            }

            Vector3 me = PlayerPos;
            Rect view = new Rect(px, py, pw, ph);
            GUI.BeginScrollView(view, resultScroll, new Rect(0f, 0f, pw - 24f, n * RowH));
            int first = Mathf.Max(0, Mathf.FloorToInt(resultScroll.y / RowH) - 1);
            int last = Mathf.Min(n - 1, first + Mathf.CeilToInt(ph / RowH) + 2);

            for (int i = first; i <= last; i++)
            {
                Vector3i pos = CompassScan.Results[i];
                float rowY = i * RowH;
                bool isTarget = CompassScan.HasTarget
                    && CompassScan.TargetBlock.x == pos.x
                    && CompassScan.TargetBlock.y == pos.y
                    && CompassScan.TargetBlock.z == pos.z;

                if (isTarget) RoundRect(new Rect(0f, rowY, pw - 24f, RowH), 8, ColAccentSoft);   // v1.4.2：行高亮圆角 8（RowH=24 由 ClampRadius 自动降档）
                Color oldText = styleSmall.normal.textColor;
                styleSmall.normal.textColor = isTarget ? ColAccent : ColTextDim;
                GUI.Label(new Rect(8f, rowY, pw - 156f, RowH),
                    (isTarget ? "▶ " : "") + pos.x + "," + pos.y + "," + pos.z
                    + "   " + Mathf.Round(CompassScan.DistanceTo(me, pos)) + "米 "
                    + CompassScan.DirName(CompassScan.DirTo(me, pos)),
                    styleSmall);
                styleSmall.normal.textColor = oldText;
                FillRect(new Rect(0f, rowY + RowH - 1f, pw - 24f, 1f), ColLine);

                Color goBg = ColAccent;
                bool go = RoundButton(new Rect(pw - 144f, rowY, 64f, RowH - 2f), "指引", goBg);
                Color starBg = ColRow;
                bool star = RoundButton(new Rect(pw - 76f, rowY, 64f, RowH - 2f), "收藏", starBg);
                // 圆角自绘按钮不使用 GUI.backgroundColor

                if (go)
                {
                    CompassScan.SetTarget(pos);
                    return true;
                }
                if (star)
                {
                    if (CompassFavorites.Add(pos))
                        XinLog.Info(" 已收藏：" + pos.x + "," + pos.y + "," + pos.z);
                    else
                        XinLog.Info(" 这个坐标已经在收藏夹里了");
                    return true;
                }
            }

            GUI.EndScrollView();
            return false;
        }

        // ── 收藏夹列表 ──────────────────────────────────────────────
        bool DrawFavorites(float px, float py, float pw, float ph)
        {
            List<Vector3i> items = CompassFavorites.Items;
            int n = items.Count;
            if (n == 0)
            {
                GUI.Label(new Rect(px + 6, py + 6, pw - 12, 40), "（点搜索结果里的「收藏」加进来）", styleSmall);
                return false;
            }

            Vector3 me = PlayerPos;
            Rect view = new Rect(px, py, pw, ph);
            GUI.BeginScrollView(view, favScroll, new Rect(0f, 0f, pw - 24f, n * RowH));
            int first = Mathf.Max(0, Mathf.FloorToInt(favScroll.y / RowH) - 1);
            int last = Mathf.Min(n - 1, first + Mathf.CeilToInt(ph / RowH) + 2);

            for (int i = first; i <= last; i++)
            {
                Vector3i pos = items[i];
                float rowY = i * RowH;
                bool isTarget = CompassScan.HasTarget
                    && CompassScan.TargetBlock.x == pos.x
                    && CompassScan.TargetBlock.y == pos.y
                    && CompassScan.TargetBlock.z == pos.z;

                if (isTarget) RoundRect(new Rect(0f, rowY, pw - 24f, RowH), 8, ColAccentSoft);   // v1.4.2：行高亮圆角 8（RowH=24 由 ClampRadius 自动降档）
                Color oldText2 = styleSmall.normal.textColor;
                styleSmall.normal.textColor = isTarget ? ColAccent : ColTextDim;
                GUI.Label(new Rect(8f, rowY, pw - 148f, RowH),
                    (isTarget ? "▶ " : "") + pos.x + "," + pos.y + "," + pos.z,
                    styleSmall);
                styleSmall.normal.textColor = oldText2;
                FillRect(new Rect(0f, rowY + RowH - 1f, pw - 24f, 1f), ColLine);

                Color goFavBg = ColAccent;
                bool goFav = RoundButton(new Rect(pw - 132f, rowY, 58f, RowH - 2f), "指引", goFavBg);
                Color delBg = ColRow;
                bool del = RoundButton(new Rect(pw - 68f, rowY, 58f, RowH - 2f), "移除", delBg);
                // 圆角自绘按钮不使用 GUI.backgroundColor

                if (goFav)
                {
                    CompassScan.SetTarget(pos);
                    return true;
                }
                if (del)
                {
                    CompassFavorites.Remove(pos);
                    XinLog.Info(" 已从收藏夹移除：" + pos.x + "," + pos.y + "," + pos.z);
                    return true;
                }
            }

            GUI.EndScrollView();
            return false;
        }

        // ------------------------------------------------------------------ 样式/中文字体
        // ------------------------------------------------------------------ 圆角按钮（无原生 GUI.Button）

        static Texture2D RoundTex(int _radius)
        {
            int size = Mathf.Max(6, _radius * 2 + 4);   // v1.4.3：2r+4（原 2r+2 中段零余量，border 双边之和 == 边长，九宫格无拉伸区）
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
                    float dx = Mathf.Max(0f, Mathf.Abs(px + 0.5f - half) - (half - r));
                    float dy = Mathf.Max(0f, Mathf.Abs(py + 0.5f - half) - (half - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    Color c = Color.white;
                    c.a = a;
                    tex.SetPixel(px, py, c);
                }
            }
            tex.Apply();
            return tex;
        }

        static GUIStyle s_styleBtn;

        static GUIStyle BtnStyle()
        {
            if (s_styleBtn != null) return s_styleBtn;
            // v1.4.2：底色改由 RoundRect 九宫格自绘，这里只要文字样式（不再挂 r=6 拉伸纹理）
            GUIStyle st = new GUIStyle(GUI.skin.button);
            st.border = new RectOffset(0, 0, 0, 0);
            st.normal.background = null;
            st.hover.background = null;
            st.active.background = null;
            st.focused.background = null;
            st.normal.textColor = ColText;
            st.hover.textColor = ColText;
            st.active.textColor = ColText;
            st.focused.textColor = ColText;
            st.alignment = TextAnchor.MiddleCenter;
            st.padding = new RectOffset(10, 10, 6, 6);
            Font f = CjkFontFor(14);
            if (f != null) st.font = f;
            st.fontSize = 14;
            s_styleBtn = st;
            return s_styleBtn;
        }

        /// <summary>圆角按钮：原生 Button 的键盘/焦点语义一律不用，只按鼠标左键命中判定。</summary>
        static bool RoundButton(Rect r, string text, Color bg)
        {
            BtnStyle();
            Event e = Event.current;
            bool hot = e != null && r.Contains(e.mousePosition);
            bool down = hot && e != null && e.type == EventType.MouseDown && e.button == 0;
            Color fill = down ? new Color(bg.r * 0.8f, bg.g * 0.8f, bg.b * 0.8f, bg.a) : (hot ? new Color(bg.r * 1.12f, bg.g * 1.12f, bg.b * 1.12f, bg.a) : bg);
            // v1.4.2：改真像素九宫格（radius 8；22~34 高的按钮由 ClampRadius 自动降档到 4/8），不再整幅拉伸 r=6 纹理
            RoundRect(r, 8, fill);
            GUI.Label(r, text, s_styleBtn);
            if (down)
            {
                e.Use();
                return true;
            }
            return false;
        }

        void EnsureStyles()
        {
            if (stylesReady) return;

            styleBox = new GUIStyle(GUI.skin.box);
            styleTitle = new GUIStyle(GUI.skin.label);
            styleLabel = new GUIStyle(GUI.skin.label);
            styleSmall = new GUIStyle(GUI.skin.label);
            styleStatus = new GUIStyle(GUI.skin.label);
            styleHead = new GUIStyle(GUI.skin.label);

            ApplyFont(styleBox, 14);
            ApplyFont(styleTitle, 18);
            ApplyFont(styleLabel, 16);
            ApplyFont(styleSmall, 13);
            ApplyFont(styleStatus, 14);
            ApplyFont(styleHead, 14);

            styleTitle.fontStyle = FontStyle.Bold;
            styleHead.fontStyle = FontStyle.Bold;
            styleStatus.wordWrap = true;
            styleSmall.wordWrap = false;

            // 文字颜色同 Hub：正文亮、次级灰、栏标题用强调青
            styleTitle.normal.textColor = ColText;
            styleHead.normal.textColor = ColAccent;
            styleStatus.normal.textColor = ColTextDim;
            styleSmall.normal.textColor = ColTextDim;
            styleLabel.normal.textColor = ColText;
            stylesReady = true;
        }

        static void ApplyFont(GUIStyle _style, int _size)
        {
            _style.fontSize = _size;
            Font f = CjkFontFor(_size);
            if (f != null) _style.font = f;
        }

        static Font CjkFontFor(int _size)
        {
            Font f;
            if (fonts.TryGetValue(_size, out f)) return f;

            string[] want = { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "SimSun", "宋体", "Arial Unicode MS" };
            for (int i = 0; i < want.Length && f == null; i++)
            {
                try { f = Font.CreateDynamicFontFromOSFont(want[i], _size); }
                catch (Exception) { f = null; }
            }
            if (f == null) XinLog.Info(" 找不到中文字体（" + _size + "px），界面可能显示方块");
            fonts[_size] = f;
            return f;
        }
    }
}
