using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 挂签 / 改签 / 清除的执行体。
    /// v1.2.0 起挂签位置有硬门槛（与 v1.0.x 的「领地外也允许挂、只是不参与」相反，按用户 2026-10-29 定的规则收紧）：
    ///   箱子必须是「玩家固定储物箱」，并且落在玩家自己的土地征用保护区（LCB）内。
    /// 同时仍复用原版访问权限 —— 队友锁住的箱子绝不能挂。
    /// </summary>
    internal static class AssignService
    {
        internal const int Ok = 0;
        internal const int ErrNoChest = 1;
        internal const int ErrNotStorage = 2;
        internal const int ErrLocked = 3;
        internal const int ErrBadTag = 4;
        internal const int ErrNoPlayer = 5;
        /// <summary>v1.2.0：不在 LCB 保护区内 / 玩家没有任何 LCB。</summary>
        internal const int ErrOutOfClaim = 6;

        internal static int Apply(World world, EntityPlayer player, Vector3i pos, int tagIndex)
        {
            if (world == null || player == null) return ErrNoPlayer;

            // v1.2.0：双重闸门 —— ① 玩家固定储物箱（类型，v1.1.33 已修）② 在自己的 LCB 保护区内（本次新增）。
            // 写操作走 CheckFresh：现场 Build 领地快照，不吃 2 秒缓存。
            TileEntityLootContainer loot;
            SnChestGate gate = SnContainers.CheckFresh(world, player, pos, out loot);
            if (gate != SnChestGate.Ok)
            {
                int code;
                if (gate == SnChestGate.NotChest) code = ErrNoChest;
                else if (gate == SnChestGate.NotStorage) code = ErrNotStorage;
                else if (gate == SnChestGate.OutOfClaim || gate == SnChestGate.NoClaim) code = ErrOutOfClaim;
                else code = ErrNoChest;
                // 日志必须带坐标与原因（验收项 1）：坐标一眼能对上箱子，原因一眼能知道该去放 LCB 还是别挂这儿。
                SnLog.Info("挂签失败：" + SnContainers.Reason(gate) + " " + pos.ToString()
                    + "（LCB " + ClaimCount(player) + " 块，服务半径 " + ClaimZone.HalfExtent + " 格）");
                return code;
            }
            if (!CanAssign(loot, player))
            {
                SnLog.Info("挂签失败：无权访问（锁） " + pos.ToString());
                return ErrLocked;
            }

            if (tagIndex < 0)
            {
                ChestTagRegistry.RemoveIfGeneration(pos, (uint)loot.worldTimeTouched);
                SnLog.Info("清除标签 " + pos.ToString() + "（当前网络 " + ChestTagRegistry.Count + " 箱）");
                return Ok;
            }

            SnTagDef def = TagCatalog.At(tagIndex);
            if (def == null) return ErrBadTag;
            ChestTagRegistry.Set(pos, def.Id);
            SnLog.Info("挂签 " + pos.ToString() + " = " + def.Id + "（当前网络 " + ChestTagRegistry.Count + " 箱）");
            return Ok;
        }

        /// <summary>
        /// 能不能给这个箱子上锁/改签。
        ///
        /// v1.0.4 新增这层壳的原因：本地权威模式下 Apply 的调用方从「服务端拿到 Sender 的玩家」
        /// 变成了「本地 GetPrimaryPlayer()」。刚进世界那一刻 persistentPlayers 可能还没建好，
        /// SnPlayers.GetId 会返回 null，而 ChestIndex.CanAccess(null uid) 走到
        /// `lockable.IsUserAllowed(null)` 会抛异常、被 catch 成 false ⇒ 一律判「已锁定」，
        /// 表现为「点标签没反应，日志说无权访问」。
        /// 所以 uid 拿不到时退化为「只要箱子没上锁就放行」——总比把自己箱子判成别人的锁好。
        /// 服务端模式下 uid 正常，走的是和以前完全一样的 CanAccess，行为零变化。
        /// </summary>
        /// <summary>玩家名下 LCB 数量（只用于失败日志，读不到就给 -1）。</summary>
        private static int ClaimCount(EntityPlayer player)
        {
            try
            {
                var list = ClaimZone.GetClaims(SnPlayers.GetPpd(player));
                return list == null ? 0 : list.Count;
            }
            catch { return -1; }
        }

        private static bool CanAssign(TileEntityLootContainer loot, EntityPlayer player)
        {
            if (loot == null) return false;
            PlatformUserIdentifierAbs uid = null;
            try { uid = SnPlayers.GetId(player); } catch { uid = null; }
            if (uid != null) return ChestIndex.CanAccess(loot, uid);

            try
            {
                var lockable = loot as ILockable;
                return lockable == null || !lockable.IsLocked();
            }
            catch
            {
                return false;
            }
        }
    }
}
