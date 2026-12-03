using System;
using System.Collections.Generic;
using System.Globalization;

namespace XinStorageNet
{
    /// <summary>
    /// 日志封装。铁律 8：加载日志 + 生效日志 + 活动日志。
    /// 活动日志按「低频逐条 / 60 秒汇总」两种模式输出，避免刷屏。
    /// </summary>
    internal static class SnLog
    {
        internal const string Key = "STORAGENET";
        internal const string FallbackVersion = "2.14.0";
        private static string s_prefix;

        /// <summary>统一前缀「XinMod_STORAGENET_V&lt;模组版本&gt;」；懒加载并缓存（ModManager 在首次用到时才就绪）。</summary>
        internal static string Prefix
        {
            get
            {
                if (s_prefix != null) return s_prefix;
                s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
                return s_prefix;
            }
        }

        /// <summary>三级兜底：① ModManager ② ModInfo.xml ③ 编译期常量（并告警一行）。</summary>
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
            Log.Warning("「XinMod_" + Key + "_V0.0.0」版本读取失败，回退常量");
            return FallbackVersion;
        }
        private static readonly Dictionary<string, double> s_once = new Dictionary<string, double>();

        // 60 秒汇总用计数器
        private static readonly Dictionary<string, int> s_counters = new Dictionary<string, int>();
        private static double s_lastFlush = 0.0;

        internal static void Info(string msg)
        {
            Log.Out(Prefix + msg);
        }

        internal static void Warn(string msg)
        {
            Log.Warning(Prefix + msg);
        }

        internal static void Err(string msg)
        {
            Log.Error(Prefix + msg);
        }

        /// <summary>同一个 key 只打一次（用于「首次生效」证据）。</summary>
        internal static bool Once(string key)
        {
            if (s_once.ContainsKey(key)) return false;
            s_once[key] = 1.0;
            return true;
        }

        /// <summary>累加计数，由 Flush() 每 60 秒汇总一次。</summary>
        internal static void Count(string key)
        {
            int v;
            if (s_counters.TryGetValue(key, out v)) s_counters[key] = v + 1;
            else s_counters[key] = 1;
        }

        /// <summary>由 Update 钩子调用；未到 60 秒直接返回，零分配。</summary>
        internal static void Flush(double now)
        {
            if (now - s_lastFlush < 60.0) return;
            s_lastFlush = now;
            if (s_counters.Count == 0) return;
            foreach (KeyValuePair<string, int> kv in s_counters)
                Log.Out(Prefix + "[汇总] " + kv.Key + " 60 秒内 " + kv.Value.ToString(CultureInfo.InvariantCulture) + " 次");
            s_counters.Clear();
        }

        internal static void ResetSession()
        {
            s_counters.Clear();
        }
    }
}
