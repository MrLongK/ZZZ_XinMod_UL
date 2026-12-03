using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>坐标相对「玩家服务范围」的归属。</summary>
    internal enum ZoneState
    {
        OutOfRange = 0,
        OwnClaim = 1,
        TeammateClaim = 2
    }

    /// <summary>
    /// 一次操作内固定下来的服务范围快照（自己的 LCB + 可选队友 LCB + 半径）。
    /// 一次 dump / 一次搜索窗刷新只建一次，绝不逐帧重建。
    /// </summary>
    internal sealed class ZoneContext
    {
        internal readonly List<Vector3i> Own = new List<Vector3i>();
        internal readonly List<Vector3i> Ally = new List<Vector3i>();
        internal int Half;
        internal int ClaimSize;

        internal bool HasClaim { get { return Own.Count > 0 || Ally.Count > 0; } }

        /// <summary>粗筛：坐标是否落在任一块 LCB 的方形保护区内（不含有效性校验）。</summary>
        internal bool NearAny(Vector3i pos)
        {
            int h = Half;
            for (int i = 0; i < Own.Count; i++)
            {
                Vector3i c = Own[i];
                if (Math.Abs(pos.x - c.x) <= h && Math.Abs(pos.z - c.z) <= h) return true;
            }
            for (int i = 0; i < Ally.Count; i++)
            {
                Vector3i c = Ally[i];
                if (Math.Abs(pos.x - c.x) <= h && Math.Abs(pos.z - c.z) <= h) return true;
            }
            return false;
        }

        /// <summary>粗筛：只看自己的 LCB。</summary>
        internal bool NearOwn(Vector3i pos)
        {
            int h = Half;
            for (int i = 0; i < Own.Count; i++)
            {
                Vector3i c = Own[i];
                if (Math.Abs(pos.x - c.x) <= h && Math.Abs(pos.z - c.z) <= h) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 土地征用保护区查询。全部走官方 World.GetLandClaimOwner 重载，不自己造判定。
    /// 实证（V2.6 反编译）：
    ///   World.GetLandClaimOwner(Vector3i, PersistentPlayerData)          —— public override，但 GameModeId!=1 时首行 return Self，单机/合作用不了
    ///   World.GetLandClaimOwner(Chunk, Vector3i, PersistentPlayerData, int claimSize, int deadZone, bool forKeystone)
    ///                                                                    —— public（源码 private，IL 已 publicize），内部含 IsLandProtectionValidForPlayer + ACL 判定
    ///   半径 = (GameStats.GetInt(EnumGameStats.LandClaimSize) - 1) / 2    —— 默认 41 → 20 格
    /// 所以这里只用 chunk 重载 + 自己的粗筛，单机 / PvP / 联机语义一致。
    /// </summary>
    internal static class ClaimZone
    {
        internal const int FallbackClaimSize = 41;

        private static int s_claimSize;
        private static double s_lastSizeRead = -1000.0;
        private static bool s_sizeFallbackWarned;
        private static bool s_sizeLogged;
        private const double SizeRefreshInterval = 2.0;

        internal static int ClaimSize
        {
            get
            {
                RefreshSize(false);
                return s_claimSize > 1 ? s_claimSize : FallbackClaimSize;
            }
        }

        internal static int HalfExtent
        {
            get { return (ClaimSize - 1) / 2; }
        }

        /// <summary>世界切换 / 设置变更时清缓存。</summary>
        internal static void Reset()
        {
            s_claimSize = 0;
            s_lastSizeRead = -1000.0;
            s_sizeFallbackWarned = false;
            s_sizeLogged = false;
            InvalidateContext();
        }

        /// <summary>
        /// 重读领地尺寸。force=false 时按 2 秒节流（玩家在游戏内改设置后 2 秒内自动跟随，
        /// 又不是每帧查询）。读不到时回退 41（半径 20）并 WARN。
        /// </summary>
        internal static void RefreshSize(bool force)
        {
            double now = Time.unscaledTimeAsDouble;
            if (!force && s_claimSize > 1 && now - s_lastSizeRead < SizeRefreshInterval) return;
            s_lastSizeRead = now;
            int v = 0;
            try
            {
                v = GameStats.GetInt(EnumGameStats.LandClaimSize);
            }
            catch (Exception e)
            {
                if (!s_sizeFallbackWarned)
                {
                    s_sizeFallbackWarned = true;
                    SnLog.Warn("读取 LandClaimSize 失败（" + e.GetType().Name + "），回退默认 41 → 半径 20 格");
                }
            }
            if (v <= 1)
            {
                if (!s_sizeFallbackWarned)
                {
                    s_sizeFallbackWarned = true;
                    SnLog.Warn("LandClaimSize 读到无效值 " + v + "，回退默认 41 → 半径 20 格");
                }
                v = FallbackClaimSize;
            }
            if (v != s_claimSize)
            {
                s_claimSize = v;
                SnLog.Info("领地尺寸 = " + v + " → 服务半径 " + ((v - 1) / 2) + " 格");
                s_sizeLogged = true;
            }
            else if (!s_sizeLogged)
            {
                s_sizeLogged = true;
                SnLog.Info("领地尺寸 = " + v + " → 服务半径 " + ((v - 1) / 2) + " 格");
            }
        }

        /// <summary>
        /// 取玩家的 LCB 坐标列表（含主 LCB 与所有副 LCB）。无 LCB 时返回空列表。
        /// </summary>
        internal static List<Vector3i> GetClaims(PersistentPlayerData ppd)
        {
            var list = new List<Vector3i>();
            if (ppd == null) return list;
            try
            {
                List<Vector3i> blocks = ppd.GetLandProtectionBlocks();
                if (blocks == null) return list;
                for (int i = 0; i < blocks.Count; i++) list.Add(blocks[i]);
            }
            catch (Exception e)
            {
                SnLog.Err("读取玩家 LCB 列表失败: " + e.Message);
            }
            return list;
        }

        /// <summary>
        /// 建立一次服务范围快照。player 为空或没有任何 LCB 时返回 HasClaim=false 的上下文。
        /// </summary>
        internal static ZoneContext Build(World world, EntityPlayer player)
        {
            var ctx = new ZoneContext();
            RefreshSize(false);
            ctx.Half = (ClaimSize - 1) / 2;
            ctx.ClaimSize = ClaimSize;
            if (world == null || player == null) return ctx;

            PersistentPlayerData ppd = SnPlayers.GetPpd(player);
            if (ppd == null) return ctx;

            ctx.Own.AddRange(GetClaims(ppd));

            if (SnCfg.IncludeTeammateClaims)
            {
                try
                {
                    PersistentPlayerList pl = SnPlayers.GetList();
                    if (pl != null && pl.Players != null && ppd.ACL != null)
                    {
                        foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> kv in pl.Players)
                        {
                            PersistentPlayerData other = kv.Value;
                            if (other == null || ReferenceEquals(other, ppd)) continue;
                            if (other.PrimaryId == null || !ppd.ACL.Contains(other.PrimaryId)) continue;
                            List<Vector3i> blocks = other.GetLandProtectionBlocks();
                            if (blocks == null) continue;
                            for (int i = 0; i < blocks.Count; i++)
                                if (!ctx.Ally.Contains(blocks[i])) ctx.Ally.Add(blocks[i]);
                        }
                    }
                }
                catch (Exception e)
                {
                    SnLog.Warn("收集队友 LCB 失败（不影响自身领地）: " + e.Message);
                }
            }
            return ctx;
        }

        /// <summary>
        /// 官方归属判定（单机 / PvP / 联机一致）。relative 传玩家自己的 ppd，返回 Self 才是「自己的领地」。
        /// 内部先按 LCB 粗筛，粗筛不过直接 None，避免对领地外坐标做 chunk 扫描。
        /// </summary>
        internal static EnumLandClaimOwner OwnerAt(World world, ZoneContext ctx, Vector3i pos, PersistentPlayerData relative)
        {
            if (world == null || ctx == null) return EnumLandClaimOwner.None;
            if (!ctx.NearAny(pos)) return EnumLandClaimOwner.None;
            try
            {
                bool inTrader;
                try { inTrader = world.IsWithinTraderArea(pos); }
                catch { inTrader = false; }
                if (inTrader) return EnumLandClaimOwner.None;

                int size = ctx.ClaimSize > 1 ? ctx.ClaimSize : ClaimSize;
                int half = (size - 1) / 2;
                int span = size / 16 + 1;
                var seen = new List<Chunk>(8);
                for (int i = -span; i <= span; i++)
                {
                    int x = pos.x + i * 16;
                    for (int j = -span; j <= span; j++)
                    {
                        int z = pos.z + j * 16;
                        Chunk chunk;
                        try { chunk = world.GetChunkFromWorldPos(new Vector3i(x, pos.y, z)) as Chunk; }
                        catch { chunk = null; }
                        if (chunk == null || seen.Contains(chunk)) continue;
                        seen.Add(chunk);
                        EnumLandClaimOwner owner = world.GetLandClaimOwner(chunk, pos, relative, half, half, false);
                        if (owner != EnumLandClaimOwner.None) return owner;
                    }
                }
            }
            catch (Exception e)
            {
                if (SnLog.Once("ownerat")) SnLog.Err("领地判定异常: " + e.Message + "\n" + e.StackTrace);
            }
            return EnumLandClaimOwner.None;
        }

        /// <summary>某个坐标是否在玩家服务范围内。</summary>
        internal static ZoneState Check(World world, ZoneContext ctx, Vector3i pos, EntityPlayer player)
        {
            if (ctx == null || !ctx.HasClaim) return ZoneState.OutOfRange;
            if (!ctx.NearAny(pos)) return ZoneState.OutOfRange;
            PersistentPlayerData ppd = SnPlayers.GetPpd(player);
            EnumLandClaimOwner owner = OwnerAt(world, ctx, pos, ppd);
            if (owner == EnumLandClaimOwner.Self) return ZoneState.OwnClaim;
            if (owner == EnumLandClaimOwner.Ally) return ZoneState.TeammateClaim;
            return ZoneState.OutOfRange;
        }

        /// <summary>玩家本人是否站在自己的 LCB 保护区内（一键倾倒的前置条件）。</summary>
        internal static bool PlayerInZone(World world, ZoneContext ctx, EntityPlayer player)
        {
            if (ctx == null || world == null || player == null) return false;
            if (!ctx.HasClaim) return false;
            Vector3i pos;
            try { pos = player.GetBlockPosition(); }
            catch { return false; }
            if (!ctx.NearAny(pos)) return false;
            PersistentPlayerData ppd = SnPlayers.GetPpd(player);
            return OwnerAt(world, ctx, pos, ppd) != EnumLandClaimOwner.None;
        }

        // ===== v1.2.0：共享领地快照 + 短 TTL 记忆 =====
        // 为什么需要：挂签闸门现在把「箱子在不在 LCB 内」也算进去了，准星 HUD 与容器窗按钮显隐
        // 每次刷新都会问一次「这个坐标在不在保护区」。Build() 每次都要读 ppd.GetLandProtectionBlocks()
        // 再遍历 ACL，直接扔进每帧路径会白烧 CPU —— 所以做两层缓存：
        //   ① Build 结果缓存 2 秒（世界或玩家变了立即重建）；
        //   ② 单坐标判定结果缓存 0.15 秒（准星盯着同一个方块时不会重复做 chunk 扫描）。
        // 写操作（挂签 / 清签）不吃缓存，走 Build 现场算 —— 否则「刚放下 LCB 立刻挂签」会被判越界。

        private static ZoneContext s_ctx;
        private static World s_ctxWorld;
        private static EntityPlayer s_ctxPlayer;
        private static double s_ctxAt = -1000.0;
        private const double CtxTtl = 2.0;

        private static Vector3i s_memoPos;
        private static ZoneState s_memoState;
        private static World s_memoWorld;
        private static EntityPlayer s_memoPlayer;
        private static PersistentPlayerData s_memoPpd;
        private static ZoneContext s_memoContext;
        private static double s_memoAt = -1000.0;
        private const double MemoTtl = 0.15;

        /// <summary>丢掉共享快照与记忆结果（换世界 / 换玩家 / LCB 增删时调用）。</summary>
        internal static void InvalidateContext()
        {
            s_ctx = null;
            s_ctxWorld = null;
            s_ctxPlayer = null;
            s_ctxAt = -1000.0;
            s_memoAt = -1000.0;
            s_memoWorld = null;
            s_memoPlayer = null;
            s_memoPpd = null;
            s_memoContext = null;
        }

        /// <summary>缓存的领地快照（只读路径用）。世界或玩家变了立即重建。</summary>
        internal static ZoneContext Context(World world, EntityPlayer player)
        {
            double now = Time.unscaledTimeAsDouble;
            if (s_ctx != null
                && ReferenceEquals(world, s_ctxWorld)
                && ReferenceEquals(player, s_ctxPlayer)
                && now - s_ctxAt < CtxTtl)
                return s_ctx;
            s_ctxWorld = world;
            s_ctxPlayer = player;
            s_ctxAt = now;
            s_ctx = Build(world, player);
            s_memoAt = -1000.0;
            return s_ctx;
        }

        /// <summary>玩家当前是否至少有一块 LCB（据缓存快照）。</summary>
        internal static bool HasClaims(World world, EntityPlayer player)
        {
            ZoneContext c = Context(world, player);
            return c != null && c.HasClaim;
        }

        /// <summary>带 0.15 秒记忆的归属判定（准星 HUD 等高频只读路径专用）。</summary>
        internal static ZoneState CheckCached(World world, EntityPlayer player, Vector3i pos)
        {
            double now = Time.unscaledTimeAsDouble;
            ZoneContext ctx = Context(world, player);
            PersistentPlayerData ppd = SnPlayers.GetPpd(player);
            if (now - s_memoAt < MemoTtl
                && ReferenceEquals(world, s_memoWorld)
                && ReferenceEquals(player, s_memoPlayer)
                && ReferenceEquals(ctx, s_memoContext)
                && ReferenceEquals(ppd, s_memoPpd)
                && s_memoPos.x == pos.x && s_memoPos.y == pos.y && s_memoPos.z == pos.z)
                return s_memoState;
            ZoneState st = Check(world, ctx, pos, player);
            s_memoPos = pos;
            s_memoState = st;
            s_memoWorld = world;
            s_memoPlayer = player;
            s_memoPpd = ppd;
            s_memoContext = ctx;
            s_memoAt = now;
            return st;
        }
    }
}
