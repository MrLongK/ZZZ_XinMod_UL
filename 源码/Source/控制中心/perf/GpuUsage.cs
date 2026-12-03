// GPU 占用采集：Windows PDH（性能数据助手）查「GPU Engine / Utilization Percentage」。
// 为什么用 PDH：Unity/Mono 没有内置的 GPU 占用 API，这是 mod 内能拿到「真实 GPU 占用」的
// 唯一可靠途径 —— P/Invoke 系统自带的 pdh.dll，不需要额外程序集引用。
// 实例名形如 pid_<pid>_luid_<luid>_phys_<n>_eng_<type>_engtype_<EngineType>，
// 这里只累加「当前进程」 pid 下的 engtype_3D（3D 引擎）利用率，即游戏用到的渲染引擎。
// 查询有 1.5 秒节流：PDH 采集一次要几毫秒，绝不能每帧查。
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Hub.Perf
{
    internal static class GpuUsage
    {
        private const uint PdhFmtDouble = 0x00000200;
        private const uint ErrorSuccess = 0x0;
        private const uint PdhMoreData = 0x800007D2;

        private static IntPtr _query;
        private static IntPtr _counter;
        private static bool _tried;
        private static float _value = -1f;
        private static float _at = -999f;

        // 进程 pid 只取一次（GetCurrentProcess().Id 有开销，别每帧取）
        private static readonly int Pid = System.Diagnostics.Process.GetCurrentProcess().Id;

        [StructLayout(LayoutKind.Sequential)]
        private struct CounterValueDouble
        {
            public uint CStatus;
            public double Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CounterValueItemDouble
        {
            public IntPtr Name;
            public CounterValueDouble FmtValue;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQuery(string szDataSource, IntPtr dwUserData, out IntPtr phQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounter(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr hQuery);

        [DllImport("pdh.dll")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr hCounter, uint dwFormat, ref uint lpdwBufferSize, ref uint lpdwItemCount, IntPtr ItemBuffer);

        /// <summary>返回 GPU 3D 引擎占用百分比；-1 = 尚未就绪/读不到（调用方显示 "--"）。</summary>
        internal static float Get()
        {
            if (!TryInit()) return -1f;
            float now = Time.unscaledTime;
            if (now - _at < 1.5f) return _value;
            _at = now;
            _value = Read();
            return _value;
        }

        private static bool TryInit()
        {
            if (_tried) return _query != IntPtr.Zero;
            _tried = true;
            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out _query) != ErrorSuccess) { _query = IntPtr.Zero; return false; }
                // 英文计数器名，避免中文系统上本地化后的对象名对不上
                if (PdhAddEnglishCounter(_query, "\\GPU Engine(*)\\Utilization Percentage", IntPtr.Zero, out _counter) != ErrorSuccess)
                {
                    _counter = IntPtr.Zero;
                    return false;
                }
                return true;
            }
            catch (Exception)
            {
                _query = IntPtr.Zero;
                _counter = IntPtr.Zero;
                return false;
            }
        }

        private static float Read()
        {
            if (_query == IntPtr.Zero || _counter == IntPtr.Zero) return -1f;
            try
            {
                // 首次/冷数据时 Collect 可能返回 NO_OBJECT —— 返回 0，下次（1.5s 后）再取
                if (PdhCollectQueryData(_query) != ErrorSuccess) return 0f;
                uint size = 0, count = 0;
                uint r = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, IntPtr.Zero);
                if (r != PdhMoreData || size == 0) return 0f;

                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    r = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, buf);
                    if (r != ErrorSuccess) return 0f;

                    string prefix = "pid_" + Pid + "_";
                    int itemSize = Marshal.SizeOf(typeof(CounterValueItemDouble));
                    float total = 0f;
                    int n = 0;
                    for (int i = 0; i < count; i++)
                    {
                        IntPtr p = IntPtr.Add(buf, i * itemSize);
                        CounterValueItemDouble item = (CounterValueItemDouble)Marshal.PtrToStructure(p, typeof(CounterValueItemDouble));
                        string name = Marshal.PtrToStringAnsi(item.Name);
                        if (name == null) continue;
                        if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                        if (name.IndexOf("engtype_3D", StringComparison.Ordinal) < 0) continue;
                        if (item.FmtValue.CStatus != ErrorSuccess) continue;
                        total += (float)item.FmtValue.Value;
                        n++;
                    }
                    return n > 0 ? total : 0f;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch (Exception) { return -1f; }
        }
    }
}