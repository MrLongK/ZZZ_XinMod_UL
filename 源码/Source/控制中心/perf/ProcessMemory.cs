// 进程内存（RSS / 工作集）采集。
// 为什么不用 System.Diagnostics.Process.GetCurrentProcess().WorkingSet64：
//   在 7DTD 的 Unity Mono 环境下，它返回 0（或被裁剪抛异常），导致帧率条「内存」一直显示 0.0GB。
//   这里改用 Windows 原生 API GetProcessMemoryInfo —— 这正是游戏引擎自己打日志
//   「RSS: 18704.5MB」所用的同一套机制，稳定可靠。读取失败再兜底 Environment.WorkingSet。
using System;
using System.Runtime.InteropServices;

namespace Hub.Perf
{
    internal static class ProcessMemory
    {
        // 与 Win32 PROCESS_MEMORY_COUNTERS 一致（x64 = 72 字节）
        [StructLayout(LayoutKind.Sequential)]
        private struct Counters
        {
            public uint cb;
            public uint PageFaultCount;
            public ulong PeakWorkingSetSize;
            public ulong WorkingSetSize;      // 当前工作集 = RSS（物理内存占用）
            public ulong QuotaPeakPagedPoolUsage;
            public ulong QuotaPagedPoolUsage;
            public ulong QuotaPeakNonPagedPoolUsage;
            public ulong QuotaNonPagedPoolUsage;
            public ulong PagefileUsage;
            public ulong PeakPagefileUsage;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr hProcess, ref Counters counters, uint size);

        /// <summary>当前进程工作集（RSS），单位 MB；读取失败返回 0。</summary>
        internal static float RssMb()
        {
            // 首选：Windows 原生 GetProcessMemoryInfo（与游戏引擎同源）
            try
            {
                Counters c = new Counters();
                c.cb = (uint)Marshal.SizeOf(typeof(Counters));
                if (GetProcessMemoryInfo(GetCurrentProcess(), ref c, c.cb) && c.WorkingSetSize > 0)
                    return c.WorkingSetSize / 1048576f;
            }
            catch (Exception) { }
            // 兜底：Environment.WorkingSet（同样封装 Windows API）
            try { return Environment.WorkingSet / 1048576f; } catch (Exception) { }
            return 0f;
        }
    }
}