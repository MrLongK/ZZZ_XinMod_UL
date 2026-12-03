using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 「方块升级 / 方块修理 / 工具修理」缺料时，从仓库网络自动补差额的取料服务。
    ///
    /// 为什么另开 internal 类、不往 StorageNetApi 里加成员：
    /// StorageNetApi 是给 2_Hub.dll 反射调用的公开门面（改动它的公开面等于改反射桥），
    /// 而本补丁与它同程序集，internal 就能直接引用。
    ///
    /// 为什么取出复用 SearchService.Withdraw，而不是自己写槽位搬移：
    /// 那条路径已经踩完并修好了四个坑（整组取出时源 ItemStack 被 Clear 后类型/名字丢失、
    /// 部分取出的源槽写回、te.SetModified 落盘、背包窗未开时显式刷新 UI），重写等于重踩。
    /// 代价是 Withdraw 用的是 PlayerSlots(player, false) = 只进背包、不动工具带，
    /// 所以扣料必须按「腰带 + 背包合计」扣（见 AutoPullPatches.DeductCombined），
    /// 不能照搬原版「某一个容器自己够才扣」的判定。
    /// </summary>
    internal static class AutoPullService
    {
        internal enum Purpose
        {
            Upgrade = 0,
            Repair = 1,
            ToolRepair = 2
        }

        internal static string PurposeText(Purpose p)
        {
            switch (p)
            {
                case Purpose.Upgrade: return "升级";
                case Purpose.Repair: return "修理方块";
                case Purpose.ToolRepair: return "修理工具";
                default: return "取料";
            }
        }

        /// <summary>
        /// 统计仓库网络（已打标签 + 领地内 + 已加载 + 有权限）里该物品的现有总量。
        /// stopAt > 0 时够数就提前返回（用于「够不够」这种只问阈值的场合，省扫描）。
        /// world/player 传 null 时回退到本地主玩家。
        /// </summary>
        internal static int CountInStorage(ItemValue target, World world, EntityPlayer player, int stopAt)
        {
            try
            {
                if (target == null || target.type <= 0) return 0;
                world = world ?? SnLocal.World();
                player = player ?? SnLocal.Player();
                if (world == null || player == null) return 0;

                ZoneContext ctx = ClaimZone.Build(world, player);
                if (ctx.Own.Count == 0) return 0;          // 不在自己领地 → 与面板一致，不算任何仓库量

                // pruneInvalid=false：只读查询，不改注册表（Scan 的清理副作用留给搜索面板那条路径）
                List<ChestInfo> all = ChestIndex.Scan(world, ctx, player, player.position, false);
                SortStable(all);

                int total = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    ChestInfo info = all[i];
                    if (!Usable(info)) continue;
                    ItemStack[] arr = null;
                    try { arr = info.Te.items; } catch { arr = null; }
                    if (arr == null) continue;
                    for (int s = 0; s < arr.Length; s++)
                    {
                        ItemStack st = arr[s];
                        if (st == null || st.IsEmpty()) continue;
                        int type;
                        try { type = st.itemValue.type; } catch { continue; }
                        if (type != target.type) continue;
                        total += st.count;
                        if (stopAt > 0 && total >= stopAt) return total;
                    }
                }
                return total;
            }
            catch (Exception e)
            {
                SnLog.Err("仓库库存统计异常：" + e.Message);
                return 0;
            }
        }

        /// <summary>
        /// 从仓库网络里按「距离升序 + 坐标升序」的稳定顺序抽取 want 个目标物品，返回实际抽到的数量。
        /// 抽不到的差额由调用方决定放弃（交还原版失败路径）。
        /// 只做「搬移」：物品从箱子进玩家背包，不在这里扣料、不在这里生成。
        /// </summary>
        internal static int TakeForAutoPull(ItemValue target, int want, World world, EntityPlayer player, Purpose use, out string reason)
        {
            reason = "";
            int taken = 0;
            try
            {
                if (target == null || target.type <= 0) { reason = "目标物品无效"; return 0; }
                if (want <= 0) { reason = "无需抽取"; return 0; }
                world = world ?? SnLocal.World();
                player = player ?? SnLocal.Player();
                if (world == null || player == null) { reason = "世界/玩家未就绪"; return 0; }
                if (!SnCfg.Loaded) { reason = "配置未加载"; return 0; }
                if (!SnCfg.EnableWithdraw) { reason = "取物总开关已关闭（配置 EnableWithdraw）"; return 0; }
                // 服务端权威：单机/主机本地直接执行。联机（专服 + 远端玩家）未验证，一律不动。
                if (GameManager.IsDedicatedServer) { reason = "专服未验证，不自动抽取"; return 0; }
                if (!(player is EntityPlayerLocal)) { reason = "非本地玩家，不自动抽取"; return 0; }

                ZoneContext ctx = ClaimZone.Build(world, player);
                if (ctx.Own.Count == 0) { reason = "不在领地范围内（无土地征用块）"; return 0; }

                List<ChestInfo> all = ChestIndex.Scan(world, ctx, player, player.position, false);
                SortStable(all);

                int pending = want;
                for (int i = 0; i < all.Count && pending > 0; i++)
                {
                    ChestInfo info = all[i];
                    if (!Usable(info)) continue;
                    ItemStack[] arr = null;
                    try { arr = info.Te.items; } catch { arr = null; }
                    if (arr == null) continue;
                    for (int s = 0; s < arr.Length && pending > 0; s++)
                    {
                        ItemStack st = arr[s];
                        if (st == null || st.IsEmpty()) continue;
                        int type;
                        try { type = st.itemValue.type; } catch { continue; }
                        if (type != target.type) continue;

                        int req = pending < st.count ? pending : st.count;
                        int moved = 0;
                        SearchService.WithdrawResult wr = SearchService.Withdraw(world, player, info.Pos, s, req, out moved);
                        if (wr == SearchService.WithdrawResult.Ok && moved > 0)
                        {
                            taken += moved;
                            pending -= moved;
                        }
                        else if (wr == SearchService.WithdrawResult.BagFull)
                        {
                            reason = "背包已满（" + info.Pos.ToString() + " 槽 " + s + "）";
                            pending = 0;
                        }
                    }
                }
                if (taken > 0)
                {
                    int left = CountInStorage(target, world, player, 0);
                    SnLog.Info("自动抽取：" + NameOf(target) + " " + taken + " 用于" + PurposeText(use) + "，余 " + left);
                }
                else if (reason.Length == 0)
                {
                    reason = "仓库网络里没有该物品";
                }
            }
            catch (Exception e)
            {
                reason = "抽取异常：" + e.Message;
                SnLog.Err("自动抽取异常：" + e);
            }
            return taken;
        }

        internal static string NameOf(ItemValue iv)
        {
            try
            {
                ItemClass ic = ItemClass.GetForId(iv.type);
                if (ic != null)
                {
                    string n = ic.GetLocalizedItemName();
                    if (!string.IsNullOrEmpty(n)) return n;
                }
            }
            catch { }
            try { return iv.ItemClass != null ? iv.ItemClass.GetItemName() : ("item#" + iv.type); }
            catch { return "item#" + iv.type; }
        }

        // 只有「已打标签 + 已加载 + 在领地内 + 有权限」的箱子才参与取料，与仓库网络面板的可用性口径一致。
        private static bool Usable(ChestInfo info)
        {
            if (info == null) return false;
            if (info.Tag == null) return false;          // 未打标签 = 不在仓库网络里
            if (!info.Loaded) return false;              // 区块没加载，读不到内容
            if (info.Te == null) return false;
            if (!info.InRange) return false;             // 超出领地范围
            if (!info.Accessible) return false;          // 锁/权限不允许
            return true;
        }

        // 抽取顺序必须稳定（多箱同时有该物品时，每次抽到同一批箱子，数量才好核对）：
        // 距离升序，距离相同按坐标升序兜底 → 与 List.Sort 的不稳定性无关。
        private static void SortStable(List<ChestInfo> list)
        {
            if (list == null) return;
            list.Sort(delegate (ChestInfo a, ChestInfo b)
            {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                if (a.Distance < b.Distance) return -1;
                if (a.Distance > b.Distance) return 1;
                if (a.Pos.x != b.Pos.x) return a.Pos.x < b.Pos.x ? -1 : 1;
                if (a.Pos.y != b.Pos.y) return a.Pos.y < b.Pos.y ? -1 : 1;
                if (a.Pos.z != b.Pos.z) return a.Pos.z < b.Pos.z ? -1 : 1;
                return 0;
            });
        }
    }
}
