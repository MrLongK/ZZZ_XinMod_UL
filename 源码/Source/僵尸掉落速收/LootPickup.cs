// ============================================================================
//  僵尸掉落速收（LootPickup）—— 一键收集附近的僵尸掉落物
//  作者：Xinyu莘禹
//  形态：原生 mod DLL（IModApi），部署为 <模组根>\6_XinLootPickup.dll
//  热键：默认 LeftAlt+R（配置项，改键不用重编译）
//
//  ┌─ 红线（硬性，不可违反）────────────────────────────────────────────┐
//  │ 只收"僵尸掉落"的战利品包与"丧尸尸体容器"，绝不搜刮箱子等世界容器。 │
//  │                                                                  │
//  │ 结构性保证：本文件的数据源**唯一**是 World.Entities.list（世界里  │
//  │ 作为"实体"存在的东西），全程**不调用** World.GetTileEntity /        │
//  │ GetTileEntitiesInBounds —— 箱子在世界里是 TileEntity，只能按区块    │
//  │ 坐标从这两个方法取，本文件一次都不碰 ⇒ 不存在"误搜箱子"的代码路径。│
//  │ 静态自检：tools\check_lootpickup_redline.ps1 会 grep 断言这一点。   │
//  └──────────────────────────────────────────────────────────────────┘
//
//  一个必须写清的容易误判点：
//    EntityLootContainer.lootContainer 字段的**类型**恰好是 TileEntityLootContainer，
//    因为引擎复用了同一个容器类来表示"实体随身带的容器"。但它是
//    EntityLootContainer.OnUpdateEntity() 里 new TileEntityLootContainer((Chunk)null)
//    造出来的，不进世界的 TileEntity 表、没有方块坐标、不参与 lootContainerOpened。
//    ⇒ "字段类型是 TileEntityLootContainer" ≠ "在搜地图上的箱子"。
//    判定一律以 **实体 CLR 类型 + 实体类名** 为准，不看容器类型。
//
//  判定的三道闸（缺一不可）：
//    ① CLR 类型必须是 EntityLootContainer（世界实体，EntityItem 派生）；
//    ② 实体类名在僵尸包白名单里（9 种原版 EntityLootContainer{Regular..Plague}），
//       或（可配置）以 EntityLootContainer 开头且不在排除表；
//    ③ 排除表显式拒绝玩家掉落袋 / 载具掉落袋（DroppedLootContainer 等）——
//       它们和僵尸包是同一个 CLR 类型，只能靠类名分开。
//    类名取不到时**保守拒绝**：宁可这一次不收，也不冒险误收。
//
//  丧尸尸体容器（v1.1.0 起纳入自动搜索）走另一条判定链，不合流到上面三道闸：
//    ① CLR 类型同时满足 EntityAlive + EntityZombie，且 IsDead()（死亡态＝尸体）；
//       玩家背包 / 动物 / 商人 / 载具都在这条分支上，靠类型挡掉。
//    ② 半径内；容器由 GetCorpseContainer() 惰性创建（复刻引擎 World.GetTileEntity(int) 的四步）。
//    ③ 搜索完且容器已空 ⇒ MarkToUnload() 自动清除（可关：收完清尸=false）。
//       玩家正开着界面 / 容器被锁定 ⇒ 不清；容器里还有残留战利品 ⇒ 不清。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

public static class LootCfg
{
    public const string FileName = "6_XinLootPickup.cfg";

    public static string ModPath;

    // 总开关
    public static bool Enabled = true;

    // 热键（KeyCode 写法，支持 修饰键+主键，如 LeftAlt+R / LeftControl+F7）
    public static string Hotkey = "LeftAlt+R";

    // 收集半径（米）
    public static float Range = 20f;

    // 是否也收"丧尸尸体容器"（死亡态 EntityAlive 自带的容器）。
    // v1.1.0 起默认开（用户要求：按 ALT+R 时在原有战利品搜索之上，把丧尸尸体容器一起搜）。
    // 只认 EntityZombie 的死亡态；玩家背包 / 动物 / 商人 / 载具不在范围内。
    public static bool IncludeCorpses = true;

    // 搜索完尸体容器后是否自动清除这具丧尸尸体。
    // 判定口径（2026-11-09 用户确定）：只清"容器已空"的尸体 —— 收完了或本来就空；
    // 容器里还有战利品没搬走（背包满）、或玩家正开着它 ⇒ 保留原地，绝不清掉未取的战利品。
    public static bool RemoveCorpses = true;

    // 收空后是否让战利品包立刻消失（等价于"玩家把它搜空了"）
    public static bool RemoveWhenEmpty = true;

    // 是否放行模组追加的僵尸包（类名以 EntityLootContainer 开头且不在排除表）
    public static bool AllowModdedBags = true;

    // 每个战利品包记一行明细
    public static bool Verbose = true;

    // 范围诊断日志间隔（秒，0=关闭）。排查"为什么没收到"用它。
    public static float DiagInterval = 0f;

    private static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "开" || v == "是") return true;
        if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "关" || v == "否") return false;
        return def;
    }

    private static float ParseFloat(string v, float def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        float f;
        if (float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
        return def;
    }

    public static void Load()
    {
        try
        {
            if (!string.IsNullOrEmpty(ModPath))
            {
                string p = Path.Combine(ModPath, FileName);
                if (File.Exists(p))
                {
                    foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (k == "开启") Enabled = ParseBool(v, Enabled);
                        else if (k == "收集热键") Hotkey = v;
                        else if (k == "收集半径") Range = ParseFloat(v, Range);
                        else if (k == "含僵尸尸体") IncludeCorpses = ParseBool(v, IncludeCorpses);
                        else if (k == "收完清尸") RemoveCorpses = ParseBool(v, RemoveCorpses);
                        else if (k == "收空后移除容器") RemoveWhenEmpty = ParseBool(v, RemoveWhenEmpty);
                        else if (k == "放行模组僵尸包") AllowModdedBags = ParseBool(v, AllowModdedBags);
                        else if (k == "详细日志") Verbose = ParseBool(v, Verbose);
                        else if (k == "诊断间隔") DiagInterval = ParseFloat(v, DiagInterval);
                    }
                }
                else
                {
                    Save();
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Err("读取配置失败: " + e.Message);
        }

        Range = Mathf.Clamp(Range, 1f, 80f);
        DiagInterval = Mathf.Clamp(DiagInterval, 0f, 300f);
        if (string.IsNullOrEmpty(Hotkey)) Hotkey = "LeftAlt+R";
    }

    public static void Save()
    {
        try
        {
            if (string.IsNullOrEmpty(ModPath)) return;
            string p = Path.Combine(ModPath, FileName);
            var sb = new StringBuilder();
            sb.AppendLine("# ZZZ_XinMod_UL / 僵尸掉落速收（LootPickup）配置 —— 改完重启游戏生效");
            sb.AppendLine("# 只收集僵尸掉落的战利品包，绝不搜刮附近的箱子（容器根本不进入扫描范围）。");
            sb.AppendLine("# 热键也可以直接在控制中心（K 键）的「热键」页里改，那边的设置优先。");
            sb.AppendLine();
            sb.AppendLine("开启=" + (Enabled ? "true" : "false"));
            sb.AppendLine("收集热键=" + Hotkey);
            sb.AppendLine("收集半径=" + Range.ToString("0.#", CultureInfo.InvariantCulture));
            sb.AppendLine("含僵尸尸体=" + (IncludeCorpses ? "true" : "false"));
            sb.AppendLine("收完清尸=" + (RemoveCorpses ? "true" : "false"));
            sb.AppendLine("收空后移除容器=" + (RemoveWhenEmpty ? "true" : "false"));
            sb.AppendLine("放行模组僵尸包=" + (AllowModdedBags ? "true" : "false"));
            sb.AppendLine("详细日志=" + (Verbose ? "true" : "false"));
            sb.AppendLine("诊断间隔=" + DiagInterval.ToString("0.#", CultureInfo.InvariantCulture));
            File.WriteAllText(p, sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception e)
        {
            XinLog.Err("写配置失败: " + e.Message);
        }
    }

    public static string Describe()
    {
        return "热键=" + Hotkey + "，半径=" + Range.ToString("0.#") + " 米"
            + "，含僵尸尸体=" + (IncludeCorpses ? "是" : "否")
            + "，收完清尸=" + (RemoveCorpses ? "是" : "否")
            + "，收空即消失=" + (RemoveWhenEmpty ? "是" : "否")
            + "，放行模组包=" + (AllowModdedBags ? "是" : "否");
    }
}

public static class LootPickup
{
    public const string Version = "1.1.0";

    // ---- 判定表 --------------------------------------------------------

    /// <summary>原版 9 种僵尸战利品包（entityclasses.xml 的 LootDropEntityClass 取值）。</summary>
    private static readonly string[] ZombieBagClasses =
    {
        "EntityLootContainerRegular", "EntityLootContainerNurse", "EntityLootContainerLab",
        "EntityLootContainerUtility", "EntityLootContainerSoldier", "EntityLootContainerThug",
        "EntityLootContainerStrong", "EntityLootContainerBoss", "EntityLootContainerPlague"
    };

    /// <summary>
    /// 必须排除的"同类但非僵尸"容器实体：玩家死亡背包（EntityBackpack，CLR 类型不同，
    /// 但备一层类名拒绝）、掉落袋、载具掉落袋、Twitch 事件掉落。
    /// 它们与僵尸包 CLR 类型相同（都是 EntityLootContainer），只能靠类名分开。
    /// </summary>
    private static readonly string[] NeverClasses =
    {
        "Backpack", "DroppedLootContainer", "DroppedVehicleContainer", "DroppedLootContainerTwitch"
    };

    // ---- 运行期状态 ----------------------------------------------------

    /// <summary>Hub 接管热键后置 true：本 DLL 不再自己判键（防双触发）。</summary>
    public static bool HubDrivesKey;

    private static bool announced;

    private static int statBagsTaken;
    private static int statItemsTaken;
    private static int statCorpsesTaken;
    private static int statCorpsesCleared;

    private static float nextDiag;

    // 自判热键（Hub 缺席时的兜底）
    private static bool keyParsed;
    private static bool keyValid;
    private static KeyCode keyMain = KeyCode.None;
    private static bool needAlt;
    private static bool needCtrl;
    private static bool needShift;

    // ---- 入口 ----------------------------------------------------------

    /// <summary>
    /// 一键收集的统一入口（Hub 热键总线与本 DLL 自带判定都汇到这里）。
    /// </summary>
    public static void DoCollect()
    {
        try
        {
            if (!LootCfg.Enabled) return;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null)
            {
                XinLog.Info("收集失败：世界未加载");
                return;
            }
            if (gm.World.IsRemote())
            {
                XinLog.Info("收集失败：本功能只在单人/主机侧执行（容器内容不在客户端）");
                return;
            }

            EntityPlayerLocal player = gm.World.GetPrimaryPlayer();
            if (player == null)
            {
                XinLog.Info("收集失败：找不到本地玩家");
                return;
            }
            if (player.IsDead())
            {
                XinLog.Info("收集失败：玩家已死亡");
                return;
            }

            List<Entity> list = gm.World.Entities.list;
            if (list == null)
            {
                XinLog.Info("收集失败：实体列表为空");
                return;
            }

            float r2 = LootCfg.Range * LootCfg.Range;
            Vector3 ppos = player.position;

            int scannedBags = 0;    // 实体表里战利品包实体总数（不限距离）
            int inRangeBags = 0;    // 半径内且判定为僵尸包
            int emptiedBags = 0;    // 这次被收空的包
            int leftStacks = 0;     // 因背包满没搬走的堆数
            int itemsTaken = 0;     // 搬走的件数
            int corpses = 0;        // 从尸体容器里真收到战利品的具数
            int inRangeCorpses = 0; // 半径内被判为丧尸尸体的具数
            int corpsesCleared = 0; // 自动清除的尸体数
            int corpsesKept = 0;    // 容器仍有残留战利品、故意保留的具数
            int corpsesBusy = 0;    // 玩家正开着界面/被锁定、暂不清理的具数
            int rejected = 0;       // 同类但不是僵尸掉落的（被红线挡下）
            int deadBags = 0;       // 容器壳子还没创建（极新实体）

            for (int i = 0; i < list.Count; i++)
            {
                Entity e = list[i];
                if (e == null) continue;

                EntityLootContainer bag = e as EntityLootContainer;
                if (bag != null)
                {
                    scannedBags++;
                    string cls;
                    if (!IsZombieBag(bag, out cls))
                    {
                        rejected++;
                        continue;
                    }
                    if (!InRange(bag.position, ppos, r2)) continue;
                    inRangeBags++;

                    TileEntityLootContainer te = bag.lootContainer;
                    if (te == null)
                    {
                        // 容器壳子还没被 OnUpdateEntity 创建（极新的实体），这一轮先放过
                        deadBags++;
                        continue;
                    }
                    // 【v1.0.1 修的关键 bug】战利品内容不是生成时就有的：
                    // LootManager.LootContainerOpened() 才调 lootContainer.Spawn(...) 把内容 roll 进 items，
                    // 没被打开过的包 items 全空。所以必须先按引擎官方路径"替玩家打开一次"。
                    EnsureLootInitialized(te, bag, player);

                    int taken = 0;
                    int left = 0;
                    TakeAllFrom(te, player, cls, ref taken, ref left);
                    itemsTaken += taken;
                    leftStacks += left;

                    if (taken > 0)
                    {
                        if (te.IsEmpty()) emptiedBags++;
                        if (LootCfg.RemoveWhenEmpty && te.IsEmpty()) RemoveBag(bag, cls);
                    }
                    continue;
                }

                if (!LootCfg.IncludeCorpses) continue;

                EntityAlive alive = e as EntityAlive;
                if (alive == null || !alive.IsDead()) continue;
                // 只认丧尸：EntityPlayerLocal / 动物 / 商人都在这条分支上，必须靠类型挡掉
                if (!(alive is EntityZombie)) continue;
                if (!InRange(alive.position, ppos, r2)) continue;
                // 已被标记卸载（上一轮刚清过 / 引擎已到存活上限）⇒ 跳过，别重复计数，也别再 MarkToUnload
                if (alive.IsMarkedForUnload()) continue;
                inRangeCorpses++;

                // 【v1.1.0 修的关键缺口】尸体容器是**惰性创建**的：玩家没开过这具尸体时
                // alive.lootContainer 为 null，v1.0.x 在这里直接 continue ⇒ 尸体永远收不到，
                // 这就是"ALT+R 只搜战利品、搜不到尸体"的直接原因（另一原因是开关默认关）。
                TileEntityLootContainer cte = GetCorpseContainer(alive);
                string ccls = CorpseClassName(alive);

                int ctaken = 0;
                int cleft = 0;
                bool searched = true;   // cte == null ⇒ 这具尸体本来就没有容器（无战利品），视为已处理
                if (cte != null)
                {
                    EnsureLootInitialized(cte, alive, player);
                    TakeAllFrom(cte, player, ccls, ref ctaken, ref cleft);
                    itemsTaken += ctaken;
                    leftStacks += cleft;
                    if (ctaken > 0) corpses++;
                    // bTouched = 引擎口径的"已被打开过"（LootManager.LootContainerOpened 置位）
                    searched = (ctaken > 0) || cte.bTouched;
                    if (!cte.IsEmpty()) corpsesKept++;
                }

                // 自动清尸：只清"已经搜索过、且容器已空"的尸体（2026-11-09 用户确定的口径）
                if (LootCfg.RemoveCorpses && searched && (cte == null || cte.IsEmpty()))
                {
                    if (SafeToClearCorpse(cte))
                    {
                        if (ClearCorpse(alive, ccls)) corpsesCleared++;
                    }
                    else corpsesBusy++;
                }
            }

            statBagsTaken += emptiedBags;
            statItemsTaken += itemsTaken;
            statCorpsesTaken += corpses;
            statCorpsesCleared += corpsesCleared;

            // 尸体侧的一段说明（开关关掉时不出现，避免日志噪音）
            string corpseNote = "";
            if (LootCfg.IncludeCorpses)
            {
                corpseNote = "；半径内丧尸尸体 " + inRangeCorpses + " 具"
                    + (corpses > 0 ? ("（收到战利品 " + corpses + " 具）") : "")
                    + "，已自动清除 " + corpsesCleared + " 具"
                    + (corpsesKept > 0 ? ("，容器仍有残留保留 " + corpsesKept + " 具") : "")
                    + (corpsesBusy > 0 ? ("，正被玩家查看保留 " + corpsesBusy + " 具") : "");
            }

            // ---- 结果播报（每次按键一行汇总，铁律：功能生效必须有日志）----
            if (itemsTaken > 0 || corpsesCleared > 0)
            {
                XinLog.Info("一键收集完成：附近僵尸战利品包 " + inRangeBags + "/" + scannedBags
                    + " 个（半径 " + LootCfg.Range.ToString("0.#") + " 米），收起 " + itemsTaken + " 件，收空 " + emptiedBags + " 个包"
                    + (leftStacks > 0 ? ("；背包已满，还有 " + leftStacks + " 堆留在原地") : "")
                    + (rejected > 0 ? ("；已跳过非僵尸掉落容器 " + rejected + " 个") : "")
                    + (deadBags > 0 ? ("；容器未就绪 " + deadBags + " 个") : "")
                    + "。累计：包 " + statBagsTaken + " 个 / " + statItemsTaken + " 件 / 清尸 " + statCorpsesCleared + " 具"
                    + corpseNote + "。");
                if (itemsTaken > 0) Announce(itemsTaken, emptiedBags);
            }
            else
            {
                XinLog.Info("半径 " + LootCfg.Range.ToString("0.#") + " 米内没有可收的僵尸掉落物"
                    + "（扫描实体 " + list.Count + " 个，其中战利品包 " + scannedBags + " 个、半径内僵尸包 " + inRangeBags + " 个"
                    + (leftStacks > 0 ? ("，背包已满 " + leftStacks + " 堆") : "")
                    + (rejected > 0 ? ("，已跳过非僵尸掉落容器 " + rejected + " 个") : "")
                    + (deadBags > 0 ? ("，容器未就绪 " + deadBags + " 个") : "") + corpseNote + "）");
            }
        }
        catch (Exception e)
        {
            XinLog.Err("一键收集出错: " + e.Message);
        }
    }

    private static void Announce(int items, int bags)
    {
        if (announced) return;
        announced = true;
        XinLog.Info("已生效：首次收集到僵尸掉落物（收空 " + bags + " 个包 / " + items + " 件）");
    }

    // ---- 判定 ----------------------------------------------------------

    private static bool IsZombieBag(EntityLootContainer bag, out string cls)
    {
        cls = null;
        if (bag == null) return false;

        try { cls = EntityClass.list[bag.entityClass].entityClassName; }
        catch { cls = null; }

        // 类名拿不到 ⇒ 保守拒绝（宁可不收，也不能误收非僵尸掉落）
        if (string.IsNullOrEmpty(cls)) return false;

        for (int i = 0; i < NeverClasses.Length; i++)
        {
            if (string.Equals(cls, NeverClasses[i], StringComparison.OrdinalIgnoreCase)) return false;
        }
        for (int i = 0; i < ZombieBagClasses.Length; i++)
        {
            if (string.Equals(cls, ZombieBagClasses[i], StringComparison.OrdinalIgnoreCase)) return true;
        }
        // 模组/大修追加的僵尸包（UL 目前沿用原版 9 种，这里留给第三方）
        if (LootCfg.AllowModdedBags && cls.StartsWith("EntityLootContainer", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static bool InRange(Vector3 pos, Vector3 ppos, float r2)
    {
        float dx = pos.x - ppos.x;
        float dz = pos.z - ppos.z;
        float dy = pos.y - ppos.y;
        return (dx * dx + dy * dy + dz * dz) <= r2;
    }

    // ---- 搬运 ----------------------------------------------------------

    /// <summary>
    /// 把一个容器的内容全部塞进玩家背包。
    /// 只塞背包（player.bag），背包满了就留在原位 —— 不往地上扔（原版 TakeAll 会 DropItem，
    /// 一键收集时撒一地反而是灾难）。
    ///
    /// 两个关键实现细节（都反编译核实过，别改坏）：
    /// ① Bag.AddItem 走 ItemStack.AddToItemStackArray，语义是"整堆进或整堆不进"：
    ///    堆叠分支先过 CanStack（会验 Stacknumber 上限），空格分支把整堆引用塞进槽，
    ///    返回槽号 ≥0 = 全部放下，-1 = 一点都没进。不存在"半堆"。
    /// ② 空格分支是**引用共享**（items[n] = _itemStack），所以源槽必须换成一个新对象
    ///    （UpdateSlot 内部 Clone），绝不能对源槽调 Clear()/count=0 —— 那会把背包里
    ///    刚放进去的那份一起清掉。
    /// </summary>
    private static void TakeAllFrom(TileEntityLootContainer te, EntityPlayer player, string cls,
                                    ref int takenItems, ref int leftStacks)
    {
        takenItems = 0;
        leftStacks = 0;
        if (te == null || player == null) return;

        ItemStack[] arr;
        try { arr = te.items; } catch { return; }
        if (arr == null) return;

        Bag bag = player.bag;
        if (bag == null) return;

        for (int i = 0; i < arr.Length; i++)
        {
            ItemStack src = arr[i];
            if (src == null || src.IsEmpty()) continue;

            ItemStack move = src.Clone();
            bool ok;
            try { ok = bag.AddItem(move); }
            catch (Exception e) { XinLog.Err("放入背包失败（" + cls + "）: " + e.Message); ok = false; }

            if (!ok)
            {
                leftStacks++;
                continue;
            }

            int cnt = (int)src.count;
            string itemName = SafeItemName(src);
            try { te.UpdateSlot(i, ItemStack.Empty.Clone()); }
            catch (Exception e) { XinLog.Err("清空源槽失败（" + cls + "）: " + e.Message); }

            takenItems += cnt;
            if (LootCfg.Verbose)
                XinLog.Info("收起 " + itemName + " ×" + cnt + "（来自 " + cls + "）");
        }

        if (takenItems > 0)
        {
            try { te.SetModified(); } catch { }
        }
    }

    private static string SafeItemName(ItemStack s)
    {
        try
        {
            ItemClass ic = s.itemValue.ItemClass;
            if (ic != null)
            {
                string n = ic.GetItemName();
                if (!string.IsNullOrEmpty(n)) return n;
            }
            if (s.itemValue != null) return "item#" + s.itemValue.type;
        }
        catch { }
        return "?";
    }

    /// <summary>
    /// 让引擎把战利品内容 roll 出来 —— 等价于"玩家打开这个包"。
    ///
    /// 【为什么必须有这一步】反编译核实（Assembly-CSharp.decompiled.cs:183434 起 LootManager）：
    ///   EntityLootContainer.OnUpdateEntity() 只 new TileEntityLootContainer((Chunk)null) + 设
    ///   lootListName / 容器尺寸，**不生成内容**；内容由 LootManager.LootContainerOpened() 里的
    ///   lootContainer.Spawn(Random, size, lootStage, ..., 玩家, tags) 填进 items，
    ///   而该方法首行是 `if (world.IsEditor() || _tileEntity.bTouched) return;`
    ///   ⇒ 没被打开过的包，items 全是空数组。v1.0.0 就栽在这：日志"包 5 个、收起 0 件"。
    /// 这里走引擎自己的入口，而不是自己复刻 Spawn —— 掉落阶段 / tag / onSelfLootContainer 事件
    /// 全部与原版开箱一致，不会出现"我们这个包掉的东西不一样"。
    /// </summary>
    private static void EnsureLootInitialized(TileEntityLootContainer te, Entity owner, EntityPlayer player)
    {
        try
        {
            if (te == null || player == null) return;
            if (te.bTouched) return;        // 已被打开过：内容已 roll（或确实空），绝不重 roll
            if (!te.IsEmpty()) return;      // 已有内容（例如 SetContent 灌进来的）→ 原样搬，不初始化

            // 与原版 lootContainerCanOpen 同口径：别人刷出来的包不许动
            if (owner != null && owner.spawnById > 0 && owner.spawnById != player.entityId && !owner.spawnByAllowShare)
                return;

            if (string.IsNullOrEmpty(te.lootListName)) return;   // 没有 lootList 就无从生成

            LootManager lm = GameManager.Instance.lootManager;
            if (lm == null) return;

            // 容器 tag 取实体自身的 EntityTags —— 原版 lootContainerOpened 对实体容器就是 `containerTags = entity.EntityTags`
            FastTags<TagGroup.Global> tags = (owner != null) ? owner.EntityTags : FastTags<TagGroup.Global>.none;
            lm.LootContainerOpened(te, player.entityId, tags);
        }
        catch (Exception e)
        {
            XinLog.Err("初始化战利品容器失败: " + e.Message);
        }
    }

    /// <summary>
    /// 让收空的战利品包立刻消失。removeBackpack() 是游戏 DLL 里的 public 方法
    /// （ilspycmd 对未改动的 Assembly-CSharp.dll 核实：EntityLootContainer.removeBackpack 为 public），
    /// 它设 bRemoved=true 并把 deathUpdateTime 补到 timeStayAfterDeath，
    /// 下一帧引擎自己 MarkToUnload。不需要（也不该）在这里调 MarkToUnload。
    /// </summary>
    private static void RemoveBag(EntityLootContainer bag, string cls)
    {
        try
        {
            try { bag.lootContainer.bTouched = true; } catch { }
            bag.removeBackpack();
            if (LootCfg.Verbose)
                XinLog.Info("战利品包已收空并移除：" + cls);
        }
        catch (Exception e)
        {
            XinLog.Err("移除空的战利品包失败（" + cls + "）: " + e.Message);
        }
    }

    // ---- 丧尸尸体侧（v1.1.0 新增）---------------------------------------

    /// <summary>
    /// 取一具丧尸尸体的容器。引擎的容器是**惰性创建**的 —— World.GetTileEntity(int _entityId) 里就是四步：
    ///   if (entity.lootContainer == null) { string lootList = entity.GetLootList();
    ///     if (!string.IsNullOrEmpty(lootList)) { entity.lootContainer = new TileEntityLootContainer((Chunk)null);
    ///       entity.lootContainer.entityId = entity.entityId;
    ///       entity.lootContainer.lootListName = lootList; entity.SetLootContainerSize(); } }
    /// 这里按同样四步复刻。
    /// 【为什么不直接调 World.GetTileEntity(int)】本文件的红线是"绝不碰世界容器"，且有一份静态自检
    /// （check_lootpickup_redline.ps1）断言源码里不出现该 API 名；复刻这四步既能拿到实体容器，
    /// 又不给红线开一个"靠重载绕过检查"的口子。
    /// 死亡态 EntityAlive 的 GetLootList() 取 entityclasses.xml 的 LootListOnDeath；
    /// 没配这个属性的实体类 ⇒ 这具尸体压根没有容器，这里返回 null（属正常情况，不是错误）。
    /// </summary>
    private static TileEntityLootContainer GetCorpseContainer(EntityAlive alive)
    {
        try
        {
            if (alive == null) return null;
            if (alive.lootContainer != null) return alive.lootContainer;   // 玩家开过 / 引擎已建，直接用

            string lootList = alive.GetLootList();
            if (string.IsNullOrEmpty(lootList)) return null;

            LootContainer def = LootContainer.GetLootContainer(lootList);
            if (def == null) return null;

            TileEntityLootContainer te = new TileEntityLootContainer((Chunk)null);
            te.entityId = alive.entityId;
            te.lootListName = lootList;
            te.SetContainerSize(def.size);
            alive.lootContainer = te;      // 挂回实体，之后引擎/玩家看到的是同一个容器
            if (LootCfg.Verbose)
                XinLog.Info("为丧尸尸体创建容器：" + CorpseClassName(alive) + "（lootList=" + lootList + "）");
            return te;
        }
        catch (Exception e)
        {
            XinLog.Err("创建尸体容器失败: " + e.Message);
            return null;
        }
    }

    private static string CorpseClassName(EntityAlive alive)
    {
        try { return EntityClass.list[alive.entityClass].entityClassName; }
        catch { return alive.GetType().Name; }
    }

    /// <summary>
    /// 清尸前的安全闸：玩家正开着这具尸体的界面、或容器被锁定时**不清**。
    /// 口径照引擎自己（EntityLootContainer.OnUpdateEntity 的判断）：
    ///   !bRemoved && !lootContainer.IsUserAccessing() && GetEntityIDForLockedTileEntity(lootContainer) == -1
    /// 判断不出结果时保守返回 false —— 宁可不清理，也不能在玩家搜索途中把尸体抽走。
    /// </summary>
    private static bool SafeToClearCorpse(TileEntityLootContainer te)
    {
        try
        {
            if (te == null) return true;          // 没容器 ⇒ 没有"正在被访问"的可能
            if (te.IsUserAccessing()) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            if (gm.GetEntityIDForLockedTileEntity(te) != -1) return false;
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// 清除一具丧尸尸体。只需 MarkToUnload()：EntityAlive 重写了它
    /// （base.MarkToUnload(); deathUpdateTime = timeStayAfterDeath;），
    /// 于是 IsMarkedForUnload() 立刻成立，引擎下一帧自己收尾。
    /// 不需要像 EntityLootContainer（独立尸体容器）那样再补 bRemoved —— 那是另一条类。
    /// </summary>
    private static bool ClearCorpse(EntityAlive alive, string cls)
    {
        try
        {
            alive.MarkToUnload();
            if (LootCfg.Verbose)
                XinLog.Info("已清除丧尸尸体：" + cls);
            return true;
        }
        catch (Exception e)
        {
            XinLog.Err("清除丧尸尸体失败（" + cls + "）: " + e.Message);
            return false;
        }
    }

    // ---- 自判热键（Hub 缺席时的兜底）-----------------------------------

    public static void OnPlayerUpdate()
    {
        try
        {
            if (!LootCfg.Enabled) return;
            if (HubDrivesKey) return;   // Hub 接管后由热键总线驱动，这里不再判键（防双触发）
            if (!keyParsed) ParseKey();
            if (!keyValid) return;

            if (needAlt && !(Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))) return;
            if (needCtrl && !(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) return;
            if (needShift && !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) return;
            if (!Input.GetKeyDown(keyMain)) return;

            DoCollect();
        }
        catch (Exception e)
        {
            XinLog.Err("热键处理出错: " + e.Message);
            keyValid = false;   // 别再每帧刷错误
        }
    }

    private static void ParseKey()
    {
        keyParsed = true;
        keyValid = false;
        keyMain = KeyCode.None;
        needAlt = false;
        needCtrl = false;
        needShift = false;

        string spec = LootCfg.Hotkey;
        if (string.IsNullOrEmpty(spec)) return;

        string[] parts = spec.Split('+');
        if (parts.Length == 0) return;

        string main = parts[parts.Length - 1].Trim();
        KeyCode mk;
        if (!Enum.TryParse(main, true, out mk))
        {
            // Unity 的 Input.GetKeyDown(string) 不认 "Alt+R" 这种写法（会每帧抛异常），所以自己解析
            XinLog.Err("收集热键无法识别主键：" + main + "（请填 KeyCode 名字，如 R / F7）");
            return;
        }
        keyMain = mk;

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].Trim().ToLowerInvariant())
            {
                case "alt":
                case "leftalt":
                case "rightalt":
                    needAlt = true; break;
                case "ctrl":
                case "control":
                case "leftctrl":
                case "rightctrl":
                    needCtrl = true; break;
                case "shift":
                case "leftshift":
                case "rightshift":
                    needShift = true; break;
                default:
                    XinLog.Err("收集热键无法识别修饰键：" + parts[i] + "（可用 alt / ctrl / shift）");
                    return;
            }
        }

        keyValid = true;
        XinLog.Info("热键已就绪：主键=" + keyMain
            + (needAlt ? " + Alt" : "") + (needCtrl ? " + Ctrl" : "") + (needShift ? " + Shift" : "")
            + "（配置值 \"" + spec + "\"）");
    }

    // ---- 诊断 ----------------------------------------------------------

    public static void Diag()
    {
        try
        {
            if (LootCfg.DiagInterval <= 0f) return;
            float now = Time.realtimeSinceStartup;
            if (now < nextDiag) return;
            nextDiag = now + LootCfg.DiagInterval;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return;
            EntityPlayerLocal player = gm.World.GetPrimaryPlayer();
            if (player == null) return;
            List<Entity> list = gm.World.Entities.list;
            if (list == null) return;

            float r2 = LootCfg.Range * LootCfg.Range;
            Vector3 ppos = player.position;
            int bags = 0, inRange = 0, rejected = 0, corpses = 0, corpsesWithContainer = 0;

            for (int i = 0; i < list.Count; i++)
            {
                Entity e = list[i];
                if (e == null) continue;
                EntityLootContainer bag = e as EntityLootContainer;
                if (bag != null)
                {
                    bags++;
                    string cls;
                    if (!IsZombieBag(bag, out cls)) { rejected++; continue; }
                    if (InRange(bag.position, ppos, r2)) inRange++;
                    continue;
                }
                if (LootCfg.IncludeCorpses)
                {
                    EntityAlive alive = e as EntityAlive;
                    if (alive != null && alive is EntityZombie && alive.IsDead() && InRange(alive.position, ppos, r2))
                    {
                        corpses++;
                        if (alive.lootContainer != null) corpsesWithContainer++;
                    }
                }
            }

            if (bags > 0 || corpses > 0)
            {
                XinLog.Info("诊断：实体表战利品包 " + bags + " 个（半径 " + LootCfg.Range.ToString("0.#")
                    + " 米内僵尸包 " + inRange + " 个，非僵尸掉落容器 " + rejected + " 个）"
                    + (LootCfg.IncludeCorpses ? ("；半径内丧尸尸体 " + corpses + " 具（其中容器已建 " + corpsesWithContainer + " 具）") : ""));
            }
        }
        catch (Exception e)
        {
            XinLog.Err("诊断出错: " + e.Message);
        }
    }

    public static string Status()
    {
        return "LootPickup: " + LootCfg.Describe()
            + "；累计：收空 " + statBagsTaken + " 个包 / " + statItemsTaken + " 件 / 尸体收到战利品 " + statCorpsesTaken + " 具 / 自动清尸 " + statCorpsesCleared + " 具"
            + "；热键驱动=" + (HubDrivesKey ? "Hub 控制中心" : "本 DLL 自判");
    }
}

// ---- Harmony 补丁 ------------------------------------------------------

[HarmonyPatch(typeof(EntityPlayerLocal), "Update")]
[HarmonyPriority(Priority.Last)]
internal static class Patch_LootPickup_PlayerUpdate
{
    private static void Postfix()
    {
        LootPickup.OnPlayerUpdate();
        LootPickup.Diag();
    }
}

// ---- 控制台命令 --------------------------------------------------------

public class ConsoleCmdLootPickup : ConsoleCmdAbstract
{
    // 别名不能用 "lp"：原版 ConsoleCmdListPlayers 已占用（日志会报 already registered 并拒绝注册）
    public override string[] getCommands() { return new string[2] { "lootpickup", "lpk" }; }

    public override string getDescription() { return "僵尸掉落速收：查看状态 / 立即收集 / 改半径与开关"; }

    public override string getHelp()
    {
        return "lpk                  查看状态与设置\n"
            + "lpk now              立刻收集一次（等同按 " + LootCfg.Hotkey + "）\n"
            + "lpk range <米>       修改收集半径（1~80）\n"
            + "lpk corpses on|off   是否也收丧尸尸体容器（默认 on）\n"
            + "lpk clear on|off     收完是否自动清除丧尸尸体（默认 on）\n"
            + "lpk on|off           开关整个功能\n"
            + "lpk diag <秒>        范围诊断日志间隔（0=关闭）\n"
            + "lpk save             写回 " + LootCfg.FileName;
    }

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        try
        {
            string cmd = (_params == null || _params.Count == 0) ? "" : _params[0].ToLowerInvariant();
            bool dirty = false;

            if (cmd == "now") LootPickup.DoCollect();
            else if (cmd == "range" && _params.Count >= 2)
            {
                float r;
                if (float.TryParse(_params[1], NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                {
                    LootCfg.Range = r;
                    dirty = true;
                }
            }
            else if (cmd == "corpses" && _params.Count >= 2)
            {
                string v = _params[1].ToLowerInvariant();
                LootCfg.IncludeCorpses = (v == "on" || v == "1" || v == "true");
                dirty = true;
            }
            else if (cmd == "clear" && _params.Count >= 2)
            {
                string v = _params[1].ToLowerInvariant();
                LootCfg.RemoveCorpses = (v == "on" || v == "1" || v == "true");
                dirty = true;
            }
            else if (cmd == "on" || cmd == "off")
            {
                LootCfg.Enabled = cmd == "on";
                dirty = true;
            }
            else if (cmd == "diag" && _params.Count >= 2)
            {
                float d;
                if (float.TryParse(_params[1], NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                {
                    LootCfg.DiagInterval = d;
                    dirty = true;
                }
            }
            else if (cmd == "save")
            {
                LootCfg.Save();
                XinLog.Info("已写入 " + LootCfg.FileName);
                return;
            }

            if (dirty) LootCfg.Load();
            Log.Out(LootPickup.Status());
        }
        catch (Exception e)
        {
            XinLog.Err("命令出错: " + e.Message);
        }
    }
}

// ---- 入口 --------------------------------------------------------------

public class LootPickupInit : IModApi
{
    public void InitMod(Mod _modInstance)
    {
        try
        {
            // 模组目录：配置要落在模组根（与其它功能的 *.cfg 同级）
            string dir = null;
            if (_modInstance != null && !string.IsNullOrEmpty(_modInstance.Path)
                && File.Exists(Path.Combine(_modInstance.Path, "ModInfo.xml")))
            {
                dir = _modInstance.Path;
            }
            if (string.IsNullOrEmpty(dir))
            {
                string b = ModManager.ModsBasePath;
                string f = _modInstance != null ? _modInstance.FolderName : null;
                if (!string.IsNullOrEmpty(b) && !string.IsNullOrEmpty(f))
                {
                    string c = Path.Combine(b, f);
                    if (Directory.Exists(c)) dir = c;
                }
            }
            LootCfg.ModPath = dir;
            LootCfg.Load();

            Harmony harmony = new Harmony("com.zzz.lootpickup");
            TryPatch(harmony, typeof(Patch_LootPickup_PlayerUpdate), "玩家帧更新（自判热键兜底 + 范围诊断）");

            RegisterWithHub();

            XinLog.Info("v" + LootPickup.Version + " 已加载：" + LootCfg.Describe());
            XinLog.Info("红线自检：数据源 = World.Entities.list（实体表）；"
                + "从未调用 World.GetTileEntity / GetTileEntitiesInBounds ⇒ 箱子等世界容器不在扫描范围内。"
                + "只认实体类名 9 种 EntityLootContainer{Regular..Plague}，排除 Backpack / Dropped* 掉落袋；"
                + "尸体侧只认 EntityAlive+EntityZombie 的死亡态。");
            XinLog.Info("控制台命令：lpk（状态 / now / range / corpses / clear / on|off / diag / save）");
        }
        catch (Exception e)
        {
            XinLog.Err("初始化失败: " + e.Message);
        }
    }

    /// <summary>逐个挂载补丁：某一个失配也不拖累其它。</summary>
    private static void TryPatch(Harmony harmony, Type type, string what)
    {
        try
        {
            harmony.PatchAll(type);
            XinLog.Info("补丁已挂载：" + what);
        }
        catch (Exception e)
        {
            XinLog.Err("补丁挂载失败：" + what + " —— " + e.Message);
        }
    }

    /// <summary>
    /// 把热键注册进 Hub 控制中心（反射调 HubKeys.RegisterExternal，避免 DLL 间编译期依赖）。
    /// 注册成功 ⇒ 交出判键权；Hub 缺席或老版本 ⇒ 保持本 DLL 自判（功能不受影响）。
    /// </summary>
    private static void RegisterWithHub()
    {
        try
        {
            Type t = null;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = asm.GetType("HubKeys", false);
                if (t != null) break;
            }
            if (t == null)
            {
                XinLog.Info("未找到 Hub 控制中心，收集热键由本 DLL 自行判定。");
                return;
            }
            MethodInfo reg = t.GetMethod("RegisterExternal", BindingFlags.Public | BindingFlags.Static);
            if (reg == null)
            {
                XinLog.Warn("Hub 版本过旧（无 RegisterExternal），收集热键由本 DLL 自行判定。");
                return;
            }

            Func<bool> on = delegate { return LootCfg.Enabled; };
            object ret = reg.Invoke(null, new object[]
            {
                "lootpickup.nearby", "僵尸掉落速收 · 一键收集", LootCfg.Hotkey, "LootPickup",
                (Action)LootPickup.DoCollect, on
            });

            if (ret is bool && !(bool)ret)
            {
                XinLog.Warn("Hub 未接受 lootpickup.nearby 登记，本 DLL 继续自行判键（" + LootCfg.Hotkey + "）。");
                return;
            }
            LootPickup.HubDrivesKey = true;
            XinLog.Info("收集热键已交给 Hub 控制中心统一驱动（" + LootCfg.Hotkey
                + "），改键去控制中心「热键」页。");
        }
        catch (Exception e)
        {
            XinLog.Warn("注册到 Hub 失败（改走自带判定）：" + e.Message);
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "LOOTPICKUP";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { Log.Out(Prefix + msg); }
    internal static void Warn(string msg) { Log.Warning(Prefix + msg); }
    internal static void Err(string msg) { Log.Error(Prefix + msg); }

    private static string ResolveVersion()
    {
        try
        {
            foreach (Mod m in ModManager.GetLoadedMods())
            {
                if (m == null) continue;
                if (m.FolderName == "ZZZ_XinMod_UL" || m.Name == "ZZZ_XinMod_UL")
                    if (!string.IsNullOrEmpty(m.VersionString)) return m.VersionString;
            }
        }
        catch (Exception) { }
        try
        {
            string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string p = System.IO.Path.Combine(root, "Mods", "ZZZ_XinMod_UL", "ModInfo.xml");
            if (System.IO.File.Exists(p))
            {
                string text = System.IO.File.ReadAllText(p);
                int i = text.IndexOf("<Version", StringComparison.Ordinal);
                if (i >= 0)
                {
                    int v = text.IndexOf("value=\"", i, StringComparison.Ordinal);
                    if (v >= 0)
                    {
                        v += 7;
                        int e = text.IndexOf('"', v);
                        if (e > v) return text.Substring(v, e - v);
                    }
                }
            }
        }
        catch (Exception) { }
        Log.Warning("「XinMod_LOOTPICKUP_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

