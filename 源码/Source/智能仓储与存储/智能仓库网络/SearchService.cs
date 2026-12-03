using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 搜索窗一行。
    /// v1.1.1 起语义改为**一个物品一行**（此前是「一个箱子一行」，把整箱物品压成「样本名 +N」，
    /// 导致玩家看到箱子里 19 件护甲、列表却只有 1 行）。
    /// 现在：Pos/FirstSlot 指向**最近的那个**装着该物品的箱子，MatchCount 是跨箱子总数量。
    /// </summary>
    internal sealed class SearchRow
    {
        internal Vector3i Pos;          // 最近一个装有该物品的箱子
        internal SnTagDef Tag;
        internal string TagId;
        internal bool InRange;          // v1.3.6：任一候选槽在领地内
        internal bool Loaded;           // v1.3.6：任一候选槽已加载
        internal bool Locked;           // v1.3.6：任一候选槽所在箱已锁
        internal bool Accessible;       // v1.3.6：存在任一可访问候选槽（= 可取）
        internal float Distance;
        internal int MatchSlots;        // 涉及的总槽位数
        internal int MatchCount;        // 跨箱子总数量
        internal string SampleName;     // 显示名（方块行 = 基名的本地化名）
        internal int FirstSlot = -1;    // 最近箱子里的槽位
        internal int FirstSlotCount;    // 最近箱该槽当前堆数量（保留；可取总量见 Cands）
        internal int ChestCount;        // 分布在几个箱子（= 总箱数 N）
        internal int ItemType;          // 代表物品的 ItemClass type（方块行取数量最多的那个）

        // v1.3.6 跨箱凑数取出：一行不再只靠「最近一箱的某一个槽」。
        internal List<SlotCand> Cands = new List<SlotCand>(4);   // 候选槽，按距离近→远
        internal int OpenableChests;    // 可开箱数 M = 有可访问候选槽的箱子数
        internal string GroupBase;      // 基名分组键（方块行非空；仅内部用，不显示）
        internal string GroupName;      // 基名的本地化显示名（方块行用）
    }

    /// <summary>
    /// 一行里的一个候选槽。v1.3.6 起取数改成「逐槽累积 → 跨箱循环取出」，
    /// 所以每个装着该物品的槽都要留下自己的坐标/槽号/数量，而不是只留最近那一个。
    /// </summary>
    internal struct SlotCand
    {
        internal Vector3i Pos;
        internal int Slot;
        internal int Count;          // 扫描时该槽的堆数量（取出前由 Withdraw 再校验）
        internal int Meta;           // itemValue.Meta（品质/变体）；本版按行取数不筛 Meta
        internal int Type;           // 槽内物品的 itemValue.type
        internal float Distance;
        internal bool InRange;
        internal bool Loaded;
        internal bool Locked;
        internal bool Accessible;    // 范围内 + 已加载 + 该箱权限可开
    }

    /// <summary>
    /// 搜索与取出。搜索是只读的（客户端可算，用于即时过滤），
    /// 取出必须在服务端执行并再次校验范围与锁。
    /// </summary>
    internal static class SearchService
    {
        /// <summary>
        /// 列出所有挂签箱里匹配 filter 的物品。范围外的箱子照样返回（UI 灰显「超出领地范围」），
        /// 但不参与取出。filter 为空 = 不过滤。
        /// </summary>
        internal static List<SearchRow> Search(World world, EntityPlayer player, string filter, out bool noClaim)
        {
            return Search(world, player, filter, null, out noClaim);
        }

        /// <summary>
        /// v1.1.0 新增 tagFilter：按**收纳分类**过滤（只返回该分类的箱子）。
        /// 这是「随时读取某类物品并拿取」的入口 —— 与按物品名过滤是本方法的两个独立维度，
        /// 同时给就取交集。tagFilter 为 null/空 = 不按分类过滤。
        ///
        /// v1.1.1：返回粒度改为**物品维度**（按 itemValue.type 聚合）——
        /// 同一物品分布在多个箱子时合并成一行，数量求和，取出/定位指向最近的那个箱子。
        /// </summary>
        internal static List<SearchRow> Search(World world, EntityPlayer player, string filter, string tagFilter, out bool noClaim)
        {
            var rows = new List<SearchRow>(32);
            noClaim = false;
            if (world == null || player == null) return rows;

            ZoneContext ctx = ClaimZone.Build(world, player);
            if (ctx.Own.Count == 0)
            {
                noClaim = true;
                return rows;
            }

            List<ChestInfo> all = ChestIndex.Scan(world, ctx, player, player.position, true);
            string f = string.IsNullOrEmpty(filter) ? "" : filter.Trim();
            string tf = string.IsNullOrEmpty(tagFilter) ? null : tagFilter.Trim();
            // v1.2.3：拼音匹配的预处理 —— 小写化与 ASCII 判定对**整个 filter 只做一次**，
            // 绝不进到「每箱每槽」的内层循环里重复算。
            string fLower = f.Length > 0 ? f.ToLowerInvariant() : "";
            bool asciiOnly = f.Length > 0 && IsAsciiAlnum(f);

            // v1.3.6：分组键从 itemValue.type 降级到「方块基名」（仅方块类生效）；
            // 非方块物品的键仍是 "t"+type —— 分组行为与旧版逐字一致。
            var map = new Dictionary<string, SearchRow>(64);

            for (int i = 0; i < all.Count; i++)
            {
                ChestInfo info = all[i];
                if (info.Tag == null) continue;
                // 分类过滤：只要该分类的箱子
                if (tf != null && !string.Equals(info.TagId, tf, StringComparison.OrdinalIgnoreCase)) continue;
                // 未加载的箱子读不到内容，无法列出物品，跳过（状态列不会出现「未加载」行，
                // 因为物品维度下列表内容本身就来自可读的箱子）
                if (!info.Loaded || info.Te == null) continue;

                ItemStack[] arr = null;
                try { arr = info.Te.items; } catch { arr = null; }
                if (arr == null) continue;

                HashSet<string> seenRows = null;   // 本箱里出现过哪些行（每行每箱只记一次分布箱数）
                for (int s = 0; s < arr.Length; s++)
                {
                    ItemStack st = arr[s];
                    if (st == null || st.IsEmpty()) continue;

                    int type;
                    try { type = st.itemValue.type; } catch { continue; }
                    if (type <= 0) continue;

                    string nm = Name(st);
                    string[] grp = BlockGroupOf(type);              // { 分组键, 基名, 基名显示名 }
                    string gkey = grp[0];
                    if (f.Length > 0)
                    {
                        // 拼音串按 itemValue.type 缓存（首次用到才拼），匹配循环里只查字典 + IndexOf。
                        string[] py = GetPinyin(type, nm);
                        int kind = MatchKind(nm, f, fLower, asciiOnly, py);
                        if (kind == 0 && grp[2] != null && !string.Equals(grp[2], nm, StringComparison.Ordinal))
                        {
                            // v1.3.6：方块行按基名合并后，过滤词也可以命中基名的本地化名
                            // （搜「混凝土」就能列出该材质的全部形状块）
                            string[] gpy = (asciiOnly && s_py.Count > 0) ? GroupPinyin(gkey, grp[2]) : null;
                            kind = MatchKind(grp[2], f, fLower, asciiOnly, gpy);
                        }
                        if (kind == 0) continue;
                        if (kind >= 2 && SnLog.Once("pinyin-first"))
                            SnLog.Info("拼音匹配已生效：filter=\"" + f + "\" → " + nm
                                + "（" + (kind == 2 ? "全拼" : "简写") + "）");
                    }

                    SearchRow row;
                    bool isNew = !map.TryGetValue(gkey, out row);
                    if (isNew)
                    {
                        row = new SearchRow();
                        row.ItemType = type;                        // 代表物品（FinalizeRow 会改成数量最多的那个）
                        row.SampleName = (grp[2] != null) ? grp[2] : nm;
                        row.GroupBase = grp[1];
                        row.GroupName = grp[2];
                        row.Pos = info.Pos;
                        row.FirstSlot = s;
                        row.FirstSlotCount = st.count;
                        row.Distance = info.Distance;
                        row.Tag = info.Tag;
                        row.TagId = info.TagId;
                        map[gkey] = row;
                    }
                    else if (info.Distance < row.Distance)
                    {
                        // 换成更近的箱子作为「定位/最近箱」代表
                        row.Pos = info.Pos;
                        row.FirstSlot = s;
                        row.FirstSlotCount = st.count;
                        row.Distance = info.Distance;
                        row.Tag = info.Tag;
                        row.TagId = info.TagId;
                        // v1.3.6：InRange/Loaded/Locked/Accessible 不再从最近一箱复制；
                        // 它们由扫描结束后的 FinalizeRow 按全部候选槽汇总（见该方法注释）。
                    }

                    // v1.3.6：候选槽累积 —— 跨箱凑数取出的唯一数据源
                    SlotCand c = new SlotCand();
                    c.Pos = info.Pos;
                    c.Slot = s;
                    c.Count = st.count;
                    c.Type = type;
                    c.Distance = info.Distance;
                    c.InRange = info.InRange;
                    c.Loaded = info.Loaded;
                    c.Locked = info.Locked;
                    c.Accessible = info.Accessible && info.InRange && info.Loaded;
                    try { c.Meta = st.itemValue.Meta; } catch { }
                    row.Cands.Add(c);

                    if (seenRows == null) seenRows = new HashSet<string>(8);
                    if (seenRows.Add(gkey)) row.ChestCount++;
                    row.MatchSlots++;
                    row.MatchCount += st.count;
                }
            }

            rows.AddRange(map.Values);
            for (int i = 0; i < rows.Count; i++) FinalizeRow(rows[i]);
            rows.Sort(delegate (SearchRow a, SearchRow b) { return a.Distance.CompareTo(b.Distance); });
            return rows;
        }

        internal static string Name(ItemStack st)
        {
            try
            {
                ItemClass ic = ItemClass.GetForId(st.itemValue.type);
                if (ic != null)
                {
                    string n = ic.GetLocalizedItemName();
                    if (!string.IsNullOrEmpty(n)) return n;
                }
            }
            catch { }
            return "item#" + st.itemValue.type;
        }

        // ===== v1.3.6：同名独立方块按基名合并 =====
        //
        // 原版把「同一种材质的不同形状」拆成大量独立 block（concreteShapes 的 block list 里
        // 每个形状一个 blockID / item id），按 itemValue.type 聚合会把它们拆成几十行。
        // 基名（autoShapeBaseName，如 concreteShapes）才是玩家眼里「同一个方块」，
        // 所以方块类物品改用基名作分组键；非方块物品的分组行为完全不变。

        /// <summary>type → { 分组键, 基名（内部串）, 基名显示名（本地化；null = 无基名或未本地化） }。</summary>
        private static readonly Dictionary<int, string[]> s_blockGroup = new Dictionary<int, string[]>(256);

        /// <summary>基名 → [全拼, 首字母]（只给「方块行按基名命中过滤词」用）。</summary>
        private static readonly Dictionary<string, string[]> s_groupPy = new Dictionary<string, string[]>(64);

        /// <summary>取一个 type 的分组信息（带缓存）。非方块 / 没有基名 → 键退回 "t"+type。</summary>
        internal static string[] BlockGroupOf(int type)
        {
            string[] g;
            if (s_blockGroup.TryGetValue(type, out g)) return g;
            g = new string[] { "t" + type, null, null };       // 默认：退回按 type 分组
            try
            {
                ItemClass ic = ItemClass.GetForId(type);
                Block blk = ((ic != null) && ic.IsBlock()) ? ic.GetBlock() : null;
                if (blk != null)
                {
                    // 基名优先取「变体助手方块」的（concreteShapes:VariantHelper → concreteShapes），
                    // 取不到再取自身的；都取不到（普通方块）就保持按 type 分组。
                    string baseName = null;
                    try
                    {
                        Block helper = blk.GetAutoShapeHelperBlock();
                        if (helper != null) baseName = helper.GetAutoShapeBlockName();
                    }
                    catch { }
                    if (string.IsNullOrEmpty(baseName))
                    {
                        try { baseName = blk.GetAutoShapeBlockName(); } catch { baseName = null; }
                    }
                    if (!string.IsNullOrEmpty(baseName))
                    {
                        g[0] = "b" + baseName;
                        g[1] = baseName;
                        g[2] = BaseDisplayName(blk);              // 可能 null → 调用方退回物品名
                    }
                }
            }
            catch { }
            s_blockGroup[type] = g;
            return g;
        }

        /// <summary>
        /// 基名的本地化名。原版 GetLocalizedBlockName 对形状块返回「材质名 - 形状名」，
        /// 而本行已按材质合并了多种形状 —— 用材质名（GetLocalizedMaterialName）最贴切。
        /// 取不到、或疑似未本地化的内部串就返回 null，调用方回退到成员物品名：
        /// 绝不把 materialconcrete / concreteShapes:VariantHelper 这类内部名显示给玩家。
        /// </summary>
        private static string BaseDisplayName(Block blk)
        {
            try
            {
                if (blk.blockMaterial != null)
                {
                    string m = blk.blockMaterial.GetLocalizedMaterialName();
                    if (!string.IsNullOrEmpty(m) && !LooksInternal(m)) return m;
                }
            }
            catch { }
            try
            {
                string n = blk.GetLocalizedBlockName();
                if (!string.IsNullOrEmpty(n) && !LooksInternal(n)) return n;
            }
            catch { }
            return null;
        }

        /// <summary>本地化缺键时 Localization.Get 会把 key 原样返回（materialconcrete 之类）—— 判定为内部名。</summary>
        private static bool LooksInternal(string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            if (s.IndexOf(':') >= 0) return true;                                  // xxxShapes:VariantHelper
            if (s.StartsWith("material", StringComparison.OrdinalIgnoreCase)) return true;
            if (s.IndexOf("Shapes", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string[] GroupPinyin(string gkey, string disp)
        {
            string[] v;
            if (s_groupPy.TryGetValue(gkey, out v)) return v;
            try { v = PinyinOf(disp); } catch { v = null; }
            s_groupPy[gkey] = v;
            return v;
        }

        /// <summary>
        /// v1.3.6：扫描结束后按**全部候选槽**汇总行级状态与代表物品。
        /// 旧版这四个状态位直接复制「最近一箱」的值 ⇒ 最近那箱锁着/在领地外时整行都不可取，
        /// 可同一物品在别的箱里明明能开。现在：任一候选可用即可取，
        /// 另记 M = 可开箱数、N = ChestCount（总箱数），供状态列显示「（M/N 箱可开）」。
        /// </summary>
        private static void FinalizeRow(SearchRow row)
        {
            if (row == null) return;
            row.Cands.Sort(delegate (SlotCand a, SlotCand b)
            {
                int c = a.Distance.CompareTo(b.Distance);
                return (c != 0) ? c : a.Slot.CompareTo(b.Slot);
            });

            bool anyInRange = false, anyLoaded = false, anyLocked = false;
            var open = new List<Vector3i>(8);              // 有可访问候选槽的箱子（去重）
            Dictionary<int, int> typeSum = null;           // type → 该 type 的可取总量（挑代表物品）

            for (int i = 0; i < row.Cands.Count; i++)
            {
                SlotCand c = row.Cands[i];
                if (c.InRange) anyInRange = true;
                if (c.Loaded) anyLoaded = true;
                if (c.Locked) anyLocked = true;
                if (!c.Accessible) continue;
                bool seen = false;
                for (int k = 0; k < open.Count; k++) { if (open[k].Equals(c.Pos)) { seen = true; break; } }
                if (!seen) open.Add(c.Pos);
                if (typeSum == null) typeSum = new Dictionary<int, int>(8);
                int prev;
                if (typeSum.TryGetValue(c.Type, out prev)) typeSum[c.Type] = prev + c.Count;
                else typeSum[c.Type] = c.Count;
            }

            row.InRange = anyInRange;
            row.Loaded = anyLoaded;
            row.Locked = anyLocked;
            row.OpenableChests = open.Count;               // M
            row.Accessible = open.Count > 0;

            // 代表物品：可访问候选里数量最多的那个 type（IsMisplaced 仍拿它算分类归属）
            if (typeSum != null)
            {
                int best = -1, bestCnt = -1;
                foreach (KeyValuePair<int, int> kv in typeSum)
                {
                    if (kv.Value > bestCnt) { bestCnt = kv.Value; best = kv.Key; }
                }
                if (best > 0) row.ItemType = best;
            }
        }

        /// <summary>v1.3.6：该行的可取总量 = 所有可访问候选槽的堆数量之和（SearchSlotCount 用）。</summary>
        internal static int TotalAccessible(SearchRow row)
        {
            if (row == null || row.Cands == null) return 0;
            int n = 0;
            for (int i = 0; i < row.Cands.Count; i++)
            {
                SlotCand c = row.Cands[i];
                if (c.Accessible) n += c.Count;
            }
            return n;
        }

        internal enum WithdrawResult
        {
            Ok = 0,
            NoClaim,
            OutOfZone,
            NoChest,
            Locked,
            BadSlot,
            Empty,
            BagFull
        }

        /// <summary>
        /// 从箱子取出物品放进玩家背包。服务端执行，逐项再校验（范围 / 锁 / 槽位）。
        /// requestedCount &lt;= 0 = 取出整组（旧行为）；&gt; 0 = 只取该数量，取多少算多少
        /// （背包满时返回实际装入量，剩余留在箱内）。
        /// v1.3.6：保留这条旧签名（AutoPullService 等既有调用方零改动），转调带 suppressFeedback 的重载。
        /// </summary>
        internal static WithdrawResult Withdraw(World world, EntityPlayer player, Vector3i pos, int slot, int requestedCount, out int movedCount)
        {
            return Withdraw(world, player, pos, slot, requestedCount, out movedCount, false);
        }

        /// <summary>
        /// 同上，v1.3.6 新增 suppressFeedback = 抑制末尾「逐条 Toast + 刷物品栏 UI」两行副作用，
        /// 给跨箱凑数循环留到最后发一条汇总提示用。**校验顺序与旧版逐字一致**，一个字都没动。
        /// </summary>
        internal static WithdrawResult Withdraw(World world, EntityPlayer player, Vector3i pos, int slot, int requestedCount, out int movedCount, bool suppressFeedback)
        {
            movedCount = 0;
            if (world == null || player == null || !SnCfg.EnableWithdraw) return WithdrawResult.NoChest;

            ZoneContext ctx = ClaimZone.Build(world, player);
            if (ctx.Own.Count == 0) return WithdrawResult.NoClaim;
            if (ClaimZone.Check(world, ctx, pos, player) == ZoneState.OutOfRange) return WithdrawResult.OutOfZone;

            TileEntityLootContainer te = null;
            try { te = world.GetTileEntity(pos) as TileEntityLootContainer; } catch { te = null; }
            // v1.1.33：非网络箱（工作台/POI/载具储物）即使坐标来自残留注册数据也拒绝取出。
            if (!SnContainers.IsNetworkChest(te)) return WithdrawResult.NoChest;

            if (!ChestIndex.CanAccess(te, SnPlayers.GetId(player))) return WithdrawResult.Locked;

            ItemStack[] arr = te.items;
            if (arr == null || slot < 0 || slot >= arr.Length) return WithdrawResult.BadSlot;
            ItemStack st = arr[slot];
            if (st == null || st.IsEmpty()) return WithdrawResult.Empty;

            // v1.2.1：物品名必须在任何 Clear 之前取。
            // 整组取出时 moving 与 st 是同一个实例，PlayerSlots.Add 末尾会对它调 Clear()，
            // 清空后 itemValue.type 变 0 —— 这正是日志里那批 "取出 5 x item#0" 的成因。
            string itemName = Name(st);
            int entryType = 0;
            try { entryType = st.itemValue.type; } catch { }
            int entryCount = st.count;
            bool diag = SnCfg.EnableWithdrawDiag;

            // 部分取出：先克隆出「本次要搬的量」，Add 只动这个临时堆；
            // 搬多少就从源槽扣多少，源槽数据始终在本方法里显式写回。
            bool partial = requestedCount > 0 && requestedCount < st.count;
            ItemStack moving = partial ? st.Clone() : st;
            if (partial) moving.count = requestedCount;

            if (diag)
            {
                SnLog.Info("[DIAG] 取出开始 item=" + itemName + " type=" + entryType
                    + " count=" + entryCount + " req=" + requestedCount + " partial=" + partial
                    + " ← " + pos.ToString() + " 槽 " + slot);
            }

            var slots = new PlayerSlots(player, false);   // 取出只进背包，不动工具带
            int moved = slots.Add(moving);
            if (moved <= 0)
            {
                // v1.2.1：一个槽都没落地就不动源槽（旧版此时 moved 仍可能虚高 → 物品凭空消失）。
                if (diag)
                {
                    SnLog.Info("[DIAG] 取出结束（未落地，源槽保留）moved=0"
                        + " bagSlotLen=" + slots.BagArrayLength + " playerSlots=" + slots.Count
                        + " readbackOk=" + slots.LastReadbackOk + "/" + slots.LastWrites
                        + " 源槽=" + (st == null ? "null" : st.itemValue.type + "/" + st.count));
                }
                return WithdrawResult.BagFull;
            }

            movedCount = moved;
            if (partial)
            {
                int left = st.count - moved;
                if (left > 0)
                {
                    ItemStack remain = st.Clone();
                    remain.count = left;
                    arr[slot] = remain;
                }
                else
                {
                    st.Clear();
                    arr[slot] = st;
                }
            }
            else if (st.count <= 0)
            {
                st.Clear();
            }
            te.SetModified();

            // 成功汇总：一行，名字取自 Clear 之前（原先这里是 Name(st)，整组路径下永远 item#0）。
            SnLog.Info("取出 " + moved + " x " + itemName + " ← " + pos.ToString() + " 槽 " + slot
                       + (partial ? "（请求 " + requestedCount + "）" : ""));

            if (diag)
            {
                ItemStack srcNow = null;
                try { srcNow = arr[slot]; } catch { srcNow = null; }
                SnLog.Info("[DIAG] 取出 item=" + itemName + " type=" + entryType
                    + " req=" + requestedCount + " partial=" + partial + " moved=" + moved
                    + " bagSlotLen=" + slots.BagArrayLength + " playerSlots=" + slots.Count
                    + " readbackOk=" + slots.LastReadbackOk + "/" + slots.LastWrites
                    + " 源槽=" + (srcNow == null ? "null" : srcNow.itemValue.type + "/" + srcNow.count));
            }

            // v1.3.6：跨箱循环里 suppressFeedback=true —— 逐槽不弹提示、不刷 UI，
            // 由外层 TakeAcross 在循环结束后发**一条**汇总（否则一次取出会刷出十几条提示）。
            if (!suppressFeedback)
            {
                // v1.2.2：屏幕下方一句话反馈（一次只取一种物品，所以保留物品名）。
                try { StorageNetUi.ToastWithdraw(itemName, moved, partial); }
                catch (Exception e) { WarnOnce("toast-withdraw", "取出提示异常：" + e.Message); }

                // v1.2.1：背包窗没开时没人消费背包变更事件 → 必须显式刷新（详见方法注释）。
                RefreshInventoryUi(player);
            }
            return WithdrawResult.Ok;
        }

        /// <summary>
        /// v1.3.6：跨箱凑数取出。按候选槽（已按距离近→远排序）逐个调 Withdraw，累计到凑够 want
        /// （want &lt;= 0 = 该行全部可取的量）。所有校验仍由 Withdraw 自己做、顺序不变；
        /// 这里只负责循环、累计、遇背包满立即停，以及循环结束后**一次**汇总反馈。
        ///
        /// 返回值：最后一次 Withdraw 的结果（外层据此区分「已空/已锁/无领地」等原因）；
        /// movedCount = 实际取出件数，chestCount = 实际取到货的箱子数，bagFull = 是否因背包满中断。
        /// </summary>
        internal static WithdrawResult TakeAcross(World world, EntityPlayer player, SearchRow row, int want,
            out int movedCount, out int chestCount, out bool bagFull)
        {
            movedCount = 0;
            chestCount = 0;
            bagFull = false;
            if (world == null || player == null || row == null || !SnCfg.EnableWithdraw) return WithdrawResult.NoChest;

            var chests = new List<Vector3i>(8);
            WithdrawResult last = WithdrawResult.Ok;

            for (int i = 0; i < row.Cands.Count; i++)
            {
                SlotCand c = row.Cands[i];
                if (!c.Accessible || c.Count <= 0) continue;
                int remain = (want > 0) ? (want - movedCount) : 0;
                if (want > 0 && remain <= 0) break;

                // want > 0：把「还差多少」原样交给 Withdraw —— 请求量 >= 该槽存量时它按整组取，
                //           小于存量时按部分取，绝不会多取。
                // want <= 0：传 0 = 整组（旧行为）。
                int req = (want > 0) ? remain : 0;
                int one = 0;
                WithdrawResult wr = Withdraw(world, player, c.Pos, c.Slot, req, out one, true);
                last = wr;
                if (wr == WithdrawResult.Ok && one > 0)
                {
                    movedCount += one;
                    bool seen = false;
                    for (int k = 0; k < chests.Count; k++) { if (chests[k].Equals(c.Pos)) { seen = true; break; } }
                    if (!seen) chests.Add(c.Pos);
                }
                else if (wr == WithdrawResult.BagFull)
                {
                    bagFull = true;
                    break;
                }
                else if (wr == WithdrawResult.NoClaim || wr == WithdrawResult.OutOfZone)
                {
                    if (movedCount <= 0) return wr;      // 整行都取不到：直接把原因交回调用方
                }
                // 其余（已空 / 已锁 / 槽位失效）说明这条候选已过期，跳过继续下一个槽
            }
            chestCount = chests.Count;

            if (movedCount > 0)
            {
                try { StorageNetUi.ToastWithdraw(row.SampleName, movedCount, (want > 0 && movedCount < want), chests.Count); }
                catch (Exception e) { WarnOnce("toast-withdraw", "取出提示异常：" + e.Message); }
                RefreshInventoryUi(player);
                if (SnLog.Once("take-across"))
                    SnLog.Info("跨箱取出：一次取 " + movedCount + " 件（" + chests.Count + " 个箱，候选槽 " + row.Cands.Count + "）");
            }
            return last;
        }

        /// <summary>
        /// v1.2.1：取出成功后**显式**刷新玩家物品栏 UI。
        ///
        /// 为什么要显式刷新（反编译实证，Assembly-CSharp，产物 _decomp/full 与 snprobe/full 同一份）：
        ///   · Bag.SetSlot → onBackpackChanged()（Bag L161078-161088）
        ///   · Inventory 构造里 bag.OnBackpackItemsChangedInternal += callInventoryChanged（L134885）
        ///   · 背包窗 XUiC_Backpack.OnOpen **订阅** xui.PlayerInventory.OnBackpackItemsChanged（L359568），
        ///     OnClose **摘除**（L359575）—— 订阅只在背包窗开着时存在。
        ///   · 本模组的搜索/取出界面是 Hub 的 IMGUI 覆盖层，此时原生背包窗通常是关的
        ///     ⇒ 背包变更事件照常触发，但没有任何订阅者去重画格子
        ///     ⇒ 玩家看到「物品没进背包」（实际已进，用户 2026-10-29 已亲测确认）。
        ///   · 所以正确修法是**让窗口显式重读数据**，而不是再触发一次事件：
        ///     XUiC_Backpack.RefreshBackpackSlots() = SetStacks(GetSlots()) + IsDirty（L359518-359522），
        ///     其中 GetSlots() 走 xui.PlayerInventory.GetBackpackItemStacks()（L359530-359533），
        ///     读的是真实背包内容，不是视图缓存。
        ///
        /// 只做两件最小动作，不碰别的窗口：
        ///   ① 每个 XUiC_Backpack 调 RefreshBackpackSlots() —— 背包格；
        ///   ② XUiC_BackpackWindow 标脏 —— 负重/容量这些绑定在窗口 RefreshBindings 时重算。
        /// 两者都找不到（例如大修把背包窗换成别的类）才退化成 RefreshAllWindows() 兜底，
        /// 保证「至少刷了一次」而不是静默什么都不做。
        /// RefreshAllWindows 本身只把所有窗口组标脏（XUi L466495-466504 里只有 SetAllChildrenDirty），
        /// 不开窗、不关窗、不动输入态，因此不存在误伤。
        /// 服务端 / 远端玩家没有本地 UI：player 不是 EntityPlayerLocal 就直接跳过。
        /// </summary>
        private static void RefreshInventoryUi(EntityPlayer player)
        {
            EntityPlayerLocal local = player as EntityPlayerLocal;
            if (local == null) return;                                  // 服务端 / 非本地玩家：没有 UI 可刷
            try
            {
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(local);  // L182169
                if (ui == null)
                {
                    WarnOnce("refresh-ui-noui", "取不到本地 UI（LocalPlayerUI.GetUIForPlayer 返回 null），跳过物品栏刷新");
                    return;
                }
                XUi xui = ui.xui;
                if (xui == null)
                {
                    WarnOnce("refresh-ui-noxui", "LocalPlayerUI.xui 为空，跳过物品栏刷新");
                    return;
                }

                int bags = 0;
                try
                {
                    List<XUiC_Backpack> list = xui.GetChildrenByType<XUiC_Backpack>();   // XUi L466651-466659
                    if (list != null)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            XUiC_Backpack bp = list[i];
                            if (bp == null) continue;
                            bp.RefreshBackpackSlots();                                   // L359518
                            bags++;
                        }
                    }
                }
                catch (Exception e) { WarnOnce("refresh-ui-bag", "刷新背包格失败：" + e.Message); }

                bool window = false;
                try
                {
                    XUiC_BackpackWindow win = xui.GetChildByType<XUiC_BackpackWindow>(); // XUi L466638
                    if (win != null) { win.IsDirty = true; window = true; }              // IsDirty: XUiController L358121
                }
                catch (Exception e) { WarnOnce("refresh-ui-win", "标记背包窗脏位失败：" + e.Message); }

                if (bags == 0 && !window)
                {
                    try
                    {
                        xui.RefreshAllWindows();                                     // XUi L466495
                        WarnOnce("refresh-ui-all", "未找到背包窗控件，改为全窗口标脏刷新（兜底）");
                    }
                    catch (Exception e) { WarnOnce("refresh-ui-allerr", "全窗口刷新失败：" + e.Message); }
                }

                if (SnLog.Once("refresh-ui-first"))
                    SnLog.Info("取出后已显式刷新物品栏 UI（背包格 " + bags + " 处，窗口标脏=" + window + "）");
            }
            catch (Exception e)
            {
                WarnOnce("refresh-ui-outer", "刷新物品栏 UI 异常（不影响取出本身）：" + e.Message);
            }
        }

        /// <summary>同一类提示本会话只打一次（限流）。</summary>
        private static void WarnOnce(string key, string msg)
        {
            if (SnLog.Once(key)) SnLog.Warn("" + msg);
        }

        // ===== v1.2.3：拼音 / 首字母简写搜索 =====
        //
        // 数据契约（数据由另一路产出，本文件只读）：Config\1_storage_net_pinyin.csv，UTF-8，CRLF，逗号分隔
        //   char    单个汉字
        //   pinyin  去声调全拼（ü 写 v），只取词库第一读音
        //   initial 该行 pinyin 的首字母（小写）
        // 查不到读音的字不进表 —— 运行时就按「没有拼音」处理（全拼里原样保留该字，简写里跳过）。

        private const string PinyinRelPath = "Config\\1_storage_net_pinyin.csv";

        /// <summary>字 → [全拼, 首字母]。表空表示没有拼音数据，一切退回中文子串匹配。</summary>
        private static readonly Dictionary<char, string[]> s_py = new Dictionary<char, string[]>();

        /// <summary>itemValue.type → [full, initials]。惰性计算，一次搜索只算一次。</summary>
        private static readonly Dictionary<int, string[]> s_pyCache = new Dictionary<int, string[]>(512);

        /// <summary>
        /// 加载拼音表（由 StorageNetInit 在启动时调用一次）。
        /// 文件缺失 / 空表 / 全行非法 都必须安静退回纯中文子串匹配：不抛、不报 ERR，只打一条 INFO。
        /// </summary>
        internal static void LoadPinyinTable(string modPath)
        {
            s_py.Clear();
            s_pyCache.Clear();

            if (string.IsNullOrEmpty(modPath))
            {
                SnLog.Info("拼音表未加载（模组路径为空），搜索退回中文子串匹配");
                return;
            }

            string path = System.IO.Path.Combine(modPath, PinyinRelPath);
            if (!System.IO.File.Exists(path))
            {
                SnLog.Info("未找到拼音表 Config\\1_storage_net_pinyin.csv，搜索退回中文子串匹配（功能不受影响）");
                return;
            }

            string[] lines;
            try { lines = SnCfg.ReadAllTextUtf8(path).Split(new char[] { '\n' }); }
            catch (Exception e)
            {
                SnLog.Info("拼音表读取失败（退回中文子串匹配）：" + e.Message);
                return;
            }

            int bad = 0, dup = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (raw == null) continue;
                if (raw.EndsWith("\r", StringComparison.Ordinal)) raw = raw.Substring(0, raw.Length - 1);
                string trimmed = raw.Trim();
                if (trimmed.Length == 0) continue;
                // 注释行判定：必须是「以 # 开头**且不含逗号**」。
                // 2026-11-03 实测修正：原判定只看首字符 '#'，会把真实物品
                // 「#FireKlean牌枪润滑油」当成注释丢弃。
                if (trimmed[0] == '#' && trimmed.IndexOf(',') < 0) continue;

                List<string> cols = SplitCsv(trimmed);
                if (cols.Count < 3) { bad++; continue; }
                string cs = cols[0].Trim();
                if (cs.Equals("char", StringComparison.OrdinalIgnoreCase)) continue;    // 表头
                string py = cols[1].Trim().ToLowerInvariant();
                string ini = cols[2].Trim().ToLowerInvariant();
                if (cs.Length != 1) { bad++; continue; }
                if (py.Length == 0) { bad++; continue; }
                if (ini.Length == 0) ini = py.Substring(0, 1);
                char c = cs[0];
                if (s_py.ContainsKey(c)) { dup++; continue; }
                s_py[c] = new string[] { py, ini };
            }

            if (s_py.Count == 0)
            {
                SnLog.Info("拼音表为空（" + bad + " 行非法），搜索退回中文子串匹配");
                return;
            }
            SnLog.Info("拼音表已加载：" + s_py.Count + " 个字"
                + (bad > 0 ? "（跳过 " + bad + " 个非法行）" : "")
                + (dup > 0 ? "（重复字 " + dup + " 个，取首条）" : "")
                + "，搜索支持全拼与首字母简写");
        }

        /// <summary>纯函数：一个名字的 [全拼, 首字母]。表里没有的字：全拼原样保留、简写跳过。</summary>
        internal static string[] PinyinOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var full = new System.Text.StringBuilder(name.Length * 4);
            var ini = new System.Text.StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                string[] e;
                if (s_py.TryGetValue(c, out e))
                {
                    full.Append(e[0]);
                    if (e[1].Length > 0) ini.Append(e[1]);
                }
                else
                {
                    full.Append(c);      // 关键：不跳过，否则「卵石」这种短词的全拼会误命中别的词
                }
            }
            return new string[] { full.ToString(), ini.ToString() };
        }

        /// <summary>按 type 取缓存（惰性计算一次）。表空时返回 null —— 调用方直接走原路径。</summary>
        private static string[] GetPinyin(int type, string nm)
        {
            if (s_py.Count == 0) return null;
            string[] v;
            if (s_pyCache.TryGetValue(type, out v)) return v;
            try { v = PinyinOf(nm); } catch { v = null; }
            s_pyCache[type] = v;
            return v;
        }

        /// <summary>
        /// 匹配判定（纯函数，便于离线验证）。
        /// 返回 0 = 不匹配；1 = 子串命中；2 = 全拼命中；3 = 首字母简写命中。
        /// 顺序：先原行为（中文子串 / 英文名，忽略大小写）；只有「filter 全是 ASCII 字母或数字」
        /// 且拼音表里有数据时，才追加全拼 / 简写两条。
        /// </summary>
        internal static int MatchKind(string nm, string f, string fLower, bool asciiOnly, string[] py)
        {
            if (string.IsNullOrEmpty(f)) return 1;
            if (!string.IsNullOrEmpty(nm) && nm.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            if (!asciiOnly || py == null || py.Length < 2) return 0;
            if (py[0].Length > 0 && py[0].IndexOf(fLower, StringComparison.Ordinal) >= 0) return 2;
            if (py[1].Length > 0 && py[1].IndexOf(fLower, StringComparison.Ordinal) >= 0) return 3;
            return 0;
        }

        /// <summary>filter 是否全为 ASCII 字母或数字（拼音/简写只在纯 ASCII 输入下生效）。</summary>
        internal static bool IsAsciiAlnum(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>极简 CSV 行切分（与 TagCatalog 同款：支持双引号包裹与 "" 转义）。</summary>
        private static List<string> SplitCsv(string line)
        {
            var cols = new List<string>(4);
            if (line == null) return cols;
            var sb = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    }
                    else sb.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { cols.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(ch);
            }
            cols.Add(sb.ToString());
            return cols;
        }
    }
}
