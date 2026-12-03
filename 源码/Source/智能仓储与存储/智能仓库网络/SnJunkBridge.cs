using System;
using System.Reflection;

namespace XinStorageNet
{
    /// <summary>
    /// 「标记为垃圾」查询桥（v1.3.4）。
    ///
    /// 需求（用户 2026-11-14）：「ALT+D 将物品移入智能仓储中，已标记为垃圾的物品不要移入」。
    /// 垃圾标记存在商人一键出售模组（03-002_TraderQuickSell.dll）里的 JunkStore：
    ///   internal static class JunkStore { internal static bool IsJunk(string itemName) { ... } }
    /// 它是 internal 且跨程序集 —— 无法直接引用，只能反射调用（与 Hub 调 StorageNetApi 同一套路）。
    ///
    /// 失败策略：找不到类型/方法时一律返回 false（= 不跳过），也就是退回旧行为（全部倾倒），
    /// 并只 WARN 一次，不让一个可选功能拖垮整个倾倒流程。
    /// </summary>
    internal static class SnJunkBridge
    {
        static Type _type;
        static MethodInfo _isJunk;
        static bool _resolved;
        static bool _warned;

        static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _type = Type.GetType("JunkStore, TraderQuickSell", false);
                if (_type == null)
                {
                    // 兜底：按类型名在已加载程序集里找（装配名可能因加载顺序不同）
                    Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < asms.Length; i++)
                    {
                        try
                        {
                            Type t = asms[i].GetType("JunkStore", false);
                            if (t != null) { _type = t; break; }
                        }
                        catch { }
                    }
                }
                if (_type != null)
                    _isJunk = _type.GetMethod("IsJunk",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                        null, new Type[] { typeof(string) }, null);
                if (_isJunk == null && !_warned)
                {
                    _warned = true;
                    SnLog.Warn("未找到 JunkStore.IsJunk（一键出售模组未装或版本不同）—— 垃圾桶过滤不生效，按旧行为全部倾倒。");
                }
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    SnLog.Warn("垃圾标记查询初始化失败：" + e.Message);
                }
            }
        }

        /// <summary>该物品是否被玩家标记为垃圾。查询失败一律 false（不跳过）。</summary>
        internal static bool IsJunk(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return false;
            Resolve();
            if (_isJunk == null) return false;
            try
            {
                object r = _isJunk.Invoke(null, new object[] { itemName });
                return r is bool && (bool)r;
            }
            catch { return false; }
        }
    }
}
