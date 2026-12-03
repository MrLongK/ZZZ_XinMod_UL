using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 玩家可倾倒槽位的统一视图。
    /// 7DTD 的玩家物品分两处：工具带 = player.inventory（PUBLIC_SLOTS 格），背包 = player.bag（默认 45 格）。
    /// 两者 API 不同（inventory 用 GetItem/SetItem，bag 用 GetSlots/SetSlot），这里抹平。
    /// </summary>
    internal sealed class PlayerSlots
    {
        private readonly EntityPlayer _player;
        private readonly int _invCount;
        private readonly int _bagCount;

        // v1.2.1：最近一次 Add 的写入/回读统计（Withdraw 的诊断汇总行用）。
        internal int LastWrites;
        internal int LastReadbackOk;
        internal int LastReadbackFail;

        internal EntityPlayer Player { get { return _player; } }

        internal PlayerSlots(EntityPlayer player, bool includeBelt)
        {
            _player = player;
            if (includeBelt && player.inventory != null)
            {
                try { _invCount = player.inventory.PUBLIC_SLOTS; } catch { _invCount = 0; }
            }
            if (player.bag != null)
            {
                try { _bagCount = player.bag.SlotCount; } catch { _bagCount = 0; }
            }
        }

        internal int Count { get { return _invCount + _bagCount; } }
        internal int BeltCount { get { return _invCount; } }

        internal ItemStack Get(int i)
        {
            if (i < 0) return null;
            if (i < _invCount)
            {
                try { return _player.inventory.GetItem(i); } catch { return null; }
            }
            int b = i - _invCount;
            if (b >= _bagCount) return null;
            try
            {
                ItemStack[] arr = _player.bag.GetSlots();
                return arr == null || b >= arr.Length ? null : arr[b];
            }
            catch { return null; }
        }

        internal void Set(int i, ItemStack st)
        {
            if (i < 0) return;
            if (i < _invCount)
            {
                try { _player.inventory.SetItem(i, st); } catch (Exception e) { SnLog.Err("写工具带失败: " + e.Message); }
                return;
            }
            int b = i - _invCount;
            if (b >= _bagCount) return;
            try { _player.bag.SetSlot(b, st); } catch (Exception e) { SnLog.Err("写背包失败: " + e.Message); }
        }

        /// <summary>
        /// v1.2.1：写入后**回读校验**的唯一入口（P0 数据丢失的硬加固）。
        ///
        /// 为什么原来的 Set 不够：反编译实证 Bag.SetSlot（Bag.decompiled L161078-161088）是
        ///     if (index &lt; items.Length) { items[index] = _stack; if (callChangedEvent) onBackpackChanged(); }
        /// —— **越界时静默 no-op、不抛异常**，而 Set 的 try/catch 只能抓异常。
        /// 结果：Add 把这批数量记进 moved 并从源堆扣掉了，背包其实一个也没进 ⇒ 箱子少了、背包没多。
        /// 现在写前读一次、写后立刻用 Get(i)（= bag.GetSlots()[b]）回读，type 与 count 都对上才算落地。
        /// </summary>
        internal bool SetVerified(int i, ItemStack want)
        {
            if (i < 0) return false;
            ItemStack before = Get(i);
            int bt = before == null ? -1 : before.itemValue.type;
            int bc = before == null ? -1 : before.count;

            Set(i, want);

            ItemStack got = Get(i);
            bool ok = SameContent(want, got);
            LastWrites++;
            if (ok) LastReadbackOk++; else LastReadbackFail++;

            if (SnCfg.EnableWithdrawDiag)
            {
                SnLog.Info("[DIAG] 写槽 i=" + i
                    + " 前=" + bt + "/" + bc
                    + " 写入=" + TypeOf(want) + "/" + CountOf(want)
                    + " 回读=" + TypeOf(got) + "/" + CountOf(got)
                    + " ok=" + (ok ? 1 : 0));
            }
            if (!ok)
            {
                // 限流：同一个槽号本会话只 WARN 一次，别把日志刷爆。
                if (SnLog.Once("setverify-" + i))
                    SnLog.Warn("背包槽写入未落地（不计入取出数量）：槽 " + i
                        + " 期望=" + TypeOf(want) + "/" + CountOf(want)
                        + " 实际=" + TypeOf(got) + "/" + CountOf(got)
                        + " 容器 _bagCount=" + _bagCount + " bagSlots.Length=" + BagArrayLength);
            }
            return ok;
        }

        private static int TypeOf(ItemStack st) { return st == null ? -1 : st.itemValue.type; }
        private static int CountOf(ItemStack st) { return st == null ? -1 : st.count; }

        /// <summary>两个堆的内容是否一致（空 == 空）。</summary>
        internal static bool SameContent(ItemStack want, ItemStack got)
        {
            bool wantEmpty = (want == null) || want.IsEmpty();
            bool gotEmpty = (got == null) || got.IsEmpty();
            if (wantEmpty) return gotEmpty;
            if (gotEmpty) return false;
            try { return got.itemValue.type == want.itemValue.type && got.count == want.count; }
            catch { return false; }
        }

        /// <summary>背包底层数组的真实长度（诊断用；_bagCount 是构造时快照，可能已过期）。</summary>
        internal int BagArrayLength
        {
            get
            {
                try
                {
                    if (_player == null || _player.bag == null) return -1;
                    ItemStack[] arr = _player.bag.GetSlots();
                    return arr == null ? -1 : arr.Length;
                }
                catch { return -1; }
            }
        }

        /// <summary>把一个 ItemStack 塞进玩家（先补残堆再占空槽，严格限堆叠上限）。返回**回读确认落地**的数量。</summary>
        internal int Add(ItemStack from)
        {
            if (from == null || from.IsEmpty()) return 0;
            int max = DumpService.MaxStack(from);
            if (max <= 0) max = 1;
            int moved = 0;
            LastWrites = 0;
            LastReadbackOk = 0;
            LastReadbackFail = 0;
            for (int i = 0; i < Count && from.count > 0; i++)
            {
                ItemStack c = Get(i);
                if (c == null || c.IsEmpty()) continue;
                if (!c.CanStackWith(from)) continue;
                int space = max - c.count;
                if (space <= 0) continue;
                int take = from.count < space ? from.count : space;
                ItemStack ns = c.Clone();
                ns.count += take;
                // v1.2.1：没落地就不计数、不扣源堆（否则就是 P0 的静默丢件）。
                if (!SetVerified(i, ns)) continue;
                from.count -= take;
                moved += take;
            }
            for (int i = 0; i < Count && from.count > 0; i++)
            {
                ItemStack c = Get(i);
                if (c != null && !c.IsEmpty()) continue;
                int take = from.count < max ? from.count : max;
                ItemStack ns = from.Clone();
                ns.count = take;
                if (!SetVerified(i, ns)) continue;
                from.count -= take;
                moved += take;
            }
            if (moved > 0 && from.count <= 0)
            {
                try { from.Clear(); } catch { from.count = 0; }
            }
            return moved;
        }
    }

    internal sealed class DumpResult
    {
        internal bool Throttled;
        internal bool NoClaim;
        internal bool OutOfZone;
        internal int Moved;
        internal int Left;
        internal int ChestsTouched;
        internal string Error;
        internal readonly List<string> Unmatched = new List<string>();

        // ===== v1.2.2：屏幕提示用的按类目聚合 =====
        /// <summary>键 = 标签 id，值 = 该类目**实际写入箱子**的件数（只在按类目路由成功的分支累加）。</summary>
        internal readonly Dictionary<string, int> ByTag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>没存进去的主因：folder_full = 同类目箱存在但装不下；no_chest = 同类目箱根本不存在。</summary>
        internal string LeftReason;
        /// <summary>LeftReason 对应的类目 id（可为空）。</summary>
        internal string LeftTag;
        /// <summary>领地内扫到的挂签箱总数（含锁着的，用于「领地内没有挂签的箱子」）。</summary>
        internal int TaggedChests;
        /// <summary>onlyTag 指定时，该类目下可访问（没锁）的箱数。</summary>
        internal int OnlyTagChests;

        // ===== v1.2.19（Bug5）：倾倒联动银行 =====
        /// <summary>本次全量倾倒实际自动存入银行的货币数（0 = 没存；只在全量倾倒 onlyTag==null 时可能 &gt;0）。</summary>
        internal long Banked;
        /// <summary>银行不可用（XinBank 缺席/存款失败）而保留在背包里的货币数（&gt;0 才提示，绝不丢）。</summary>
        internal long CoinLeft;
        /// <summary>银行不可用（XinBank 缺席/存款失败）且背包里确实有货币被跳过 → 货币保留在背包，提示玩家。</summary>
        internal bool BankUnavailable;
    }

    /// <summary>v1.2.2：一类「没存进去」的原因累计（原因 + 类目 + 件数）。</summary>
    internal sealed class LeftBucket
    {
        internal string Reason;
        internal string TagId;
        internal int Count;
    }

    /// <summary>
    /// 一键倾倒。全部逻辑只在服务端跑（单机＝自己；联机＝主机），客户端只发意图包、收结果。
    /// 流程（v1.2.20 起，用户 2026-11-01 定的规矩）：
    ///   ① 玩家必须在自己的 LCB 保护区内，否则拒绝；
    ///   ② 严格按标签路由：每件物品问「领地内 + 挂签 + 未锁 + 有空间」的箱子「你收不收它」，
    ///      从近到远第一个收的就进（挂签箱的同类残堆会自动被 MergeInto 补满）；
    ///   ③ 判不出分类的物品 → 只进贴「杂项」标签的箱子（TagCatalog 里 misc 本就是兜底类）；
    ///      没有杂项箱 / 杂项箱满了 → **留在背包**并在 toast 里点名，**绝不写未挂签的箱子**。
    /// 旧设计（未挂签箱当「暂存区」承接无法分类的物品）已被用户否决并移除。
    /// </summary>
    internal static class DumpService
    {
        private const float ThrottleSec = 0.5f;
        private static float s_lastTime = -999f;

        internal static void ResetThrottle()
        {
            s_lastTime = -999f;
        }

        internal static DumpResult Dump(World world, EntityPlayer player)
        {
            // v1.2.7：倾倒路径必须自己保证挂签数据已加载 —— 旧版只有「扫描 / 纠正错位」会触发读盘，
            // 于是进世界后直接按热键倾倒时，挂签箱会被当成 0 个（玩家看到的就是「标签总在掉」）。
            try { ChestTagRegistry.EnsureLoaded("dump"); } catch { }
            return Dump(world, player, null);
        }

        /// <summary>
        /// v1.1.1 新增 onlyTag：只倒「属于该分类」的背包物品 —— Hub 里选了某个分类后点「放入该类」走这条。
        /// v1.2.2：本方法只做「跑一次 + 把结果交给屏幕提示」，所有入口（热键 / Hub / API）都在这里统一弹提示。
        /// </summary>
        internal static DumpResult Dump(World world, EntityPlayer player, string onlyTag)
        {
            // v1.2.7：3 参入口同样先保证已加载（Hub「放入该类」走这条），且在任何 Get 之前。
            try { ChestTagRegistry.EnsureLoaded("dump"); } catch { }
            DumpResult res = DumpCore(world, player, onlyTag);
            try { StorageNetUi.ToastForDump(res, onlyTag); }
            catch (Exception e) { SnLog.Warn("倾倒提示异常: " + e.Message); }
            return res;
        }

        private static DumpResult DumpCore(World world, EntityPlayer player, string onlyTag)
        {
            int junkSkipped = 0;                                 // v1.3.4：被跳过的垃圾物品总数
            var junkNames = new HashSet<string>(StringComparer.Ordinal);
            var res = new DumpResult();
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

                PlatformUserIdentifierAbs uid = SnPlayers.GetId(player);
                List<TileEntityLootContainer> zoneChests = CollectZoneChests(world, ctx, player);
                // 先取真实挂签快照，再逐箱校验世代；被隔离的箱子不是「从未贴过标签」。
                for (int i = 0; i < zoneChests.Count; i++)
                {
                    Vector3i p = zoneChests[i].ToWorldPos();
                    if (!string.IsNullOrEmpty(ChestTagRegistry.Get(p))) res.TaggedChests++;
                }
                var slots = new PlayerSlots(player, SnCfg.IncludeToolbelt);
                SnLog.Info("倾倒开始：领地内箱子 " + zoneChests.Count + " 个，可倒槽位 " + slots.Count + " 个，玩家 " + player.EntityName);

                // v1.2.20（用户 2026-11-01）：原「阶段一」整段删除。
                // 旧版在全量倾倒时无条件把背包物品补进「未挂签」箱子的同类残堆 ——
                // 物品在按标签路由之前就被吸走，直接进「没有标签」的箱子，等于绕过分类。
                // 现在一切去向都由下面的标签路由决定；挂签箱自身的残堆仍由 MergeInto 补满。

                // 标签路由：逐件问「挂签箱收不收你」，从近到远第一个收且装得下的就是目标
                var tagged = new List<ChestInfo>();
                for (int i = 0; i < zoneChests.Count; i++)
                {
                    TileEntityLootContainer te = zoneChests[i];
                    if (te == null) continue;
                    Vector3i p = te.ToWorldPos();
                    string tagId = ChestTagRegistry.GetFor(te, p);
                    if (string.IsNullOrEmpty(tagId)) continue;
                    SnTagDef def = TagCatalog.Find(tagId);
                    if (def == null) continue;
                    var info = new ChestInfo();
                    info.Pos = p;
                    info.TagId = def.Id;
                    info.Tag = def;
                    info.Te = te;
                    info.Zone = ZoneState.OwnClaim;
                    info.Loaded = true;
                    info.Capacity = ChestIndex.GetCapacity(te);
                    info.UsedSlots = ChestIndex.CountUsedSlots(te);
                    info.Accessible = ChestIndex.CanAccess(te, uid);
                    info.Distance = Vector3.Distance(player.position, new Vector3(p.x + 0.5f, p.y + 0.5f, p.z + 0.5f));
                    tagged.Add(info);
                    if (onlyTag != null && info.Accessible
                        && string.Equals(def.Id, onlyTag, StringComparison.OrdinalIgnoreCase))
                        res.OnlyTagChests++;
                }
                tagged.Sort(delegate (ChestInfo a, ChestInfo b) { return a.Distance.CompareTo(b.Distance); });

                // ===== v1.2.29（方案一）：以「挂签表」为准，补入区块扫描漏掉的挂签箱 =====
                // 问题：准星 HUD 用 world.GetTileEntity(pos) 逐箱判定，能看到标签；
                // 而倾倒候选来自 CollectZoneChests 的区块扫描（world.GetChunkSync）。
                // 当区块扫描没覆盖到某只箱子时，它虽挂着「杂项」标签却不在候选里，
                // 于是未匹配物品兜底时报「没有杂项箱」—— 显示与路由因此不一致。
                // 修法：用 SnapshotPositions() + world.GetTileEntity 复核补入，
                // 判据与准星一致（SnContainers.Check = 类型 + 领地内 + 世代），
                // 按坐标去重（绝不重复写入），补入数量打一条日志便于核对。
                int addedFromRegistry = 0;
                try
                {
                    var seenPos = new HashSet<Vector3i>();
                    for (int i = 0; i < tagged.Count; i++) seenPos.Add(tagged[i].Pos);
                    List<Vector3i> allTagged = ChestTagRegistry.SnapshotPositions();
                    for (int i = 0; i < allTagged.Count; i++)
                    {
                        Vector3i p = allTagged[i];
                        if (!seenPos.Add(p)) continue;
                        TileEntityLootContainer te;
                        SnChestGate gate = SnContainers.Check(world, ctx, player, p, out te);
                        if (gate != SnChestGate.Ok || te == null) continue;
                        string tagId = ChestTagRegistry.GetFor(te, p);
                        if (string.IsNullOrEmpty(tagId)) continue;
                        SnTagDef def = TagCatalog.Find(tagId);
                        if (def == null) continue;
                        var info = new ChestInfo();
                        info.Pos = p;
                        info.TagId = def.Id;
                        info.Tag = def;
                        info.Te = te;
                        info.Zone = ZoneState.OwnClaim;
                        info.Loaded = true;
                        info.Capacity = ChestIndex.GetCapacity(te);
                        info.UsedSlots = ChestIndex.CountUsedSlots(te);
                        info.Accessible = ChestIndex.CanAccess(te, uid);
                        info.Distance = Vector3.Distance(player.position, new Vector3(p.x + 0.5f, p.y + 0.5f, p.z + 0.5f));
                        tagged.Add(info);
                        addedFromRegistry++;
                        res.TaggedChests++;
                        if (onlyTag != null && info.Accessible
                            && string.Equals(def.Id, onlyTag, StringComparison.OrdinalIgnoreCase))
                            res.OnlyTagChests++;
                    }
                    if (addedFromRegistry > 0)
                    {
                        tagged.Sort(delegate (ChestInfo a, ChestInfo b) { return a.Distance.CompareTo(b.Distance); });
                        SnLog.Info("倾倒候选补入挂签表扫描漏掉的箱子 " + addedFromRegistry
                            + " 个（区块扫描未覆盖，已按 类型+领地+世代 复核；本次候选合计 " + tagged.Count + " 个）");
                    }
                }
                catch (Exception e)
                {
                    SnLog.Warn("挂签表补入异常（不影响已扫描候选）: " + e.Message);
                }

                var missCount = new Dictionary<string, int>(StringComparer.Ordinal);
                var why = new List<LeftBucket>();      // v1.2.2：没存进去的原因分组
                for (int si = 0; si < slots.Count; si++)
                {
                    ItemStack st = slots.Get(si);
                    if (st == null || st.IsEmpty()) continue;
                    // v1.2.19（Bug5）：货币不参与标签路由、不进任何箱子、也不计入"未存入"。
                    // 全量倾倒末尾统一存银行；局部倾倒（onlyTag!=null）原样留在背包。
                    if (BankBridge.IsCoin(st)) continue;

                    ItemClass ic = null;
                    try { ic = ItemClass.GetForId(st.itemValue.type); } catch { ic = null; }

                    // v1.3.4（用户要求）：已标记为「垃圾」的物品不倒入仓库网络。
                    // 「垃圾」标记来自商人一键出售模组（右键背包物品「标记为垃圾」），
                    // 那批物品的命运是"拿去一键出售"，不该被塞进箱子。这里直接留在背包，
                    // 既不计入「未存入」（不是失败），也不产生逐件日志（末尾汇总一次）。
                    string junkName = (ic != null) ? ic.GetItemName() : null;   // JunkStore 存的是内部名（ic.GetItemName），不是本地化名
                    if (SnJunkBridge.IsJunk(junkName))
                    {
                        junkSkipped += st.count;
                        junkNames.Add(junkName);
                        continue;
                    }

                    // v1.2.30：货币与储物容器方块**任何箱子都不收**（含杂项箱），必须在标签路由**之前**挡掉。
                    // 旧口径只跳过 casinoCoin（BankBridge.IsCoin），其它货币（旧纸币 oldCash、dukes）
                    // 会进入路由被所有箱子拒绝，再因「预测分类=misc」被提示成「没有杂项箱」——误导。
                    // 实测（23:26:55 v1.2.29 日志）：旧纸币 x10 → 原因=no_chest → 提示"没有杂项箱"。
                    // 这里统一归入 excluded 原因，提示改为「该物品按安全规则保留在背包」。
                    if (TagCatalog.IsHardExcluded(ic))
                    {
                        string exName = ItemName(ic, st);
                        int exCount = st.count;
                        missCount[exName] = (missCount.ContainsKey(exName) ? missCount[exName] : 0) + exCount;
                        res.Left += exCount;
                        NoteLeft(why, "excluded", null, exCount);
                        SnLog.Info("不入箱（货币/储物容器类，任何箱子都不收）：" + exName
                            + " [" + ItemId(ic, st) + "] x" + exCount);
                        continue;
                    }
                    // v1.2.24：先正常分类、后杂项兜底。旧版按距离把两类箱混在同一轮，
                    // 近的杂项箱会抢收本该进资源/载具等正常分类箱的物品。
                    // 同一堆可以连续装入多只同类箱；每只箱只写它实际接收的数量。
                    while (st != null && !st.IsEmpty() && st.count > 0)
                    {
                        ChestInfo best = FindTarget(tagged, onlyTag, ic, st, false);
                        if (best == null) best = FindTarget(tagged, onlyTag, ic, st, true);
                        if (best == null) break;

                        int moved = MergeInto(best.Te.items, st, true);
                        if (moved <= 0) break;
                        best.Te.SetModified();
                        res.Moved += moved;
                        AddByTag(res, best.TagId, moved);
                        res.ChestsTouched++;
                    }
                    slots.Set(si, st);

                    if (st != null && !st.IsEmpty() && st.count > 0)
                    {
                        if (tagged.Count == 0 && res.TaggedChests > 0)
                        {
                            // 标签快照存在但当前箱体没有采用它（世代不符/类型失效），不能报「从未挂签」。
                            NoteLeft(why, "no_valid_tagged_chest", null, st.count);
                            res.Left += st.count;
                            missCount[ItemName(ic, st)] = (missCount.ContainsKey(ItemName(ic, st)) ? missCount[ItemName(ic, st)] : 0) + st.count;
                            SnLog.Warn("有挂签记录但没有可用挂签箱，物品已保留在背包：" + ItemId(ic, st));
                            continue;
                        }
                        string nm = ItemName(ic, st);
                        int c;
                        missCount.TryGetValue(nm, out c);
                        missCount[nm] = c + st.count;
                        res.Left += st.count;

                        string whyTag;
                        string whyReason = WhyLeft(onlyTag, tagged, ic, out whyTag);
                        NoteLeft(why, whyReason, whyTag, st.count);
                        // 留包必须能追溯到内部名、预测分类和真实原因，不能只给一句笼统提示。
                        SnLog.Info("未入箱：" + nm + " [" + ItemId(ic, st) + "] x" + st.count
                            + "，判定分类=" + (string.IsNullOrEmpty(whyTag) ? "无法判定" : whyTag)
                            + "，原因=" + whyReason);
                    }
                }

                foreach (KeyValuePair<string, int> kv in missCount)
                {
                    res.Unmatched.Add(kv.Key + " x" + kv.Value);
                }

                // v1.2.2：多种原因并存时只报件数最大的那一种（提示只写一行）。
                LeftBucket biggest = null;
                for (int i = 0; i < why.Count; i++)
                    if (biggest == null || why[i].Count > biggest.Count) biggest = why[i];
                if (biggest != null)
                {
                    res.LeftReason = biggest.Reason;
                    res.LeftTag = biggest.TagId;
                }

                // v1.2.19（Bug5）：**仅全量倾倒**（onlyTag==null）末尾把背包/工具带里的货币
                // 一次性存入银行。局部倾倒（Hub「放入该类」）只跳过货币、不自动存——
                // 玩家正在精细整理某一类，不该顺手把钱转走。
                // 货币在上面两阶段已被 IsCoin 无条件跳过（无论开关与否都不进箱）；
                // bank_enabled=false 时安静留背包（玩家主动关闭，不打扰），
                // 只有银行 DLL 意外不可用时才置 BankUnavailable 给一条提示。
                if (onlyTag == null && SnCfg.BankEnabled)
                {
                    EntityPlayerLocal local = player as EntityPlayerLocal;
                    if (local != null)
                    {
                        bool bankMissing;
                        res.Banked = BankBridge.DepositAllCoins(local, out bankMissing);
                        long coinStillInBag = BankBridge.CountPlayerCoins(local);
                        if (coinStillInBag > 0)
                        {
                            // 存款后背包仍有币：银行缺席（反射失败）、或银行内部对账失败没存全。
                            // 两种情形都如实记录"还有多少在背包"，钱绝不丢、也绝不进箱子。
                            res.CoinLeft = coinStillInBag;
                            res.BankUnavailable = true;
                            SnLog.Info("" + coinStillInBag + " 枚货币仍在背包"
                                + (bankMissing ? "（银行未加载，未入箱、未丢失）。" : "（银行未全额接收，未入箱、未丢失）。"));
                        }
                    }
                }

                SnLog.Info("倾倒完成：搬运 " + res.Moved + "，留包 " + res.Left
                    + "，货币存银行 " + res.Banked + "，挂签箱 " + tagged.Count + " 个"
                    + "（严格按标签路由，无法分类的物品只进杂项签箱，未挂签箱不接收倾倒）");
            }
            catch (Exception e)
            {
                res.Error = e.Message;
                SnLog.Err("倾倒异常: " + e);
            }
            if (junkSkipped > 0)
            {
                SnLog.Info("已跳过 " + junkSkipped + " 件「标记为垃圾」的物品（不倒入仓库，留在背包待一键出售）："
                    + string.Join("、", junkNames));
            }
            return res;
        }

        /// <summary>枚举玩家自己 LCB 保护区内的全部储物箱（粗筛按 chunk，精判按 ClaimZone）。</summary>
        internal static List<TileEntityLootContainer> CollectZoneChests(World world, ZoneContext ctx, EntityPlayer player)
        {
            var result = new List<TileEntityLootContainer>(32);
            if (world == null || ctx == null) return result;
            var seen = new HashSet<long>();
            int half = ctx.Half;
            for (int ci = 0; ci < ctx.Own.Count; ci++)
            {
                Vector3i claim = ctx.Own[ci];
                int cx0 = World.toChunkXZ(claim.x - half);
                int cx1 = World.toChunkXZ(claim.x + half);
                int cz0 = World.toChunkXZ(claim.z - half);
                int cz1 = World.toChunkXZ(claim.z + half);
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    for (int cz = cz0; cz <= cz1; cz++)
                    {
                        long key = ((long)cx << 32) ^ (uint)cz;
                        if (!seen.Add(key)) continue;
                        Chunk chunk = null;
                        try { chunk = world.GetChunkSync(cx, cz) as Chunk; } catch { chunk = null; }
                        if (chunk == null) continue;
                        if (chunk.tileEntities == null || chunk.tileEntities.list == null) continue;
                        List<TileEntity> list = chunk.tileEntities.list;
                        for (int i = 0; i < list.Count; i++)
                        {
                            var loot = list[i] as TileEntityLootContainer;
                            // v1.1.33：必须是玩家固定储物箱；工作站（feature 容器根本不是这个类型）、
                            // POI 容器、载具/无人机实体储物一律不参与倾倒（旧版会把东西倒进领地内的 POI 箱）。
                            if (!SnContainers.IsNetworkChest(loot)) continue;
                            Vector3i p;
                            try { p = loot.ToWorldPos(); } catch { continue; }
                            if (ClaimZone.Check(world, ctx, p, player) == ZoneState.OutOfRange) continue;
                            result.Add(loot);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// 把 from 里的物品并进 arr。allowEmptySlots=false 时只补同类残缺堆，
        /// true 时先补残堆、再允许占空槽（标签路由用 true）。返回实际搬运数量。
        /// 全程按 Stacknumber 限流，不使用原版 AddToItemStackArray（它会无视堆叠上限把整叠倒进一堆）。
        /// </summary>
        internal static int MergeInto(ItemStack[] arr, ItemStack from, bool allowEmptySlots)
        {
            if (arr == null || from == null || from.IsEmpty()) return 0;
            int max = MaxStack(from);
            if (max <= 0) max = 1;
            int moved = 0;

            for (int i = 0; i < arr.Length && from.count > 0; i++)
            {
                ItemStack c = arr[i];
                if (c == null || c.IsEmpty()) continue;
                if (!c.CanStackWith(from)) continue;
                int space = max - c.count;
                if (space <= 0) continue;
                int take = from.count < space ? from.count : space;
                c.count += take;
                from.count -= take;
                moved += take;
            }

            if (allowEmptySlots)
            {
                for (int i = 0; i < arr.Length && from.count > 0; i++)
                {
                    if (arr[i] != null && !arr[i].IsEmpty()) continue;
                    int take = from.count < max ? from.count : max;
                    ItemStack ns = from.Clone();
                    ns.count = take;
                    arr[i] = ns;
                    from.count -= take;
                    moved += take;
                }
            }

            if (moved > 0 && from.count <= 0)
            {
                try { from.Clear(); } catch { from.count = 0; }
            }
            return moved;
        }

        // ===== v1.2.2：屏幕提示用的聚合辅助（只被 Dump 调用）=====

        /// <summary>按类目累加「实际写入的件数」。这是 ByTag 的**唯一**写入点。</summary>
        private static void AddByTag(DumpResult res, string tagId, int count)
        {
            if (res == null || count <= 0 || string.IsNullOrEmpty(tagId)) return;
            int v;
            res.ByTag.TryGetValue(tagId, out v);
            res.ByTag[tagId] = v + count;
        }

        private static void NoteLeft(List<LeftBucket> why, string reason, string tagId, int count)
        {
            if (why == null || count <= 0) return;
            for (int i = 0; i < why.Count; i++)
            {
                if (string.Equals(why[i].Reason, reason, StringComparison.Ordinal)
                    && string.Equals(why[i].TagId, tagId, StringComparison.OrdinalIgnoreCase))
                {
                    why[i].Count += count;
                    return;
                }
            }
            var b = new LeftBucket();
            b.Reason = reason;
            b.TagId = tagId;
            b.Count = count;
            why.Add(b);
        }

        /// <summary>第一轮只允许正常分类；第二轮才允许 misc，避免杂项箱按距离抢先。</summary>
        private static ChestInfo FindTarget(List<ChestInfo> tagged, string onlyTag, ItemClass ic,
            ItemStack st, bool miscPass)
        {
            if (tagged == null || st == null || st.IsEmpty()) return null;
            List<StorageRouteChest> candidates = RouteCandidates(tagged, st);
            StorageRouteResult route = StorageRouteLogic.Find(candidates, onlyTag,
                BuildAcceptor(candidates, ic, miscPass, true), miscPass);
            return route.Index >= 0 && route.Index < tagged.Count ? tagged[route.Index] : null;
        }

        /// <summary>
        /// v1.2.31：所有路由共用严格杂项判定。
        /// 领地里缺少专属箱、或物品仅有"词缀令牌"等笼统名称线索，都不能把
        /// 参与配方或可归入前置类别的物品转送杂项。真正的严格杂项仍由第二轮接收；
        /// 其它未接收物品保留背包，并由 WhyLeft 报告真实类别或无法分类。
        /// </summary>
        private static Func<string, bool> BuildAcceptor(List<StorageRouteChest> candidates, ItemClass ic,
            bool miscPass, bool logFallback)
        {
            return delegate (string tagId) { return TagCatalog.Accepts(tagId, ic); };
        }

        private static List<StorageRouteChest> RouteCandidates(List<ChestInfo> tagged, ItemStack st)
        {
            var result = new List<StorageRouteChest>(tagged.Count);
            for (int i = 0; i < tagged.Count; i++)
            {
                ChestInfo info = tagged[i];
                result.Add(new StorageRouteChest
                {
                    TagId = info.TagId,
                    Accessible = info.Accessible,
                    HasSpace = HasSpaceFor(info.Te, st)
                });
            }
            return result;
        }

        /// <summary>按本次真实扫描结果区分「没箱、箱满、无权限、排除入箱」，不再统一写成没挂签。</summary>
        private static string WhyLeft(string onlyTag, List<ChestInfo> tagged, ItemClass ic, out string tagId)
        {
            string predicted = null;
            try { predicted = TagCatalog.TagOf(ic); } catch { predicted = null; }
            if (TagCatalog.IsHardExcluded(ic))
            {
                tagId = null;
                return "excluded";
            }
            if (tagged == null || tagged.Count == 0)
            {
                tagId = onlyTag;
                return "no_tagged_chest";
            }
            if (TagCatalog.Normalize(onlyTag) == "misc" && !TagCatalog.Accepts("misc", ic))
            {
                tagId = null;
                return "strict_misc_ineligible";
            }
            return StorageRouteLogic.LeftReason(RouteCandidates(tagged, null), onlyTag, predicted, ic != null,
                BuildAcceptor(RouteCandidates(tagged, null), ic, true, false), out tagId);
        }

        private static string ItemId(ItemClass ic, ItemStack st)
        {
            try { if (ic != null) return ic.GetItemName(); } catch { }
            return st == null ? "unknown" : "item#" + st.itemValue.type;
        }

        internal static int MaxStack(ItemStack st)
        {
            try
            {
                ItemClass ic = ItemClass.GetForId(st.itemValue.type);
                if (ic == null || ic.Stacknumber == null) return 1;
                return ic.Stacknumber.Value;
            }
            catch { return 1; }
        }

        internal static bool HasSpaceFor(TileEntityLootContainer te, ItemStack st)
        {
            if (te == null || st == null || st.IsEmpty()) return false;
            ItemStack[] arr = te.items;
            if (arr == null) return false;
            int max = MaxStack(st);
            for (int i = 0; i < arr.Length; i++)
            {
                ItemStack c = arr[i];
                if (c == null || c.IsEmpty()) return true;
                if (c.CanStackWith(st) && c.count < max) return true;
            }
            return false;
        }

        internal static string ItemName(ItemClass ic, ItemStack st)
        {
            try
            {
                if (ic != null)
                {
                    string n = ic.GetLocalizedItemName();
                    if (!string.IsNullOrEmpty(n)) return n;
                }
                return "item#" + st.itemValue.type;
            }
            catch { return "item#" + st.itemValue.type; }
        }
    }
}
