// 性能页签宿主：原 ULPerfTuner（BepInEx 插件 ul.perftuner）的帧率采样、预设应用、
// 帧率叠加条与全部画质旋钮，全部搬进 2_Hub.dll，由 Alt+K 控制中心统一承载。
// 独立插件 ULPerfTuner.dll 已停用 —— 本 mod 的所有 UI 与参数只从 Alt+K 走。
using System;
using System.Globalization;
using UnityEngine;

namespace Hub.Perf
{
    public static class PerfHost
    {
        // —— 与 2_Hub.cfg 同步的配置：真值只存在 HubCfg 一份，这里只做转发 ——
        public static bool ShowOverlay { get { return HubCfg.PerfShowOverlay; } set { HubCfg.PerfShowOverlay = value; } }
        public static string OverlayAnchor { get { return HubCfg.PerfOverlayAnchor; } set { HubCfg.PerfOverlayAnchor = value; } }
        public static int OverlayX { get { return HubCfg.PerfOverlayX; } set { HubCfg.PerfOverlayX = value; } }
        public static int OverlayY { get { return HubCfg.PerfOverlayY; } set { HubCfg.PerfOverlayY = value; } }
        public static string LastPreset { get { return HubCfg.PerfLastPreset; } set { HubCfg.PerfLastPreset = value; } }
        public static bool KeepAlive { get { return HubCfg.PerfKeepAlive; } set { HubCfg.PerfKeepAlive = value; } }
        public static float KeepAliveSeconds { get { return HubCfg.PerfKeepAliveSeconds; } set { HubCfg.PerfKeepAliveSeconds = value; } }

        // —— 运行期状态 ——
        public static readonly FpsMeter Meter = new FpsMeter(600);
        public static PerfPreset Current = PerfPreset.Off;
        public static string LastMessage = "";
        public static string LastError = "";


        private static bool _appliedOnce;
        private static float _nextKeepAlive;
        private static bool _loggedMissing;
        private static float _worldReadyAt = -1f;   // B-53：首次观察到 WorldReady 的时刻，用于延迟套用

        // —— IMGUI ——
        private static GUIStyle _label, _dim, _title, _btn, _center;
        private static Texture2D _bgTex;
        private static Vector2 _scroll;
        private static bool _dragOverlay;
        private static Vector2 _dragGrab, _dragPos;

        /// <summary>读完 2_Hub.cfg 后调用：解析热键、恢复上次预设。</summary>
        public static void Init()
        {
            Current = PerfPreset.Off;
            if (!string.IsNullOrEmpty(LastPreset))
            {
                try { Current = (PerfPreset)Enum.Parse(typeof(PerfPreset), LastPreset, true); }
                catch (Exception) { Current = PerfPreset.Off; }
            }
        }

        // 每帧

        /// <summary>HubRenderer.Update 每帧调用。</summary>
        public static void Tick()
        {
            try { Meter.AddFrame(Time.unscaledDeltaTime); }
            catch (Exception) { }
            try { PerfStats.Tick(Time.unscaledTime); }   // 0.25s 节流：绘制期不再直连 Meter
            catch (Exception) { }

            try
            {
                if (Current != PerfPreset.Off)
                {
                    bool inWorld = PerfRuntime.WorldReady();
                    if (!inWorld)
                    {
                        // 离开世界：重置，下次进世界重新走延迟套用（避免残留 _worldReadyAt 导致下次秒套用）
                        _appliedOnce = false;
                        _worldReadyAt = -1f;
                    }
                    else
                    {
                        // 进入世界后自动套用一次上次的预设。
                        // B-53 修复：延迟到「世界加载涌峰」之后再套用 —— 套用末尾会调 GameManager.ApplyAllOptions
                        // 重刷显示/升采样(FSR)管线，在进世界渲染切换的脆弱窗口会引爆 FSR 原生崩溃
                        // （ffxGetCommandListDX11）。延迟到渲染稳定后（默认 30 秒）再套用，
                        // 此时 ApplyAllOptions 如选项菜单般安全、FSR 不崩。
                        if (!_appliedOnce)
                        {
                            if (_worldReadyAt < 0f) _worldReadyAt = Time.realtimeSinceStartup;
                            float delay = HubCfg.PerfApplyDelaySec;
                            if (delay < 0f) delay = 0f;
                            if (HubCfg.PerfAutoApplyOnEnter && (Time.realtimeSinceStartup - _worldReadyAt) >= delay)
                            {
                                _appliedOnce = true;
                                XinLog.Info(" 性能：进入世界（延迟 " + delay.ToString("0") + " 秒，避开 FSR 崩溃窗口）自动应用上次预设：" + PerfRuntime.ApplyPreset(Current));
                                LogMissingKnobs();
                                _nextKeepAlive = Time.realtimeSinceStartup + Mathf.Max(2f, KeepAliveSeconds);
                            }
                            // PerfAutoApplyOnEnter=false：不置 _appliedOnce，KeepAlive 也不启动（无预设可保持）
                        }
                        if (KeepAlive && _appliedOnce)
                        {
                            float now = Time.realtimeSinceStartup;
                            if (now >= _nextKeepAlive)
                            {
                                _nextKeepAlive = now + Mathf.Max(2f, KeepAliveSeconds);
                                PerfRuntime.ApplyKeepAlive();
                            }
                        }
                    }
                }
            }
            catch (Exception e) { LastError = e.Message; }

        }

        // 动作

        public static void ToggleOverlay()
        {
            ShowOverlay = !ShowOverlay;
            HubCfg.Save();
        }

        public static void SetPreset(PerfPreset preset)
        {
            if (preset != PerfPreset.Off) PerfRuntime.SnapshotIfMissing();
            Current = preset;
            LastPreset = PerfTable.PresetId(preset);
            HubCfg.Save();
            string msg = PerfRuntime.ApplyPreset(preset);
            _nextKeepAlive = Time.realtimeSinceStartup + Mathf.Max(2f, KeepAliveSeconds);
            LastMessage = msg;
            XinLog.Info(" 性能：" + msg);
        }

        public static void Adjust(PerfKnob knob, int delta)
        {
            if (knob == null) return;
            PerfRuntime.SnapshotIfMissing();
            int cur = PerfRuntime.ReadCurrent(knob);
            int target = cur < 0 ? knob.ValueFor(PerfPreset.Balanced) + delta : cur + delta;
            if (PerfRuntime.WriteKnob(knob, target))
            {
                PerfRuntime.ApplyGameSide();
                LastMessage = string.Format(CultureInfo.InvariantCulture, "{0} → {1}", knob.Label, knob.ClampValue(target));
            }
        }

        public static void Restore()
        {
            Current = PerfPreset.Off;
            LastPreset = "";
            HubCfg.Save();
            LastMessage = PerfRuntime.RestoreBackup();
            XinLog.Info(" 性能：" + LastMessage);
        }

        public static void UncapNow()
        {
            PerfRuntime.Uncap();
            PerfRuntime.WriteKnob(PerfTable.Find("Vsync"), 0);
            LastMessage = "已解除限帧（垂直同步关 + Unity 不限帧）";
        }

        public static void SetOverlayAnchor(string anchor)
        {
            OverlayAnchor = anchor;
            OverlayX = 0;
            OverlayY = 0;
            HubCfg.Save();
        }

        private static void LogMissingKnobs()
        {
            if (_loggedMissing) return;
            _loggedMissing = true;
            try
            {
                for (int i = 0; i < PerfTable.Knobs.Length; i++)
                {
                    PerfKnob k = PerfTable.Knobs[i];
                    if (!k.IsGamePref) continue;
                    if (!PerfRuntime.PrefExists(k)) XinLog.Warn(" 性能：选项不存在，已跳过：" + k.Pref);
                }
                XinLog.Info(" 性能：当前设置快照：\n" + PerfRuntime.DumpCurrent());
            }
            catch (Exception) { }
        }

        // 帧率叠加条（常驻 HUD，面板关着也显示）

        public static float OverlayHeight { get { return PerfOverlayLayout.BarHeight; } }

        private const float OverlayPadX = 14f;      // 帧率条左右内边距
        private const float OverlayMinW = 120f;     // 最小宽度（内容再少也不至于窄得没法点）

        // 按当前文本实测宽度（内容自适应），夹到 [最小宽度, 屏幕宽]
        private static float OverlayBarWidth()
        {
            string text = string.IsNullOrEmpty(_overlayText) ? " " : _overlayText;
            float textW = _center.CalcSize(new GUIContent(text)).x;
            return Mathf.Clamp(textW + OverlayPadX * 2f, OverlayMinW, Screen.width);
        }

        private static Rect OverlayRect(float barW)
        {
            string anchor = OverlayAnchor;
            float offX = OverlayX, offY = OverlayY;
            if (_dragOverlay)
            {
                anchor = "Custom";
                offX = _dragPos.x;
                offY = _dragPos.y;
            }
            float mmX, mmY, mmW, mmH;
            bool mmOk = PerfMiniMapSpan.TryGet(out mmX, out mmY, out mmW, out mmH);
            float x, y;
            PerfOverlayLayout.Place(anchor, Screen.width, Screen.height, barW, mmOk,
                mmX, mmY, mmW, mmH, offX, offY, out x, out y);
            return new Rect(x, y, barW, OverlayHeight);
        }

        /// <summary>HubRenderer.OnGUI 开头调用：面板关着也要画。</summary>
        public static void DrawOverlayGUI()
        {
            if (!ShowOverlay) return;
            try
            {
                EnsureStyles();
                // 文本每 0.25 秒重建一次，稳定状态下每帧零分配（避免常驻 HUD 掉帧）。
                float now = Time.unscaledTime;
                if (_overlayText == null || now - _overlayTextAt > 0.25f)
                {
                    _overlayTextAt = now;
                    _overlayText = PerfFields.BuildText();
                }
                if (string.IsNullOrEmpty(_overlayText)) return;   // 所有指标都被勾掉：不画空条

                HandleOverlayDrag();
                Rect r = OverlayRect(OverlayBarWidth());

                float a = Mathf.Clamp01(HubCfg.PerfOverlayAlpha);
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);            // 整体透明度（背景+文字一起淡）
                GUI.DrawTexture(r, _bgTex);
                GUI.Label(r, _overlayText, _center);              // _center 单行 + Clip，不换行
                GUI.color = old;
            }
            catch (Exception) { }
        }

        private static string _overlayText;
        private static float _overlayTextAt;
        private static string _panelHeadText;
        private static float _panelHeadAt;

        // 面板打开时鼠标是松的 —— 直接按住帧率条拖到想要的位置，松手写进配置
        private static void HandleOverlayDrag()
        {
            if (!HubCfg.ShowPanel)
            {
                if (_dragOverlay) { SaveDragPos(); _dragOverlay = false; }
                return;
            }
            Event e = Event.current;
            if (e == null) return;
            if (e.type == EventType.MouseDown)
            {
                Rect r = OverlayRect(OverlayBarWidth());
                if (r.Contains(e.mousePosition))
                {
                    _dragOverlay = true;
                    _dragGrab = e.mousePosition - new Vector2(r.x, r.y);
                    _dragPos = new Vector2(r.x, r.y);
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && _dragOverlay)
            {
                _dragPos = e.mousePosition - _dragGrab;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _dragOverlay)
            {
                SaveDragPos();
                _dragOverlay = false;
                e.Use();
            }
        }

        private static void SaveDragPos()
        {
            float mmX, mmY, mmW, mmH;
            bool mmOk = PerfMiniMapSpan.TryGet(out mmX, out mmY, out mmW, out mmH);
            float x, y;
            PerfOverlayLayout.Place("Custom", Screen.width, Screen.height, OverlayBarWidth(), mmOk,
                mmX, mmY, mmW, mmH, _dragPos.x, _dragPos.y, out x, out y);
            OverlayAnchor = "Custom";
            OverlayX = Mathf.RoundToInt(x);
            OverlayY = Mathf.RoundToInt(y);
            HubCfg.Save();
        }

        // 性能页签

        private static void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label);
            _label.fontSize = 14;
            _label.normal.textColor = Color.white;

            _dim = new GUIStyle(GUI.skin.label);
            _dim.fontSize = 12;
            _dim.normal.textColor = new Color(0.78f, 0.78f, 0.78f, 1f);

            _title = new GUIStyle(GUI.skin.label);
            _title.fontSize = 16;
            _title.fontStyle = FontStyle.Bold;
            _title.normal.textColor = new Color(1f, 0.92f, 0.6f, 1f);

            _btn = new GUIStyle(GUI.skin.button);
            _btn.fontSize = 13;

            _center = new GUIStyle(GUI.skin.label);
            _center.fontSize = 13;
            _center.alignment = TextAnchor.MiddleCenter;
            _center.clipping = TextClipping.Clip;      // 超出宽度裁掉，绝不换行
            _center.wordWrap = false;                  // 显式单行
            _center.normal.textColor = Color.white;

            _bgTex = new Texture2D(1, 1);
            _bgTex.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.09f, 0.92f));
            _bgTex.Apply();
            _bgTex.hideFlags = HideFlags.HideAndDontSave;
        }

        private static string MiniMapInfo()
        {
            float now = Time.unscaledTime;
            if (_mmInfoText != null && now - _mmInfoAt < 0.5f) return _mmInfoText;
            _mmInfoAt = now;
            float mx, my, mw, mh;
            _mmInfoText = PerfMiniMapSpan.TryGet(out mx, out my, out mw, out mh)
                ? string.Format(CultureInfo.InvariantCulture,
                    "小地图：{0}　位置 {1:F0},{2:F0}　大小 {3:F0}×{4:F0}（缩放 {5:F2}）",
                    PerfMiniMapSpan.Source, mx, my, mw, mh, PerfMiniMapSpan.Scale)
                : "小地图：没读到配置（按默认值摆）";
            return _mmInfoText;
        }

        private static string _mmInfoText;
        private static float _mmInfoAt;

        /// <summary>控制中心「性能」页签的内容区。</summary>
        public static void DrawPanel(Rect r)
        {
            EnsureStyles();
            GUILayout.BeginArea(new Rect(r.x + 2f, r.y, r.width - 6f, r.height));

            GUILayout.BeginHorizontal();
            GUILayout.Label("帧率与画质", _title);
            if (_panelHeadText == null || Time.unscaledTime - _panelHeadAt > 0.25f)
            {
                _panelHeadAt = Time.unscaledTime;
                _panelHeadText = "　" + string.Format(CultureInfo.InvariantCulture,
                    "FPS {0:F1}({1:F1}ms) 1%低 {2:F1} p95 {3:F0}ms",
                    PerfStats.Fps, PerfStats.AvgMs, PerfStats.LowFps, PerfStats.P95Ms);
            }
            GUILayout.Label(_panelHeadText, _label);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ShowOverlay ? "帧率条 ● 开" : "帧率条 ○ 关", _btn, GUILayout.Width(110f))) ToggleOverlay();
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            // 预设行
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("帧率优先", _btn, GUILayout.Width(80f))) SetPreset(PerfPreset.FpsFirst);
            if (GUILayout.Button("帧率优先·保视野", _btn, GUILayout.Width(124f))) SetPreset(PerfPreset.FpsFirstView);
            if (GUILayout.Button("平衡", _btn, GUILayout.Width(64f))) SetPreset(PerfPreset.Balanced);
            if (GUILayout.Button("画质优先", _btn, GUILayout.Width(80f))) SetPreset(PerfPreset.QualityFirst);
            if (GUILayout.Button("恢复原始", _btn, GUILayout.Width(80f))) Restore();
            if (GUILayout.Button("解除限帧", _btn, GUILayout.Width(80f))) UncapNow();
            GUILayout.EndHorizontal();

            GUILayout.Label("当前预设：" + PerfTable.PresetLabel(Current) + "　（改动立即生效并写入注册表，重启后保持）", _dim);
            GUILayout.Label("保视野档 = 帧率优先档的做法，但视野距离/树木距离/纹理清晰度保持高档；砍掉的是阴影、反射、屏幕后处理和草地密度。", _dim);
            string msg = !string.IsNullOrEmpty(LastMessage) ? LastMessage : PerfRuntime.LastMessage;
            if (!string.IsNullOrEmpty(msg)) GUILayout.Label(msg, _dim);
            string err = !string.IsNullOrEmpty(PerfRuntime.LastError) ? PerfRuntime.LastError : LastError;
            if (!string.IsNullOrEmpty(err)) GUILayout.Label("最近一次错误：" + err, _dim);

            GUILayout.Space(2f);
            // 帧率条位置
            GUILayout.BeginHorizontal();
            GUILayout.Label("帧率条", _label, GUILayout.Width(46f));
            if (GUILayout.Button("地图上方", _btn, GUILayout.Width(72f))) SetOverlayAnchor(PerfOverlayLayout.AnchorMiniMapAbove);
            if (GUILayout.Button("地图下方", _btn, GUILayout.Width(72f))) SetOverlayAnchor(PerfOverlayLayout.AnchorMiniMapBelow);
            if (GUILayout.Button("左上", _btn, GUILayout.Width(48f))) SetOverlayAnchor("TopLeft");
            if (GUILayout.Button("正上", _btn, GUILayout.Width(48f))) SetOverlayAnchor("TopCenter");
            if (GUILayout.Button("右上", _btn, GUILayout.Width(48f))) SetOverlayAnchor("TopRight");
            if (GUILayout.Button("左下", _btn, GUILayout.Width(48f))) SetOverlayAnchor("BottomLeft");
            if (GUILayout.Button("正下", _btn, GUILayout.Width(48f))) SetOverlayAnchor("BottomCenter");
            if (GUILayout.Button("右下", _btn, GUILayout.Width(48f))) SetOverlayAnchor("BottomRight");
            if (GUILayout.Button("重读小地图", _btn, GUILayout.Width(88f))) PerfMiniMapSpan.Reload();
            GUILayout.EndHorizontal();
            GUILayout.Label("当前位置：" + OverlayAnchor
                + ((OverlayX != 0 || OverlayY != 0)
                    ? string.Format(CultureInfo.InvariantCulture, "（偏移 {0},{1}）", OverlayX, OverlayY)
                    : "") + "　" + MiniMapInfo(), _dim);
            GUILayout.Label("帧率条宽度随勾选的内容自动伸缩；位置可锚定到屏幕/小地图，也能按住帧率条直接拖到任意位置（面板开着时才能拖）。", _dim);

            GUILayout.Space(2f);

            // —— 透明度 ——
            GUILayout.BeginHorizontal();
            GUILayout.Label("透明度", _label, GUILayout.Width(52f));
            float a = HubCfg.PerfOverlayAlpha;
            float na = GUILayout.HorizontalSlider(a, 0.1f, 1f, GUILayout.Width(200f));
            if (Mathf.Abs(na - a) > 0.001f) { HubCfg.PerfOverlayAlpha = na; HubCfg.Save(); }
            GUILayout.Label((HubCfg.PerfOverlayAlpha * 100f).ToString("F0", CultureInfo.InvariantCulture) + "%", _dim, GUILayout.Width(40f));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // —— 显示内容勾选（每个指标带悬停说明）——
            GUILayout.Label("帧率条显示内容（勾选要显示的指标，鼠标悬停可看说明）", _label);
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 4; col++)
                {
                    int idx = row * 4 + col;
                    if (idx >= PerfFields.All.Length) break;
                    PerfField f = PerfFields.All[idx];
                    bool on = PerfFields.IsOn(f);
                    bool nv = GUILayout.Toggle(on, new GUIContent(" " + PerfFields.Label(f), PerfFields.Desc(f)), GUILayout.Width(86f));
                    if (nv != on) { PerfFields.SetOn(f, nv); HubCfg.Save(); }
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            bool ka = KeepAlive;
            bool ka2 = GUILayout.Toggle(ka, " 持续保持 Unity 层参数", GUILayout.Width(210f));
            if (ka2 != ka) { KeepAlive = ka2; HubCfg.Save(); }
            GUILayout.Label("（地形草地密度、逐像素灯光数会被游戏自己重置，勾上就定时重刷）", _dim);
            GUILayout.EndHorizontal();

            // 旋钮列表
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < PerfTable.Knobs.Length; i++)
            {
                PerfKnob k = PerfTable.Knobs[i];
                bool exists = PerfRuntime.PrefExists(k);
                GUILayout.BeginHorizontal();
                GUILayout.Label(k.Label, _label, GUILayout.Width(176f));
                if (!exists)
                {
                    GUILayout.Label("（本版本无此项）", _dim);
                }
                else
                {
                    int cur = PerfRuntime.ReadCurrent(k);
                    if (GUILayout.Button("−", _btn, GUILayout.Width(30f))) Adjust(k, -1);
                    GUILayout.Label(cur < 0 ? "?" : cur.ToString(CultureInfo.InvariantCulture), _label, GUILayout.Width(46f));
                    if (GUILayout.Button("+", _btn, GUILayout.Width(30f))) Adjust(k, 1);
                    GUILayout.Label("范围 " + k.Min + "~" + k.Max + (k.HigherIsHeavier ? "　数值越大越吃性能" : "　数值越大越省性能"), _dim);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(2f);
            GUILayout.Label("升采样/FSR 档位请在游戏内「选项 → 视频」里调整：本 mod 不改这两项，避免猜错档位顺序。", _dim);
            GUILayout.Label("备份文件：" + PerfRuntime.BackupPath, _dim);
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }
    }
}
