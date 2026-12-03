namespace XinStorageNet
{
    /// <summary>可离线验证的容器结构与服务范围判据，不涉及箱子所有者或访问权限。</summary>
    internal static class SnChestRules
    {
        /// <summary>
        /// 只区分固定方块储物与实体自带储物。bPlayerStorage 是储物行为标志，不是玩家归属证明。
        /// 丧尸/载具等实体容器的 entityId 由引擎绑定为正数，即使 bPlayerStorage 异常为真也不可通过。
        /// 锁箱还要通过引擎自带的玩家放置标记，不能把“有锁”当成归属证明。
        /// </summary>
        internal static bool IsFixedPlayerStorage(int entityId, bool bPlayerStorage, bool isPlayerPlaced = true)
        {
            return entityId == -1 && bPlayerStorage && isPlayerPlaced;
        }

        /// <summary>挂签服务范围：有有效领地快照，且目标坐标未越界。</summary>
        internal static bool IsInServiceZone(bool hasClaim, ZoneState zone)
        {
            return hasClaim && zone != ZoneState.OutOfRange;
        }

        /// <summary>
        /// 给定 TE 暴露的三要素，算出「视作玩家放置」的判定。
        /// 引擎自身从不把 bPlayerPlaced 置为 true（全库仅构造函数 false 与存档读取两处赋值），
        /// 玩家在放置补丁安装前放置的旧箱子该字段持久化为 false。
        /// 真正的权威信号是 bPlayerStorage（引擎对玩家放置的储物方块置 true），
        /// 故 secure 箱子即使 bPlayerPlaced 缺失，只要 bPlayerStorage 为真仍视为玩家放置——
        /// 避免「旧箱子按钮消失、点不了挂签」的回归。非 secure 箱（普通储物箱）天然视为玩家放置。
        /// </summary>
        internal static bool IsPlayerPlacedConsidered(bool isSecure, bool bPlayerPlaced, bool bPlayerStorage)
        {
            return !isSecure || bPlayerPlaced || bPlayerStorage;
        }
    }
}
