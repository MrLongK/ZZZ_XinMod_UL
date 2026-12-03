using System;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>「这个坐标能不能当仓库网络箱」的判定结果（带原因，供日志用）。</summary>
    internal enum SnChestGate
    {
        Ok = 0,
        NoWorld = 1,      // 世界 / 玩家还没就绪
        NotChest = 2,     // 坐标上根本不是储物箱
        NotStorage = 3,   // 是储物，但不是玩家固定储物箱（工作台 / 改件台 / 回收机 / POI / 载具）
        NoClaim = 4,      // 玩家一块 LCB 都没有
        OutOfClaim = 5    // 有 LCB，但这个箱子不在保护区里
    }

    /// <summary>
    /// 「仓库网络箱」的唯一权威判定（v1.2.0：类型 + 土地征用保护区 双重闸门）。
    ///
    /// 第一层（类型，v1.1.33 已修）—— 为什么不能只判 ITileEntityLootable：
    ///   V2.6 起容器改成「TileEntity + Feature」架构。工作台 / 改件台 / 回收机 / 储液罐等
    ///   自身是 TileEntityWorkstation 或 UL 自定义 TileEntity（只继承 TileEntity），
    ///   库存由 TEFeatureStorage（实现 ITileEntityLootable）提供；而它的
    ///   bPlayerStorage =&gt; Parent.Owner != null —— 玩家放下的工作站这里返回 true。
    ///   旧代码只判「ITileEntityLootable != null &amp;&amp; bPlayerStorage」，于是这些工作站全部漏网。
    ///   判据：具体类 TileEntityLootContainer（SecureLootContainer / Signed 是它的子类，
    ///   TEFeatureStorage 不是）+ bPlayerStorage + entityId == -1（排除载具 / 无人机）。
    ///
    /// 第二层（位置，v1.2.0 新增）—— 为什么还要判 LCB：
    ///   第一层只回答「这是不是一个玩家固定箱子」，不回答「这个箱子该不该进玩家的网络」。
    ///   野外随便放一排箱子、POI 边上塞箱子，都能过第一层。按用户定的规则，仓储标签
    ///   只允许挂在「土地征用块（LCB）保护区内的玩家自有固定容器」上，范围外一律不认，
    ///   已经误挂的标签由 ChestIndex 扫描时清掉。
    ///
    /// 所有「这个东西算不算仓库网络箱」的入口都必须走这里，禁止各处各写一套判定。
    /// </summary>
    internal static class SnContainers
    {
        /// <summary>第一层：只判类型，不看位置（脏数据清理 / 日志原因区分用）。</summary>
        internal static bool IsFixedChest(TileEntityLootContainer te)
        {
            if (te == null) return false;
            // 判定「是不是玩家固定储物箱」的权威信号是 bPlayerStorage（引擎对玩家放置的储物方块置 true）。
            // bPlayerPlaced 仅本模组放置补丁会写，而**引擎自身从不把它置为 true**（全库仅构造函数 false
            // 与存档读取两处赋值）——玩家在补丁安装前放置的旧箱子该字段持久化为 false。
            // 若把 bPlayerPlaced 当硬门槛，旧箱子一律被类型闸门拒之门外，表现为「按钮消失、点不了挂签」的回归。
            // 「是否在玩家自己 LCB 内」已由 CheckFresh / IsNetworkChest 的第二层闸门（OwnClaim）保证，
            // 故这里以 bPlayerStorage 为主、bPlayerPlaced 仅作补充，二者任一为真即视为玩家放置体系。
            TileEntitySecureLootContainer secure = te as TileEntitySecureLootContainer;
            bool isSecure = secure != null;
            bool playerPlaced = SnChestRules.IsPlayerPlacedConsidered(isSecure, isSecure && secure.bPlayerPlaced, te.bPlayerStorage);
            return SnChestRules.IsFixedPlayerStorage(te.entityId, te.bPlayerStorage, playerPlaced);
        }

        /// <summary>
        /// v1.3.2：物品箱类型白名单。UI 按钮与写入路径共用这一层。
        /// 之前只判 IsFixedChest（bPlayerStorage/bPlayerPlaced），任何玩家储物方块都能挂网 ——
        /// 领地内的金属桶、甚至变体辅助方块都被当成"网络箱"。这里收紧到用户名单里的箱子/箱子家族。
        /// 判定放在 IsFixedChest 之后：先按"玩家放置的固定储物"过滤，再按方块类型过滤，
        /// 才不会把场景野箱子误判成可挂签。
        /// </summary>
        internal static bool IsWhitelistedStorageBlock(TileEntityLootContainer te)
        {
            try
            {
                if (te == null) return false;
                // TileEntity.block 是 public 属性（AC:331426），内部 Block.list[chunk.GetBlockId(...)]
                Block block = te.block;
                if (block == null) return false;
                return IsWhitelistedStorageName(block.GetBlockName());
            }
            catch { return false; }
        }

        /// <summary>
        /// 按方块名前缀家族匹配（UL 新加变体也能自动兼容）：
        ///   · cntCardboardBox —— 唯一精确匹配项（原版纸箱）
        ///   · ulmStorage 开头 + 含 Iron/Steel/Titanium + 含 Chest/Crate，且不含 Barrel / VariantHelper
        /// 排除项（用户明确不要）：ulmStorageIronBarrel1/Barrel2、Steel/Titanium Barrel1、
        ///   以及 Iron/Steel/Titanium 的 VariantHelper 家族（不是玩家放置的实际方块）。
        /// </summary>
        internal static bool IsWhitelistedStorageName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name, "cntCardboardBox", StringComparison.Ordinal)) return true;
            if (!name.StartsWith("ulmStorage", StringComparison.Ordinal)) return false;
            if (name.IndexOf("Barrel", StringComparison.Ordinal) >= 0) return false;
            if (name.IndexOf("VariantHelper", StringComparison.Ordinal) >= 0) return false;
            bool tier = name.IndexOf("Iron", StringComparison.Ordinal) >= 0
                     || name.IndexOf("Steel", StringComparison.Ordinal) >= 0
                     || name.IndexOf("Titanium", StringComparison.Ordinal) >= 0;
            bool kind = name.IndexOf("Chest", StringComparison.Ordinal) >= 0
                     || name.IndexOf("Crate", StringComparison.Ordinal) >= 0;
            return tier && kind;
        }

        /// <summary>接口/feature 形态（战利品窗 SetTileEntityChest 给的就是 ITileEntityLootable）。</summary>
        internal static bool IsNetworkChest(ITileEntityLootable loot)
        {
            return IsNetworkChest(loot as TileEntityLootContainer);
        }

        /// <summary>
        /// 具体箱子 TE 形态：类型 + 物品箱白名单 + 「在本地玩家的 LCB 保护区内」三层都要过。
        /// 走共享领地快照 + 0.15 秒记忆判定，准星 HUD 每帧调用也不会反复做 chunk 扫描。
        /// </summary>
        internal static bool IsNetworkChest(TileEntityLootContainer te)
        {
            if (!IsFixedChest(te)) return false;
            if (!IsWhitelistedStorageBlock(te)) return false;
            Vector3i pos;
            try { pos = te.ToWorldPos(); } catch { return false; }
            World world = SnLocal.World();
            EntityPlayer player = SnLocal.Player();
            if (world == null || player == null) return false;
            return JudgeCached(world, player, pos) == SnChestGate.Ok;
        }

        /// <summary>
        /// 写操作路径的双层判定（现场 Build 领地快照，不吃缓存）。
        /// 挂签 / 清签用这个：刚放下 LCB 立刻挂签不能被 2 秒快照判成越界。
        /// </summary>
        internal static SnChestGate CheckFresh(World world, EntityPlayer player, Vector3i pos, out TileEntityLootContainer chest)
        {
            SnChestGate g = Structural(world, pos, out chest);
            if (g != SnChestGate.Ok) return g;
            if (player == null) return SnChestGate.NoWorld;
            ZoneContext ctx = ClaimZone.Build(world, player);
            if (ctx == null || !ctx.HasClaim) return SnChestGate.NoClaim;
            return SnChestRules.IsInServiceZone(ctx != null && ctx.HasClaim,
                ClaimZone.Check(world, ctx, pos, player)) ? SnChestGate.Ok : SnChestGate.OutOfClaim;
        }

        /// <summary>扫描路径的双层判定（沿用调用方这一次的领地快照，不重建）。</summary>
        internal static SnChestGate Check(World world, ZoneContext ctx, EntityPlayer player, Vector3i pos, out TileEntityLootContainer chest)
        {
            SnChestGate g = Structural(world, pos, out chest);
            if (g != SnChestGate.Ok) return g;
            if (player == null || ctx == null) return SnChestGate.NoWorld;
            if (!ctx.HasClaim) return SnChestGate.NoClaim;
            return SnChestRules.IsInServiceZone(ctx != null && ctx.HasClaim,
                ClaimZone.Check(world, ctx, pos, player)) ? SnChestGate.Ok : SnChestGate.OutOfClaim;
        }

        /// <summary>失败原因的中文说法（日志与 UI 共用一份，别各写各的）。</summary>
        internal static string Reason(SnChestGate g)
        {
            switch (g)
            {
                case SnChestGate.NoWorld: return "世界或玩家未就绪";
                case SnChestGate.NotChest: return "该位置不是储物箱";
                case SnChestGate.NotStorage: return "不是玩家固定储物箱（工作台/改件台/回收机/POI/载具储物不参与网络）";
                case SnChestGate.NoClaim: return "你还没有土地征用块（LCB），仓库网络不可用";
                case SnChestGate.OutOfClaim: return "不在土地征用保护区（LCB）范围内";
            }
            return "可以贴标签";
        }

        /// <summary>第一层：按坐标取 TE 并判类型。</summary>
        private static SnChestGate Structural(World world, Vector3i pos, out TileEntityLootContainer chest)
        {
            chest = null;
            if (world == null) return SnChestGate.NoWorld;
            TileEntity te = null;
            try { te = world.GetTileEntity(pos); } catch { te = null; }
            var loot = te as TileEntityLootContainer;
            if (!IsFixedChest(loot))
                return (te is ITileEntityLootable) ? SnChestGate.NotStorage : SnChestGate.NotChest;
            // v1.3.2：写操作路径（挂签 / 清签）与 UI 按钮共用同一份白名单，避免"按钮看不见但路径仍能写"
            if (!IsWhitelistedStorageBlock(loot))
                return SnChestGate.NotStorage;
            chest = loot;
            return SnChestGate.Ok;
        }

        /// <summary>第二层（缓存版）：没有 LCB 与「有 LCB 但箱子越界」要分开报。</summary>
        private static SnChestGate JudgeCached(World world, EntityPlayer player, Vector3i pos)
        {
            if (!ClaimZone.HasClaims(world, player)) return SnChestGate.NoClaim;
            return ClaimZone.CheckCached(world, player, pos) == ZoneState.OutOfRange
                ? SnChestGate.OutOfClaim : SnChestGate.Ok;
        }
    }
}
