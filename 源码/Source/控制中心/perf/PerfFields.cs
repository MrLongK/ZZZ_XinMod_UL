// 帧率条的性能指标注册表：每个指标一个 id（枚举）、一个短标签（overlay 前缀）与一句说明
// （控制中心勾选区里展示）。开关真值存 HubCfg（2_Hub.cfg），这里只做转发与格式化。
// overlay 文本由 BuildText() 只拼「勾选」的指标，宽度再按文本实测（见 PerfHost.DrawOverlayGUI）。
using System;
using System.Globalization;
using System.Text;

namespace Hub.Perf
{
    internal enum PerfField
    {
        Fps = 0,    // 当前帧率
        AvgMs = 1,  // 平均帧时间
        LowFps = 2, // 1% 低帧
        P95Ms = 3,  // p95 帧时间
        Gpu = 4,    // GPU 占用
        Ram = 5,    // 进程内存（RSS）
        Heap = 6,   // 托管堆
        Clock = 7,  // 当前时间
    }

    internal static class PerfFields
    {
        public static readonly PerfField[] All = (PerfField[])Enum.GetValues(typeof(PerfField));

        public static string Label(PerfField f)
        {
            switch (f)
            {
                case PerfField.Fps: return "FPS";
                case PerfField.AvgMs: return "帧时间";
                case PerfField.LowFps: return "1%低";
                case PerfField.P95Ms: return "p95";
                case PerfField.Gpu: return "GPU";
                case PerfField.Ram: return "内存";
                case PerfField.Heap: return "堆";
                case PerfField.Clock: return "时间";
            }
            return "";
        }

        public static string Desc(PerfField f)
        {
            switch (f)
            {
                case PerfField.Fps: return "当前平均帧率（帧/秒），越高越流畅";
                case PerfField.AvgMs: return "平均每帧耗时（毫秒），越小越流畅";
                case PerfField.LowFps: return "窗口内最慢 1% 帧的平均帧率，越低代表卡顿越明显";
                case PerfField.P95Ms: return "95% 的帧耗时都在这个值以下（毫秒）";
                case PerfField.Gpu: return "显卡 3D 渲染引擎的利用率（百分比）";
                case PerfField.Ram: return "游戏进程占用的物理内存（RSS，单位 GB）";
                case PerfField.Heap: return ".NET 托管堆（GC 堆）占用，稳定不涨才是健康";
                case PerfField.Clock: return "当前系统时间（时:分:秒）";
            }
            return "";
        }

        public static bool IsOn(PerfField f)
        {
            switch (f)
            {
                case PerfField.Fps: return HubCfg.PerfShowFps;
                case PerfField.AvgMs: return HubCfg.PerfShowAvgMs;
                case PerfField.LowFps: return HubCfg.PerfShowLowFps;
                case PerfField.P95Ms: return HubCfg.PerfShowP95Ms;
                case PerfField.Gpu: return HubCfg.PerfShowGpu;
                case PerfField.Ram: return HubCfg.PerfShowRam;
                case PerfField.Heap: return HubCfg.PerfShowHeap;
                case PerfField.Clock: return HubCfg.PerfShowClock;
            }
            return false;
        }

        public static void SetOn(PerfField f, bool v)
        {
            switch (f)
            {
                case PerfField.Fps: HubCfg.PerfShowFps = v; break;
                case PerfField.AvgMs: HubCfg.PerfShowAvgMs = v; break;
                case PerfField.LowFps: HubCfg.PerfShowLowFps = v; break;
                case PerfField.P95Ms: HubCfg.PerfShowP95Ms = v; break;
                case PerfField.Gpu: HubCfg.PerfShowGpu = v; break;
                case PerfField.Ram: HubCfg.PerfShowRam = v; break;
                case PerfField.Heap: HubCfg.PerfShowHeap = v; break;
                case PerfField.Clock: HubCfg.PerfShowClock = v; break;
            }
        }

        // 单个指标的「值」字符串（已经过单位换算，不含标签）
        public static string Value(PerfField f)
        {
            switch (f)
            {
                case PerfField.Fps: return PerfStats.Fps.ToString("F1", CultureInfo.InvariantCulture);
                case PerfField.AvgMs: return PerfStats.AvgMs.ToString("F1", CultureInfo.InvariantCulture) + "ms";
                case PerfField.LowFps: return PerfStats.LowFps.ToString("F1", CultureInfo.InvariantCulture);
                case PerfField.P95Ms: return PerfStats.P95Ms.ToString("F0", CultureInfo.InvariantCulture) + "ms";
                case PerfField.Gpu:
                    float g = GpuUsage.Get();
                    return g < 0f ? "--" : g.ToString("F0", CultureInfo.InvariantCulture) + "%";
                case PerfField.Ram:
                    return FormatGb(PerfStats.RamMb / 1024f);
                case PerfField.Heap:
                    return FormatMem(PerfStats.HeapMb);
                case PerfField.Clock:
                    return PerfStats.Clock;
            }
            return "";
        }

        // 只拼勾选项，生成单行 overlay 文本；全关时返回空串
        public static string BuildText()
        {
            StringBuilder sb = new StringBuilder(64);
            for (int i = 0; i < All.Length; i++)
            {
                PerfField f = All[i];
                if (!IsOn(f)) continue;
                if (sb.Length > 0) sb.Append("   ");
                sb.Append(Label(f)).Append(' ').Append(Value(f));
            }
            return sb.ToString();
        }

        private static string FormatGb(float gb)
        {
            if (gb < 0f) return "--";
            if (gb >= 10f) return gb.ToString("F0", CultureInfo.InvariantCulture) + "GB";
            return gb.ToString("F1", CultureInfo.InvariantCulture) + "GB";
        }

        private static string FormatMem(float mb)
        {
            if (mb < 0f) return "--";
            if (mb >= 1024f) return (mb / 1024f).ToString("F1", CultureInfo.InvariantCulture) + "GB";
            return mb.ToString("F0", CultureInfo.InvariantCulture) + "MB";
        }
    }
}