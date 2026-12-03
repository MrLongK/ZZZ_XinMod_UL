// CareerTitles.cs —— 生涯统计采集（30 个称号的判定依据全部来自这里）
// 设计原则：只订阅 QuestEventManager 的公开事件做"计数"，不新增 Harmony 补丁、不读引擎内部字段，
// 这样既零耦合也不会与既有补丁重复计数。
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// 生涯统计（持久化在 BloodMoonCareer.json 的 stats 字段）
public class CareerStats
{
    public int killsTotal;                      // 击杀丧尸总数（含宠物代杀）
    public List<string> speciesSeen = new List<string>();   // 杀过的丧尸种类（entityClassName）
    public int buyCount;                        // 从商人买入件数（仅作参考展示）
    public int sellCount;                       // 卖给商人件数（仅作参考展示）
    public long buyDukes;                       // 累计在商人处花费的公爵币（防刷口径）
    public long sellDukes;                      // 累计卖给商人获得的公爵币（防刷口径）
    public int craftCount;                      // 制作件数
    public int placeCount;                      // 放置方块次数
    public int destroyCount;                    // 破坏方块次数
    public int repairCount;                     // 维修次数
    public int harvestCount;                    // 采集次数
    public int boxesOpened;                     // 开过的血月盲盒数
    public int petsTamedTotal;                  // 累计驯服宠物数（含已失去）
    public float distanceMoved;                 // 累计移动距离（米）
    public int firstJoinDay = -1;               // 首次进入本世界的天数
    public int daysSurvived;                    // 存活天数（当前天数 - 首次天数）
    public long bankBalance;                    // 银行余额快照（富甲一方用）
    public int lowDamagePasses;                 // 低伤度过血月的次数（铁壁黎明用）

    // ---- 2026-11-12 扩充成就（30 → 120 条）新增的统计维度 ----
    public int dayKills;                        // 当天（游戏日）击杀数，跨天自动归零
    public int dayKillsBest;                   // 历史单日最高击杀（跨天不清零）
    public int dayStamp = -1;                   // dayKills / dayKillsBest 归属的游戏日
    public int meleeKills;                      // 近战击杀累计（击杀时手持 melee* 类武器）
    public int rangedKills;                     // 远程击杀累计（击杀时手持 gun* 类武器）
    public long deathsTotal;                   // 累计死亡次数（血月结算时按 died 累加）
    public int nightZeroDeath;                  // 零死亡通过的血月次数（deaths 未增的通过夜）

    public int SpeciesCount
    {
        get { return speciesSeen != null ? speciesSeen.Count : 0; }
    }

    public void NoteSpecies(string name)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (speciesSeen == null) speciesSeen = new List<string>();
        for (int i = 0; i < speciesSeen.Count; i++)
            if (speciesSeen[i] == name) return;
        speciesSeen.Add(name);
    }
}

public partial class CareerManager
{
    static bool questHooked;
    static bool statsDirty;
    float nextStatsTick;
    Vector3 lastPos;
    bool hasLastPos;

    // ================== 事件订阅 ==================

    public static void HookQuestEvents()
    {
        if (questHooked) return;
        try
        {
            var q = QuestEventManager.Current;
            if (q == null)
            {
                XinLog.Warn($"QuestEventManager.Current 为空，称号统计暂不可用");
                return;
            }
            q.EntityKill += OnQuestEntityKill;
            q.BuyItems += OnQuestBuy;
            q.SellItems += OnQuestSell;
            q.CraftItem += OnQuestCraft;
            q.BlockPlace += OnQuestBlockPlace;
            q.BlockDestroy += OnQuestBlockDestroy;
            q.RepairItem += OnQuestRepair;
            q.HarvestItem += OnQuestHarvest;
            questHooked = true;
            XinLog.Info($"称号统计事件已订阅：击杀 / 买卖 / 制作 / 放置 / 破坏 / 维修 / 采集");
        }
        catch (Exception e)
        {
            XinLog.Err($"称号统计订阅失败: {e.Message}");
        }
    }

    public static void UnhookQuestEvents()
    {
        if (!questHooked) return;
        try
        {
            var q = QuestEventManager.Current;
            if (q != null)
            {
                q.EntityKill -= OnQuestEntityKill;
                q.BuyItems -= OnQuestBuy;
                q.SellItems -= OnQuestSell;
                q.CraftItem -= OnQuestCraft;
                q.BlockPlace -= OnQuestBlockPlace;
                q.BlockDestroy -= OnQuestBlockDestroy;
                q.RepairItem -= OnQuestRepair;
                q.HarvestItem -= OnQuestHarvest;
            }
        }
        catch { }
        questHooked = false;
    }

    static CareerStats S
    {
        get
        {
            var m = Instance;
            if (m == null) return null;
            if (m.State.stats == null) m.State.stats = new CareerStats();
            return m.State.stats;
        }
    }

    // 击杀：丧尸种类 + 总击杀。当晚击杀(pendingKills)仍由 CareerKillPatch 负责，这里不重复计。
    static void OnQuestEntityKill(EntityAlive killedBy, EntityAlive killedEntity)
    {
        try
        {
            var st = S;
            if (st == null || killedEntity == null) return;
            if (!(killedEntity is EntityEnemy)) return;
            bool byPlayerOrPet = killedBy is EntityPlayer;
            if (!byPlayerOrPet && killedBy != null)
            {
                var m = Instance;
                byPlayerOrPet = m != null && m.Pets != null && m.Pets.IsPet(killedBy.entityId);
            }
            if (!byPlayerOrPet) return;

            st.killsTotal++;
            var ec = killedEntity.EntityClass;
            if (ec != null) st.NoteSpecies(ec.entityClassName);

            // ---- 2026-11-12 扩充成就：单日击杀 + 近战/远程分类 ----
            try
            {
                int today = -1;
                if (killedEntity.world != null) today = GameUtils.WorldTimeToDays(killedEntity.world.worldTime);
                if (today >= 0)
                {
                    if (st.dayStamp != today) { st.dayStamp = today; st.dayKills = 0; }
                    st.dayKills++;
                    if (st.dayKills > st.dayKillsBest) st.dayKillsBest = st.dayKills;
                }
                var killer = killedBy as EntityPlayer;
                if (killer != null && killer.inventory != null)
                {
                    var hic = killer.inventory.holdingItem;
                    if (hic != null)
                    {
                        string nm = hic.Name ?? "";
                        if (nm.StartsWith("gun")) st.rangedKills++;
                        else if (nm.StartsWith("melee")) st.meleeKills++;
                    }
                }
            }
            catch { }

            statsDirty = true;
        }
        catch { }
    }

    static void OnQuestBuy(string traderName, int value)
    {
        try
        {
            var st = S;
            if (st == null) return;
            st.buyCount += Math.Max(1, value);
            NotePendingTrade(value, true);   // 金额在 ItemActionEntryPurchase.Postfix 里算
            statsDirty = true;
        }
        catch { }
    }

    static void OnQuestSell(string traderName, int value)
    {
        try
        {
            var st = S;
            if (st == null) return;
            st.sellCount += Math.Max(1, value);
            NotePendingTrade(value, false);
            statsDirty = true;
        }
        catch { }
    }

    static void OnQuestCraft(ItemStack stack)
    {
        try { var st = S; if (st == null) return; st.craftCount++; statsDirty = true; }
        catch { }
    }

    static void OnQuestBlockPlace(string blockName, Vector3i pos)
    {
        try { var st = S; if (st == null) return; st.placeCount++; statsDirty = true; }
        catch { }
    }

    static void OnQuestBlockDestroy(Block block, Vector3i pos)
    {
        try { var st = S; if (st == null) return; st.destroyCount++; statsDirty = true; }
        catch { }
    }

    static void OnQuestRepair(ItemValue stack)
    {
        try { var st = S; if (st == null) return; st.repairCount++; statsDirty = true; }
        catch { }
    }

    static void OnQuestHarvest(ItemValue held, ItemStack stack, BlockValue bv)
    {
        try { var st = S; if (st == null) return; st.harvestCount++; statsDirty = true; }
        catch { }
    }

    // ================== 每秒/每分钟刷新（距离、天数、银行余额） ==================

    public void TickStats(World world, EntityPlayerLocal player)
    {
        if (Time.realtimeSinceStartup < nextStatsTick) return;
        nextStatsTick = Time.realtimeSinceStartup + 2f;

        try
        {
            if (State.stats == null) State.stats = new CareerStats();
            var st = State.stats;

            // 存活天数
            int day = GameUtils.WorldTimeToDays(world.worldTime);
            if (st.firstJoinDay < 0) st.firstJoinDay = day;
            st.daysSurvived = Math.Max(0, day - st.firstJoinDay);

            // 从原版统计继承历史击杀（2026-11-08）：
            // 界面「玩家 → 丧尸击杀」读的就是 EntityPlayer.KilledZombies（XUiC_PlayersListEntry 用同一字段），
            // 它随存档保存 ⇒ 直接取它当累计值，重启后不会把玩家的历史战绩清零。
            try
            {
                int vanilla = player.KilledZombies;
                if (vanilla > st.killsTotal)
                {
                    XinLog.Info($"与原版统计同步击杀数：{st.killsTotal} → {vanilla}（继承历史战绩）");
                    st.killsTotal = vanilla;
                    statsDirty = true;
                }
            }
            catch { }

            // 移动距离（只算水平位移，忽略上下坡）
            Vector3 pos = player.position;
            if (hasLastPos)
            {
                Vector3 d = pos - lastPos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.05f && dist < 50f) st.distanceMoved += dist;   // 传送/瞬移不计
            }
            lastPos = pos;
            hasLastPos = true;

            // 银行余额快照（富甲一方）
            long bal = ReadBankBalance();
            if (bal >= 0) st.bankBalance = bal;

            if (statsDirty)
            {
                statsDirty = false;
                SaveState();
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"统计刷新异常: {e.Message}");
        }
    }

    static long ReadBankBalance()
    {
        try
        {
            var t = FindType("BankApi");
            if (t == null) return -1;
            var p = t.GetProperty("Balance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (p == null) return -1;
            object v = p.GetValue(null, null);
            return v is long l ? l : -1;
        }
        catch { return -1; }
    }

    // 供其他模块调用的计数入口
    public void NoteBoxOpened() { var st = State.stats ?? (State.stats = new CareerStats()); st.boxesOpened++; statsDirty = true; }
    public void NotePetTamed() { var st = State.stats ?? (State.stats = new CareerStats()); st.petsTamedTotal++; statsDirty = true; }
    public void NoteLowDamagePass() { var st = State.stats ?? (State.stats = new CareerStats()); st.lowDamagePasses++; statsDirty = true; }

    // ================== 交易金额口径（2026-11-08 改：按公爵币金额而不是件数，防反复买卖低价物品刷成就） ==================
    //
    // 为什么不能直接用 BuyItems/SellItems 事件：它们的第二个参数是「件数」(itemCount)，
    // 引擎在 QuestEventManager.BoughtItems(string traderName, int itemCount) 里就是这么定义的，
    // 拿不到金额。金额只能在「成交瞬间」用引擎自己的定价函数算：
    //   XUiM_Trader.GetBuyPrice (XUi, ItemValue, count, ItemClass, index)  → 总价
    //   XUiM_Trader.GetSellPrice(XUi, ItemValue, count, ItemClass)         → 总价
    // 所以流程是：事件先记下「本次成交件数」→ 成交方法 OnActivated 返回时，用商品信息 + 件数算总价。

    static int pendingTradeCount;
    static bool pendingTradeIsBuy;

    // 事件侧调用：记下本次成交件数
    static void NotePendingTrade(int count, bool isBuy)
    {
        pendingTradeCount = Math.Max(1, count);
        pendingTradeIsBuy = isBuy;
    }

    // 补丁侧调用：取出并清空（防止同一次成交被重复计算）
    public static int TakePendingTrade(bool isBuy)
    {
        if (pendingTradeCount <= 0 || pendingTradeIsBuy != isBuy) return 0;
        int c = pendingTradeCount;
        pendingTradeCount = 0;
        return c;
    }

    // 补丁侧调用：累加金额（单笔低于 TradeMinDukes 的忽略，进一步防刷）
    public static void AddTradeDukes(bool isBuy, int amount)
    {
        var m = Instance;
        if (m == null || amount <= 0) return;
        if (amount < TradeMinDukes) return;
        var st = m.State.stats ?? (m.State.stats = new CareerStats());
        if (isBuy) st.buyDukes += amount;
        else st.sellDukes += amount;
        statsDirty = true;
    }

    public const int TradeMinDukes = 20;   // 单笔交易金额下限：低于此不计（刷 1 币垃圾无效）
}

// 买入成交：ItemActionEntryPurchase.OnActivated()（反编译定位，成交后触发）
[HarmonyPatch(typeof(ItemActionEntryPurchase), "OnActivated")]
static class CareerTradeBuyPatch
{
    static void Postfix(ItemActionEntryPurchase __instance)
    {
        try
        {
            int cnt = CareerManager.TakePendingTrade(true);
            if (cnt <= 0 || __instance == null) return;
            var entry = __instance.ItemController as XUiC_TraderItemEntry;
            if (entry == null || entry.Item == null) return;
            var xui = __instance.ItemController.xui;
            if (xui == null) return;
            int amount = XUiM_Trader.GetBuyPrice(xui, entry.Item.itemValue, cnt);
            CareerManager.AddTradeDukes(true, amount);
        }
        catch { }
    }
}

// 卖出成交：ItemActionEntrySell.OnActivated()
[HarmonyPatch(typeof(ItemActionEntrySell), "OnActivated")]
static class CareerTradeSellPatch
{
    static void Postfix(ItemActionEntrySell __instance, bool __runOriginal)
    {
        // Harmony 语义：Prefix 返回 false 时原方法被跳过，但 Postfix 仍会执行。
        // 03-008 XinTraderHoverSell 的「悬停长按自动出售」在 mode==true 时正是用 Prefix 吞掉原版调用，
        // 若这里不判 __runOriginal，长按期间每一次被吞掉的触发都会给称号/统计误记一次卖出。
        // 0Harmony 实测版本 2.13.0.0（≥2.2），__runOriginal 可用。
        if (!__runOriginal) return;
        try
        {
            int cnt = CareerManager.TakePendingTrade(false);
            if (cnt <= 0 || __instance == null) return;
            var stack = __instance.ItemController as XUiC_ItemStack;
            if (stack == null || stack.ItemStack == null) return;
            var xui = __instance.ItemController.xui;
            if (xui == null) return;
            int amount = XUiM_Trader.GetSellPrice(xui, stack.ItemStack.itemValue, cnt);
            CareerManager.AddTradeDukes(false, amount);
        }
        catch { }
    }
}
