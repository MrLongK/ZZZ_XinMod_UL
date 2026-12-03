using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>「错位纠正」执行结果。</summary>
    internal sealed class FixResult
    {
        internal int Moved;            // 成功转移的堆数（合计）
        internal int MovedToTagged;    // 其中：归位到「分类匹配」的挂签箱（含杂项兜底）
        internal int Left;             // 无处可去（没有收它的挂签箱 / 那些箱已满）→ 留在原箱不动
        internal int Checked;          // 扫到的错位堆数
        internal int ChestsTouched;    // 被搬出物品的源箱数
        internal bool NoClaim;
        internal bool OutOfZone;
        internal bool Throttled;
        internal string Error;
        internal readonly List<string> Details = new List<string>(8);
    }

    /// <summary>
    /// 错位纠正：把「放错箱子」的物品搬到它该去的地方。
    ///
    /// 归宿（v1.2.20 起，用户 2026-11-01 定的规矩，与倾倒同一条）：
    ///   · **分类匹配的挂签箱** —— 找第一个收它、且有空间的挂签箱 → 搬过去（归位）。
    ///     判不出分类的物品由「杂项」签箱兜底接住（TagCatalog.Accepts("misc")）。
    ///   · 找不到归宿（没有收它的挂签箱 / 那些箱已满）→ **留在原箱不动**。
    ///
    /// 旧设计（把无处可去的物品搬进未挂签箱当「暂存区」）已被用户否决并移除：
    /// 未挂签箱现在只是一个普通的未分类容器，**不再作为倾倒/纠错的目的地**，物品只出不进。
    ///
    /// 判定完全复用既有件，不另造逻辑：
    ///   · 归属 = TagCatalog.Accepts（含 misc 兜底）
    ///   · 空间 = DumpService.HasSpaceFor
    ///   · 合并 = DumpService.MergeInto
    ///   · 枚举 = ChestIndex.Scan（自带距离/加载/权限/标签）
    ///
    /// 不来回搬：源箱已挂签且物品匹配 → 不动；找不到挂签收它 → 原地不动。
    /// </summary>
    internal static class TagFixService
    {
        private const float ThrottleSec = 0.5f;
        private static float s_lastTime = -999f;

        internal static FixResult FixMisplaced(World world, EntityPlayer player)
        {
            var res = new FixResult();
            try
            {
                float now = Time.unscaledTime;
                if (now - s_lastTime < ThrottleSec)
                {
                    res.Throttled = true;
                    return res;
                }
                s_lastTime = now;

                if (world == null || player == null)
                {
                    res.Error = "no-world";
                    return res;
                }

                ZoneContext ctx = ClaimZone.Build(world, player);
                if (ctx.Own.Count == 0)
                {
                    res.NoClaim = true;
                    return res;
                }
                if (!ClaimZone.PlayerInZone(world, ctx, player))
                {
                    res.OutOfZone = true;
                    return res;
                }

                List<ChestInfo> all = ChestIndex.Scan(world, ctx, player, player.position, true);

                var tagged = new List<ChestInfo>(all.Count);    // 有标签的分类箱（归宿只在这里找）
                var staging = new List<ChestInfo>(all.Count);   // 未挂签的箱子：只作源箱清点，**不作目的地**
                for (int i = 0; i < all.Count; i++)
                {
                    ChestInfo c = all[i];
                    if (!c.Loaded || c.Te == null) continue;
                    if (!c.Accessible) continue;
                    if (c.Tag != null) tagged.Add(c);
                    else staging.Add(c);
                }
                Comparison<ChestInfo> byDist = delegate (ChestInfo a, ChestInfo b) { return a.Distance.CompareTo(b.Distance); };
                tagged.Sort(byDist);

                if (all.Count == 0) return res;

                // 源箱集合 = 分类箱 + 未挂签箱（都要清点：未挂签箱里的东西也许该归到某个分类箱去）。
                // v1.2.20：未挂签箱只出不进 —— 只搬离、绝不搬入。
                var sources = new List<ChestInfo>(tagged.Count + staging.Count);
                sources.AddRange(tagged);
                sources.AddRange(staging);
                sources.Sort(byDist);

                for (int a = 0; a < sources.Count; a++)
                {
                    ChestInfo src = sources[a];
                    bool srcTagged = src.Tag != null;

                    ItemStack[] arr = null;
                    try { arr = src.Te.items; } catch { arr = null; }
                    if (arr == null) continue;

                    bool dirty = false;
                    for (int s = 0; s < arr.Length; s++)
                    {
                        ItemStack st = arr[s];
                        if (st == null || st.IsEmpty()) continue;

                        ItemClass ic = null;
                        try { ic = ItemClass.GetForId(st.itemValue.type); } catch { ic = null; }
                        if (ic == null) continue;

                        // 参考模组的判定方式：源箱本来就收它 → 不算错位；否则找第一个收它的挂签箱。
                        if (srcTagged && TagCatalog.Accepts(src.TagId, ic)) continue;
                        // v1.2.20：未挂签源箱里"没有任何挂签箱会收"的物品（只有世界方块/纯建材这类
                        // 本就不该入分类体系的东西）不动作，免得每个世界方块都被当成"错位"反复检查。
                        // 只要存在任一收它的挂签签箱，哪怕此刻满了，也会按错位计并尝试归位。
                        if (!srcTagged && !TagCatalog.Accepts("misc", ic) && !TagCatalog.Accepts("resources", ic)) continue;

                        res.Checked++;

                        // 归宿只在挂签箱里找（含杂项兜底）；找不到就原地不动，绝不再搬进未挂签箱。
                        ChestInfo dst = null;
                        for (int b = 0; b < tagged.Count; b++)
                        {
                            ChestInfo cand = tagged[b];
                            if (ReferenceEquals(cand, src)) continue;
                            if (!TagCatalog.Accepts(cand.TagId, ic)) continue;
                            if (!DumpService.HasSpaceFor(cand.Te, st)) continue;
                            dst = cand;
                            break;
                        }

                        if (dst == null)
                        {
                            res.Left += st.count;
                            continue;
                        }

                        string nm = DumpService.ItemName(ic, st);
                        int moved = 0;
                        try { moved = DumpService.MergeInto(dst.Te.items, st, true); }
                        catch (Exception e)
                        {
                            SnLog.Warn("错位转移失败 " + nm + "：" + e.Message);
                            continue;
                        }
                        if (moved <= 0)
                        {
                            res.Left += st.count;
                            continue;
                        }

                        if (st.count <= 0) st.Clear();
                        dst.Te.SetModified();
                        dirty = true;
                        res.Moved++;
                        res.MovedToTagged++;   // v1.2.20：归宿只有挂签箱，全部计入归位

                        if (res.Details.Count < 8)
                        {
                            res.Details.Add(nm + " x" + moved
                                + " → 【" + dst.Tag.Display + "】" + dst.Pos.ToString());
                        }
                    }

                    if (dirty)
                    {
                        src.Te.SetModified();
                        res.ChestsTouched++;
                    }
                }

                if (res.Moved > 0 || res.Left > 0)
                {
                    SnLog.Info("错位纠正完成：归位 " + res.MovedToTagged
                        + " 堆（全部进挂签箱，含杂项兜底；不再写未挂签箱）"
                        + "，无处可去留原箱 " + res.Left + " 件（扫到错位 " + res.Checked + " 堆）");
                    for (int i = 0; i < res.Details.Count; i++)
                        SnLog.Info("  " + res.Details[i]);
                }
                else
                {
                    SnLog.Info("错位纠正：没有发现放错箱子的物品");
                }
            }
            catch (Exception e)
            {
                res.Error = e.Message;
                SnLog.Err("错位纠正异常：" + e);
            }
            return res;
        }
    }
}
