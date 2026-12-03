using System;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;

namespace XinJunkSeed
{
    /// <summary>
    /// 一次性把「真实生活物品」(ZZZ_RealLifeItems 的 126 件) 播进现成的垃圾标记机制（JunkStore）。
    /// 只写标记数据，不碰 items/loot/recipes 表结构；per-save 哨兵保证「只自动标一次」，之后尊重玩家手动取消。
    /// </summary>
    [BepInPlugin("dsh.xinjunkseed", "XinJunkSeed", "1.0.0")]
    public class XinJunkSeedPlugin : BaseUnityPlugin
    {
        internal const string Version = "1.0.0";
        internal const string SeedTag = "reallife126_v1";
        internal const string ListFileName = "xin_junkseed_reallife.txt";
        internal const string SentinelFileName = "zz_xin_junkseed_reallife.done";

        static bool _done;
        static bool _warnedResolve;
        static bool _loggedSkip;
        static Type _storeType;
        static MethodInfo _isJunk;
        static MethodInfo _toggle;

        void Awake()
        {
            Logger.LogInfo("[JunkSeed] v" + Version + " 已加载：一次性播种「真实生活物品」垃圾标记（名单=Config/" + ListFileName + "，哨兵=<存档>/" + SentinelFileName + "，标签=" + SeedTag + "）");
        }

        void Update()
        {
            if (_done) return;
            try { Tick(); }
            catch (Exception e)
            {
                _done = true;
                Logger.LogWarning("[JunkSeed] 播种异常，本次放弃：" + e.Message);
            }
        }

        void Tick()
        {
            string dir = SaveDir();
            if (string.IsNullOrEmpty(dir)) return;

            if (!Resolve())
            {
                if (!_warnedResolve)
                {
                    _warnedResolve = true;
                    Logger.LogWarning("[JunkSeed] 未找到 JunkStore（一键出售模组未装或版本不同）—— 本次不播种，下次进世界再试。");
                }
                _done = true;
                return;
            }

            string sentinel = Path.Combine(dir, SentinelFileName);
            if (File.Exists(sentinel))
            {
                _done = true;
                if (!_loggedSkip)
                {
                    _loggedSkip = true;
                    string prev = "";
                    try { prev = File.ReadAllText(sentinel, Encoding.UTF8).Trim(); } catch { }
                    Logger.LogInfo("[JunkSeed] 跳过播种：哨兵已存在（" + prev.Replace("\n", " ") + "）—— 尊重玩家手动取消，不再重复标记。");
                }
                return;
            }

            string listPath = Path.Combine(ModRoot(), "Config", ListFileName);
            if (!File.Exists(listPath))
            {
                _done = true;
                Logger.LogError("[JunkSeed] 找不到名单文件：" + listPath + " —— 本次不播种。");
                return;
            }

            string[] lines = File.ReadAllLines(listPath, Encoding.UTF8);
            int read = 0, added = 0, already = 0, failed = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string n = lines[i] == null ? "" : lines[i].Trim();
                if (n.Length == 0 || n.StartsWith("#")) continue;
                read++;
                try
                {
                    object j = _isJunk.Invoke(null, new object[] { n });
                    if (j is bool && (bool)j) { already++; continue; }
                    _toggle.Invoke(null, new object[] { n });
                    added++;
                }
                catch (Exception e)
                {
                    failed++;
                    Logger.LogWarning("[JunkSeed] 标记失败 " + n + "：" + e.Message);
                }
            }

            try
            {
                string body = SeedTag + "\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\nadded=" + added + " already=" + already + " failed=" + failed + " read=" + read + "\n";
                File.WriteAllText(sentinel, body, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Logger.LogWarning("[JunkSeed] 写哨兵失败：" + e.Message);
            }

            _done = true;
            Logger.LogInfo("[JunkSeed] 已生效：首次播种垃圾标记 —— 名单 " + read + " 项，新标记 " + added + " 项，已存在跳过 " + already + " 项，失败 " + failed + " 项（哨兵=" + sentinel + "）");
        }

        static string SaveDir()
        {
            try
            {
                string d = GameIO.GetSaveGameDir();
                if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) return null;
                return d;
            }
            catch { return null; }
        }

        static string ModRoot()
        {
            string here = Assembly.GetExecutingAssembly().Location;
            string plugins = Path.GetDirectoryName(here);
            return Path.GetFullPath(Path.Combine(plugins, ".."));
        }

        static bool Resolve()
        {
            if (_isJunk != null && _toggle != null) return true;
            try
            {
                _storeType = Type.GetType("JunkStore, TraderQuickSell", false);
                if (_storeType == null)
                {
                    Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < asms.Length; i++)
                    {
                        try
                        {
                            Type t = asms[i].GetType("JunkStore", false);
                            if (t != null) { _storeType = t; break; }
                        }
                        catch { }
                    }
                }
                if (_storeType == null) return false;
                if (_isJunk == null)
                    _isJunk = _storeType.GetMethod("IsJunk", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(string) }, null);
                if (_toggle == null)
                    _toggle = _storeType.GetMethod("Toggle", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(string) }, null);
                return _isJunk != null && _toggle != null;
            }
            catch { return false; }
        }
    }
}