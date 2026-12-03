// ULPerfTuner 纯逻辑层：预设表 / 钳制 / 备份序列化 / 帧率统计
// 本文件不引用 UnityEngine 与 Assembly-CSharp 的任何类型，因此可以用桌面 csc 直接做离线单测。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hub.Perf
{
    // 预设档位：未应用 + 四档（第四档见 ValueFor 的说明）
    public enum PerfPreset
    {
        Off = 0,
        FpsFirst = 1,
        Balanced = 2,
        QualityFirst = 3,
        // 帧率优先·保视野：绝大多数旋钮沿用「帧率优先」，只把"看得见"的那几项
        // 按 PerfTable 里的覆盖表抬高（视野距离、树木距离、纹理清晰度等）。
        FpsFirstView = 4
    }

    // 一个可调旋钮：要么映射到 EnumGamePrefs，要么只作用于 Unity 层（Pref 留空）
    public class PerfKnob
    {
        public readonly string Id;              // 内部标识，同时是备份文件里的键
        public readonly string Pref;            // EnumGamePrefs 中的名字；空字符串 = 只走 Unity 层
        public readonly string Label;           // 面板显示名（中文）
        public readonly int Min;                // 允许下限（硬钳制）
        public readonly int Max;                // 允许上限（硬钳制）
        public readonly bool HigherIsHeavier;   // true：值越大越吃性能；false：值越大越省性能
        private readonly int[] _values = new int[4];

        public PerfKnob(string _id, string _pref, string _label, int _min, int _max, bool _higherIsHeavier,
                        int _fpsFirst, int _balanced, int _qualityFirst)
        {
            Id = _id;
            Pref = _pref;
            Label = _label;
            Min = _min;
            Max = _max;
            HigherIsHeavier = _higherIsHeavier;
            _values[(int)PerfPreset.Off] = 0;
            _values[(int)PerfPreset.FpsFirst] = PerfTable.Clamp(_fpsFirst, _min, _max);
            _values[(int)PerfPreset.Balanced] = PerfTable.Clamp(_balanced, _min, _max);
            _values[(int)PerfPreset.QualityFirst] = PerfTable.Clamp(_qualityFirst, _min, _max);
        }

        public bool IsGamePref { get { return Pref != null && Pref.Length > 0; } }

        public int ValueFor(PerfPreset _preset)
        {
            // 保视野档：先查覆盖表，表里没有的项一律沿用「帧率优先」的取值
            if (_preset == PerfPreset.FpsFirstView)
            {
                int keep;
                if (PerfTable.TryViewKeep(Id, out keep)) return ClampValue(keep);
                return _values[(int)PerfPreset.FpsFirst];
            }
            int i = (int)_preset;
            if (i < 0 || i > 3) i = 0;
            return _values[i];
        }

        public int ClampValue(int _value)
        {
            return PerfTable.Clamp(_value, Min, Max);
        }
    }

    public static class PerfTable
    {
        // 旋钮总表：顺序即面板显示顺序
        public static readonly PerfKnob[] Knobs = new PerfKnob[]
        {
            new PerfKnob("ViewDistance",    "OptionsGfxViewDistance",    "视野距离",        0,   8, true,   5,   6,   7),
            new PerfKnob("ShadowDistance",  "OptionsGfxShadowDistance",  "阴影距离",        0,   3, true,   0,   1,   2),
            new PerfKnob("ShadowQuality",   "OptionsGfxShadowQuality",   "阴影质量",        0,   3, true,   0,   1,   2),
            new PerfKnob("GrassDistance",   "OptionsGfxGrassDistance",   "草地距离",        0,   3, true,   0,   1,   1),
            new PerfKnob("TreeDistance",    "OptionsGfxTreeDistance",    "树木距离",        0,   4, true,   1,   2,   4),
            new PerfKnob("ObjQuality",      "OptionsGfxObjQuality",      "对象质量",        0,   3, true,   0,   1,   2),
            new PerfKnob("TerrainQuality",  "OptionsGfxTerrainQuality",  "地形质量",        0,   3, true,   0,   1,   2),
            new PerfKnob("ReflectQuality",  "OptionsGfxReflectQuality",  "反射质量",        0,   2, true,   0,   0,   1),
            new PerfKnob("SSReflections",   "OptionsGfxSSReflections",   "屏幕空间反射",    0,   1, true,   0,   0,   1),
            new PerfKnob("WaterQuality",    "OptionsGfxWaterQuality",    "水面质量",        0,   3, true,   0,   1,   1),
            new PerfKnob("TexQuality",      "OptionsGfxTexQuality",      "纹理质量(0=最清晰)", 0, 3, false,  1,   0,   0),
            new PerfKnob("TexFilter",       "OptionsGfxTexFilter",       "纹理过滤",        0,   2, true,   1,   2,   2),
            new PerfKnob("LODDistance",     "OptionsGfxLODDistance",     "LOD 距离",        0,   3, true,   0,   0,   0),
            new PerfKnob("Occlusion",       "OptionsGfxOcclusion",       "遮挡剔除",        0,   1, false,  1,   1,   1),
            new PerfKnob("SSAO",            "OptionsGfxSSAO",            "环境光遮蔽",      0,   1, true,   0,   0,   0),
            new PerfKnob("Bloom",           "OptionsGfxBloom",           "泛光",            0,   1, true,   0,   0,   0),
            new PerfKnob("DOF",             "OptionsGfxDOF",             "景深",            0,   1, true,   0,   0,   0),
            new PerfKnob("MotionBlur",      "OptionsGfxMotionBlur",      "运动模糊",        0,   1, true,   0,   0,   0),
            new PerfKnob("SunShafts",       "OptionsGfxSunShafts",       "太阳光束",        0,   1, true,   0,   0,   0),
            new PerfKnob("ReflectShadows",  "OptionsGfxReflectShadows",  "反射阴影",        0,   1, true,   0,   0,   0),
            new PerfKnob("AA",              "OptionsGfxAA",              "抗锯齿",          0,   3, true,   1,   1,   1),
            new PerfKnob("Vsync",           "OptionsGfxVsync",           "垂直同步",        0,   1, true,   0,   0,   0),
            new PerfKnob("StreamMipmaps",   "OptionsGfxStreamMipmaps",   "纹理流式加载",    0,   1, false,  1,   1,   1),
            new PerfKnob("DynamicMode",     "OptionsGfxDynamicMode",     "动态分辨率",      0,   1, false,  1,   0,   0),
            new PerfKnob("DynamicMinFPS",   "OptionsGfxDynamicMinFPS",   "动态分辨率目标帧", 15, 144, true,  60,  60,  60),
            new PerfKnob("MaxZombies",      "MaxSpawnedZombies",         "僵尸上限",        8, 128, true,  32,  40,  64),
            new PerfKnob("MaxAnimals",      "MaxSpawnedAnimals",         "动物上限",        8, 128, true,  32,  40,  64),
            new PerfKnob("PixelLightCount", "",                          "逐像素灯光数",    0,   8, true,   1,   2,   4),
            new PerfKnob("DetailDensity",   "",                          "草地密度(%)",     0, 100, true,  25,  60, 100)
        };

        public static int Clamp(int _value, int _min, int _max)
        {
            if (_value < _min) return _min;
            if (_value > _max) return _max;
            return _value;
        }

        // 「帧率优先·保视野」的覆盖表。
        // 思路：阴影/反射/后处理/草地/密度/僵尸上限这些砍掉几乎不影响"看清东西"，
        // 但视野距离、树木距离、纹理清晰度、灯光数一分不降 —— 远处不糊、东西不糊成一团。
        // 表里没列的旋钮全部沿用「帧率优先」。
        private static readonly Dictionary<string, int> ViewKeep =
            new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "ViewDistance",   7 },   // 视野拉满，远处地形不消失
            { "TreeDistance",   3 },   // 树别在眼前凭空冒出来
            { "TexQuality",     0 },   // 0 = 全尺寸贴图，最清晰
            { "TexFilter",      2 },   // 各向异性过滤留着，斜看地面不糊
            { "ShadowDistance", 1 },   // 留一点阴影，纯关掉会觉得场景发飘
            { "ShadowQuality",  1 },
            { "ObjQuality",     1 },
            { "TerrainQuality", 1 },
            { "WaterQuality",   1 },
            { "PixelLightCount", 2 },
            { "DetailDensity",  40 },  // 草地密度，比帧率优先档松一点
            { "MaxZombies",     40 },  // 血月数量别砍太狠，否则不好玩
            { "MaxAnimals",     40 },
            { "DynamicMode",    0 }    // 动态分辨率会糊，保清晰就不开
        };

        internal static bool TryViewKeep(string _id, out int _value)
        {
            if (_id == null)
            {
                _value = 0;
                return false;
            }
            return ViewKeep.TryGetValue(_id, out _value);
        }

        public static PerfKnob Find(string _id)
        {
            if (_id == null) return null;
            for (int i = 0; i < Knobs.Length; i++)
            {
                if (Knobs[i].Id == _id) return Knobs[i];
            }
            return null;
        }

        public static string PresetLabel(PerfPreset _preset)
        {
            switch (_preset)
            {
                case PerfPreset.FpsFirst: return "帧率优先";
                case PerfPreset.FpsFirstView: return "帧率优先·保视野";
                case PerfPreset.Balanced: return "平衡";
                case PerfPreset.QualityFirst: return "画质优先";
                default: return "未应用";
            }
        }

        public static string PresetId(PerfPreset _preset)
        {
            switch (_preset)
            {
                case PerfPreset.FpsFirst: return "FpsFirst";
                case PerfPreset.FpsFirstView: return "FpsFirstView";
                case PerfPreset.Balanced: return "Balanced";
                case PerfPreset.QualityFirst: return "QualityFirst";
                default: return "";
            }
        }

        // 备份文件：每行 "旋钮Id=数值"，按 Id 排序，便于人工查看与 diff
        public static string Serialize(Dictionary<string, int> _values)
        {
            List<string> keys = new List<string>(_values.Keys);
            keys.Sort(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < keys.Count; i++)
            {
                sb.Append(keys[i]);
                sb.Append('=');
                sb.Append(_values[keys[i]].ToString(CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            return sb.ToString();
        }

        public static Dictionary<string, int> Deserialize(string _text)
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            if (_text == null) return d;
            string[] lines = _text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                int n;
                if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                if (k.Length == 0) continue;
                d[k] = n;
            }
            return d;
        }
    }

    // 帧率统计：滑动窗口平均 + 1% 低帧
    public class FpsMeter
    {
        private readonly float[] _frames;
        private readonly float[] _scratch;
        private int _count;
        private int _next;

        public FpsMeter(int _capacity)
        {
            if (_capacity < 8) _capacity = 8;
            _frames = new float[_capacity];
            _scratch = new float[_capacity];
        }

        public int Count { get { return _count; } }

        public void AddFrame(float _deltaSeconds)
        {
            if (_deltaSeconds <= 0f) return;
            if (_deltaSeconds > 1f) _deltaSeconds = 1f;   // 卡顿或暂停时不要污染统计
            _frames[_next] = _deltaSeconds;
            _next = (_next + 1) % _frames.Length;
            if (_count < _frames.Length) _count++;
        }

        public float AverageMs
        {
            get
            {
                if (_count == 0) return 0f;
                float s = 0f;
                for (int i = 0; i < _count; i++) s += _frames[i];
                return (s / _count) * 1000f;
            }
        }

        public float AverageFps
        {
            get
            {
                float ms = AverageMs;
                if (ms <= 0f) return 0f;
                return 1000f / ms;
            }
        }

        // 1% 低帧：取窗口内最慢的 _worstFraction 部分的平均帧时间再换算成 FPS
        public float LowFps(float _worstFraction)
        {
            if (_count == 0) return 0f;
            if (_worstFraction <= 0f) _worstFraction = 0.01f;
            if (_worstFraction > 1f) _worstFraction = 1f;
            Array.Copy(_frames, _scratch, _count);
            Array.Sort(_scratch, 0, _count);
            int take = (int)Math.Ceiling(_count * (double)_worstFraction);
            if (take < 1) take = 1;
            if (take > _count) take = _count;
            float s = 0f;
            for (int i = _count - take; i < _count; i++) s += _scratch[i];
            float ms = (s / take) * 1000f;
            if (ms <= 0f) return 0f;
            return 1000f / ms;
        }

        /// <summary>
        /// 一次 Copy+Sort 同时给出 平均帧时间 / 1% 低帧 / P95 / P99。
        /// 为什么合并：原先 LowFps 自己排序、P95/P99 再各排一次，绘制一个事件就要排三遍。
        /// </summary>
        public void Snapshot(float _worstFraction, out float _avgMs, out float _lowFps, out float _p95Ms, out float _p99Ms)
        {
            _avgMs = 0f; _lowFps = 0f; _p95Ms = 0f; _p99Ms = 0f;
            if (_count == 0) return;
            float sum = 0f;
            for (int i = 0; i < _count; i++) sum += _frames[i];
            _avgMs = (sum / _count) * 1000f;

            Array.Copy(_frames, _scratch, _count);
            Array.Sort(_scratch, 0, _count);                 // 升序：最慢的在尾部
            _p95Ms = _scratch[PercentileIndex(_count, 0.95f)] * 1000f;
            _p99Ms = _scratch[PercentileIndex(_count, 0.99f)] * 1000f;

            if (_worstFraction <= 0f) _worstFraction = 0.01f;
            if (_worstFraction > 1f) _worstFraction = 1f;
            int take = (int)Math.Ceiling(_count * (double)_worstFraction);
            if (take < 1) take = 1;
            if (take > _count) take = _count;
            float worst = 0f;
            for (int i = _count - take; i < _count; i++) worst += _scratch[i];
            float lowMs = (worst / take) * 1000f;
            _lowFps = lowMs > 0f ? 1000f / lowMs : 0f;
        }

        private static int PercentileIndex(int _n, float _q)
        {
            int i = (int)Math.Ceiling(_n * (double)_q) - 1;
            if (i < 0) i = 0;
            if (i >= _n) i = _n - 1;
            return i;
        }

        public void Reset()
        {
            _count = 0;
            _next = 0;
        }
    }

    /// <summary>
    /// 性能页签与帧率条共用的统计快照（0.25s 节流）+ 性能页签绘制路径的 GUI.* 调用计数。
    /// 为什么要节流：OnGUI 每个 GUI 事件都会把页签重画一遍，而 Meter 的统计是 O(窗口) 且要排序 ——
    /// 每事件算一次等于把同一份统计做 3~4 遍；这里统一 0.25s 一次，绘制期只读字段。
    /// </summary>
    internal static class PerfStats
    {
        internal static float Fps, AvgMs, LowFps, P95Ms, P99Ms;
        internal static float RamMb, HeapMb;        // 进程 RSS / 托管堆（MB），随 0.25s 节流更新
        internal static string Clock = "";           // 当前时间 HH:mm:ss

        private static float _at = -99f;

        internal static void Tick(float _now)
        {
            if (_now - _at < 0.25f) return;
            _at = _now;
            float avg, low, p95, p99;
            PerfHost.Meter.Snapshot(0.01f, out avg, out low, out p95, out p99);
            AvgMs = avg;
            LowFps = low;
            P95Ms = p95;
            P99Ms = p99;
            Fps = avg > 0f ? 1000f / avg : 0f;
            // 内存与时间同节流一起更新（Process/GC 查询有开销，别每帧取）
            try { RamMb = ProcessMemory.RssMb(); } catch (Exception) { }
            try { HeapMb = GC.GetTotalMemory(false) / 1048576f; } catch (Exception) { }
            Clock = DateTime.Now.ToString("HH:mm:ss");
        }

        // —— GUI.* 计数（只统计性能页签绘制路径；On=false 时全部空转）——
        internal static bool On;
        internal static int Calls;
        internal static int Events;
        internal static int PeakEvent;
        internal static int CallsLogic, EventsLogic, CallsPaint, EventsPaint;

        private static int _cur;
        private static bool _passPaint;

        /// <summary>_isPaint 由调用点传 Event.current.type == EventType.Repaint。
        /// 分流的意义：验收口径是「单个非 Repaint 事件遍」的 GUI.* 次数，也就是 guiLogic。</summary>
        internal static void BeginEvent(bool _isPaint)
        {
            if (!On) return;
            Events++;
            _passPaint = _isPaint;
            if (_isPaint) EventsPaint++; else EventsLogic++;
            _cur = 0;
        }

        internal static void EndEvent()
        {
            if (!On) return;
            if (_passPaint) CallsPaint += _cur; else CallsLogic += _cur;
            if (_cur > PeakEvent) PeakEvent = _cur;
        }

        internal static void Hit()
        {
            if (!On) return;   // 守卫放在这里：新调用点忘了判 On 也不会污染计数
            _cur++;
            Calls++;
        }

        /// <summary>取走窗口内计数并清零。calls=每次 OnGUI 平均；peak=单遍峰值；
        /// logic=非 Repaint 遍平均（验收读这个）；paint=Repaint 遍平均。</summary>
        internal static void Take(out float _calls, out int _peak, out float _logic, out float _paint)
        {
            _calls = (Events > 0) ? (float)Calls / Events : 0f;
            _peak = PeakEvent;
            _logic = (EventsLogic > 0) ? (float)CallsLogic / EventsLogic : 0f;
            _paint = (EventsPaint > 0) ? (float)CallsPaint / EventsPaint : 0f;
            Calls = 0;
            Events = 0;
            PeakEvent = 0;
            CallsLogic = 0;
            EventsLogic = 0;
            CallsPaint = 0;
            EventsPaint = 0;
            _cur = 0;
        }
    }
}
