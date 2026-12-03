namespace XinStorageNet
{
    /// <summary>
    /// 本地执行网关。
    ///
    /// 本模组**纯客户端运行**：所有动作（倾倒 / 取出 / 错位纠正 / 挂签）一律本地直接执行，
    /// 不发任何网络包，也不依赖 NetPackageManager 的注册表。
    ///
    /// 历史原因：早先走过「客户端发意图包 → 服务端 ProcessPackage → 回包」的链路，
    /// 但 7DTD 的 NetPackageManager 只在 StartServer() 时按 knownPackageTypes 分配 ID，
    /// 而那张表长度是编译期常量，模组后期新增的包根本挤不进去——
    /// 后果不是抛异常，而是**服务端收到 ID 后查不到类型、静默丢包**。
    /// 现在这条链路整体移除，只保留本地调用。
    /// </summary>
    internal static class SnLocal
    {
        internal static World World()
        {
            try { return GameManager.Instance != null ? GameManager.Instance.World : null; }
            catch { return null; }
        }

        internal static EntityPlayerLocal Player()
        {
            try
            {
                World w = World();
                return w != null ? w.GetPrimaryPlayer() : null;
            }
            catch { return null; }
        }

        /// <summary>世界与主玩家都就绪（本地执行的前置条件）。</summary>
        internal static bool Ready
        {
            get
            {
                World w = World();
                return w != null && w.GetPrimaryPlayer() != null;
            }
        }
    }
}
