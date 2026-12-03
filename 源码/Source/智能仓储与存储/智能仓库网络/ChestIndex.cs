using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>一个挂签箱的即时快照（搜索窗一行 / 倾倒候选）。</summary>
    internal sealed class ChestInfo
    {
        internal Vector3i Pos;
        internal string TagId;
        internal SnTagDef Tag;
        internal TileEntityLootContainer Te;
        internal ZoneState Zone;
        internal bool Loaded;
        internal bool Locked;
        internal bool Accessible;   // 按原版锁/权限判定，当前玩家能不能动它
        internal int UsedSlots;
        internal int Capacity;
        internal float Distance;

        internal bool InRange { get { return Zone != ZoneState.OutOfRange; } }
    }

    /// <summary>
    /// 挂签箱索引与权限判定。
    /// 权限一律复用原版 ILockable 语义：未锁=谁都能动；已锁=只有 owner 或 allowedUserIds 能动。
    /// 队友锁箱因此天然判定为不可访问，绝不触碰。
    /// </summary>
    internal static class ChestIndex
    {
        /// <summary>越界挂签逐条日志的上限（一次扫描刷满屏没有意义，总数另有一行汇总）。</summary>
        private const int OutZoneLogCap = 10;
        /// <summary>
        /// 扫描当前所有挂签箱。worldPos 用于算距离（传玩家坐标）。
        /// pruneInvalid=true 时顺手把「区块已加载但箱子没了」的条目清掉。
        /// </summary>
        internal static List<ChestInfo> Scan(World world, ZoneContext ctx, EntityPlayer player, Vector3 worldPos, bool pruneInvalid)
        {
            var list = new List<ChestInfo>(32);
            if (world == null || player == null) return list;
            ChestTagRegistry.EnsureLoaded();

            PlatformUserIdentifierAbs uid = null;
            uid = SnPlayers.GetId(player);

            List<Vector3i> positions = ChestTagRegistry.SnapshotPositions();
            // 扫描会清理失效条目，不能把读取时可能已经变化的字典值重复用于路由。
            Dictionary<Vector3i, uint> scannedGenerations = new Dictionary<Vector3i, uint>();
            List<Vector3i> dead = null;
            List<Vector3i> outZone = null;      // v1.2.0：已挂签但不在 LCB 保护区内
            int outZoneLogged = 0;

            for (int i = 0; i < positions.Count; i++)
            {
                Vector3i pos = positions[i];
                string tag = ChestTagRegistry.Get(pos);
                if (string.IsNullOrEmpty(tag)) continue;
                SnTagDef def = TagCatalog.Find(tag);
                if (def == null) continue;

                var info = new ChestInfo();
                info.Pos = pos;
                info.TagId = def.Id;
                info.Tag = def;

                TileEntity rawTe = null;
                try { rawTe = world.GetTileEntity(pos); } catch { rawTe = null; }
                bool chunkLoaded = IsChunkLoaded(world, pos);

                // v1.2.0：统一闸门 = 类型 + 位置（LCB 保护区），沿用本次扫描的领地快照。
                // 坐标上不是网络箱分四种情况：
                //   ① 区块没加载 / 箱子还没实例化 → 保留，等加载后再判；
                //   ② 区块已加载但目标是工作台 / POI 容器 / 载具储物，或箱子真没了
                //      → 脏数据，清签（顺带清掉旧版本误挂在工作站上的标签）；
                //   ③ 玩家有 LCB、箱子也是玩家固定箱，但箱子不在保护区里 → 越界挂签，清签并打日志；
                //   ④ 玩家一块 LCB 都没有 → 判不了，保留（等玩家放下 LCB 后再清算）。
                TileEntityLootContainer te;
                SnChestGate gate = SnContainers.Check(world, ctx, player, pos, out te);
                // 类型检查成功时也要保存世代；清理 NotStorage/OutOfClaim 必须按同一世代删除。
                if (te != null) scannedGenerations[pos] = (uint)te.worldTimeTouched;
                if (gate != SnChestGate.Ok)
                {
                    if (pruneInvalid && chunkLoaded)
                    {
                        if (gate == SnChestGate.OutOfClaim)
                        {
                            if (outZone == null) outZone = new List<Vector3i>();
                            outZone.Add(pos);
                            if (outZoneLogged < OutZoneLogCap)
                            {
                                outZoneLogged++;
                                SnLog.Info("清理越界挂签（箱子不在土地征用保护区，半径 "
                                    + HalfOf(ctx) + " 格）: " + pos.ToString() + " 标签=" + info.TagId);
                            }
                        }
                        else if (gate == SnChestGate.NotChest || gate == SnChestGate.NotStorage)
                        {
                            if (dead == null) dead = new List<Vector3i>();
                            dead.Add(pos);
                            if (rawTe != null)
                                SnLog.Info("清理误挂标签（" + SnContainers.Reason(gate) + "）: " + pos.ToString());
                        }
                        else if (gate == SnChestGate.NoClaim && SnLog.Once("chestindex-noclaim"))
                        {
                            SnLog.Warn("未找到任何土地征用块（LCB）：本次不清理越界挂签，放下 LCB 后自动清");
                        }
                    }
                    // 非网络形态（实体储物、POI、工作站、越界）的旧标签不得再进入索引或 UI。
                    continue;
                }
                else
                {
                    string liveTag = ChestTagRegistry.GetFor(te, pos);
                    if (string.IsNullOrEmpty(liveTag) || TagCatalog.Find(liveTag) == null)
                    {
                        // GetFor 已按世代完成清理；不把不匹配的新箱带进索引。
                        continue;
                    }
                    info.TagId = liveTag;
                    info.Tag = TagCatalog.Find(liveTag);
                    scannedGenerations[pos] = (uint)te.worldTimeTouched;
                    info.Loaded = true;
                    info.Te = te;
                    info.Capacity = GetCapacity(te);
                    info.UsedSlots = CountUsedSlots(te);
                    bool locked = false;
                    bool allowed = true;
                    var lockable = te as ILockable;
                    if (lockable != null)
                    {
                        try
                        {
                            locked = lockable.IsLocked();
                            allowed = !locked || lockable.IsUserAllowed(uid);
                        }
                        catch
                        {
                            locked = true;
                            allowed = false;
                        }
                    }
                    info.Locked = locked;
                    info.Accessible = allowed;
                }

                info.Zone = ClaimZone.Check(world, ctx, pos, player);
                if (info.Loaded && info.Te != null)
                {
                    try
                    {
                        info.Distance = Vector3.Distance(worldPos, info.Te.ToWorldCenterPos());
                    }
                    catch
                    {
                        info.Distance = Vector3.Distance(worldPos, new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f));
                    }
                }
                else
                {
                    info.Distance = Vector3.Distance(worldPos, new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f));
                }
                list.Add(info);
            }

            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    uint generation;
                    scannedGenerations.TryGetValue(dead[i], out generation);
                    ChestTagRegistry.RemoveIfGeneration(dead[i], generation);
                }
                ChestTagRegistry.FlushIfDirty();
                SnLog.Info("清理失效挂签 " + dead.Count + " 个（目标已不是玩家固定储物箱）");
            }

            // v1.2.0：越界挂签必须清掉，否则网络里会一直挂着一个永远不参与倾倒的箱子。
            if (outZone != null)
            {
                for (int i = 0; i < outZone.Count; i++)
                    ChestTagRegistry.RemoveIfGeneration(outZone[i], scannedGenerations[outZone[i]]);
                ChestTagRegistry.FlushIfDirty();
                SnLog.Info("清理越界挂签 " + outZone.Count + " 个（不在土地征用保护区，半径 "
                    + HalfOf(ctx) + " 格）"
                    + (outZone.Count > OutZoneLogCap ? "；逐条日志只列前 " + OutZoneLogCap + " 个" : ""));
            }

            list.Sort(CompareByDistance);
            SnLog.Count("扫描挂签箱");
            return list;
        }

        /// <summary>本次判定用的服务半径（无快照时回退实时值）。</summary>
        private static int HalfOf(ZoneContext ctx)
        {
            return (ctx != null && ctx.Half > 0) ? ctx.Half : ClaimZone.HalfExtent;
        }

        private static int CompareByDistance(ChestInfo a, ChestInfo b)
        {
            return a.Distance.CompareTo(b.Distance);
        }

        internal static bool IsChunkLoaded(World world, Vector3i pos)
        {
            try { return world.GetChunkFromWorldPos(pos) != null; }
            catch { return false; }
        }

        internal static int GetCapacity(TileEntityLootContainer te)
        {
            if (te == null) return 0;
            try
            {
                ItemStack[] arr = te.items;
                return arr == null ? 0 : arr.Length;
            }
            catch { return 0; }
        }

        internal static int CountUsedSlots(TileEntityLootContainer te)
        {
            if (te == null) return 0;
            try
            {
                ItemStack[] arr = te.items;
                if (arr == null) return 0;
                int n = 0;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] != null && !arr[i].IsEmpty()) n++;
                }
                return n;
            }
            catch { return 0; }
        }

        /// <summary>服务端第一道闸门：这个箱子当前能不能被动。</summary>
        internal static bool CanAccess(TileEntityLootContainer te, PlatformUserIdentifierAbs uid)
        {
            if (te == null) return false;
            var lockable = te as ILockable;
            if (lockable == null) return true;
            try
            {
                if (!lockable.IsLocked()) return true;
                return lockable.IsUserAllowed(uid);
            }
            catch
            {
                return false;
            }
        }
    }
}
