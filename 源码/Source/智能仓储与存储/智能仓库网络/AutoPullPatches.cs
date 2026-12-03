using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// v1.3.0 取料补丁：方块升级 / 方块修理 / 工具修理 缺料时，先从仓库网络补差额，再按原版语义扣真实物品。
    ///
    /// 三条链路各自的挂载点（反编译 Assembly-CSharp 实证）：
    ///   ① 方块升级 ItemActionRepair.RemoveRequiredResource(ItemInventoryData, BlockValue)
    ///      只在 OnHoldingUpdate 里「本格升级计数达标的那一刻」调用一次（L161），所以不会在蓄力过程反复抽料。
    ///   ② 方块修理 ItemActionRepair.canRemoveRequiredItem / removeRequiredItem
    ///      先有一轮「逐材料检查」循环（L298，任一不足就 return 中止），再有一轮「逐材料扣除」循环（L325）。
    ///      只挂扣除那一侧没用（根本到不了），所以检查侧负责「补进背包 + 判定放行」，扣除侧负责「真的扣掉」。
    ///   ③ 工具修理 ItemActionEntryRepair（背包界面里修工具，消耗修理材料走制作队列）
    ///      RefreshEnabled 决定「修理」按钮亮不亮；OnActivated 才是真正点击执行的那一下。
    ///      按钮不亮就点不了，所以 RefreshEnabled 侧只做「够不够」的只读查询把它点亮，真正抽取放在 OnActivated。
    ///
    /// 扣料口径统一改成「腰带 + 背包合计」（DeductCombined），原因见该方法注释。
    /// </summary>
    internal static class AutoPullPatches
    {
        // 物品名常量：与原版 ItemActionRepair.GetUpgradeItemName 读的是同一个键
        private const string PropUpgradeItem = "UpgradeBlock.Item";
        private const string PropUpgradeHitCount = "UpgradeBlock.UpgradeHitCount";

        // 连点/长按期间的失败节流：抽不到就 2 秒内不再扫箱（避免「按住修理键」把扫描跑成每帧一次）
        private const float PullFailThrottleSec = 2f;
        private static float _failTime = -999f;
        private static int _failType = -1;

        // 工具修理按钮可用性查询的短缓存：RefreshEnabled 是事件驱动的（条目绑定、背包/工具带变更时才会调），
        // 但一次开背包可能连调多次，1.5 秒缓存足以挡掉重复的整箱扫描。
        private const float SupplyCacheSec = 1.5f;
        private static float _cacheTime = -999f;
        private static int _cacheType = -1;
        private static int _cacheCount;

        internal static int Install(Harmony harmony, out int failed, out string detail)
        {
            failed = 0;
            detail = "";
            int ok = 0;
            ok += InstallOne(harmony, typeof(Patch_UpgradeCanRemoveAutoPull), "方块升级预检取料", ref failed, ref detail);
            ok += InstallOne(harmony, typeof(Patch_UpgradeAutoPull), "方块升级取料", ref failed, ref detail);
            ok += InstallOne(harmony, typeof(Patch_RepairCheckAutoPull), "方块修理补料判定", ref failed, ref detail);
            ok += InstallOne(harmony, typeof(Patch_RepairDeductCombined), "方块修理合并扣料", ref failed, ref detail);
            ok += InstallOne(harmony, typeof(Patch_ToolRepairRefresh), "工具修理按钮可用性", ref failed, ref detail);
            ok += InstallOne(harmony, typeof(Patch_ToolRepairActivate), "工具修理点击取料", ref failed, ref detail);
            return ok;
        }

        private static int InstallOne(Harmony harmony, Type t, string name, ref int failed, ref string detail)
        {
            try
            {
                harmony.PatchAll(t);
                return 1;
            }
            catch (Exception e)
            {
                failed++;
                detail += (detail.Length > 0 ? "；" : "") + name + "失败:" + e.Message;
                SnLog.Err("" + name + "补丁挂载失败！");
                SnLog.Err(e.ToString());
                return 0;
            }
        }

        // ---------------------------------------------------------------- 共用工具

        /// <summary>
        /// 按「腰带 + 背包合计」扣掉 need 个物品，返回实际扣掉的数量。
        ///
        /// 为什么不能照搬原版：原版是 inventory.DecItem(need) 不行再 bag.DecItem(need)，
        /// 于是「腰带 5 + 背包 10、需要 10」会被先扣掉腰带那 5、再让背包扣满 10 —— 一次升级吃掉 15 个；
        /// 而「腰带 5 + 背包 5、需要 10」则两个容器单看都不够，升级直接失败。
        /// 改成合计扣料后：总数永远恰好等于需要量，原版会成功的场合结果完全一致。
        ///
        /// GetItemCount 与 DecItem 都显式用 _ignoreModdedItems:true，两侧口径一致——
        /// 只有「数得出 N 个」等价于「扣得掉 N 个」，才不会出现「物品已经搬出箱子、却扣不动砖」的半成品状态。
        /// </summary>
        internal static int DeductCombined(EntityAlive owner, ItemValue iv, int need)
        {
            if (owner == null || iv == null || need <= 0) return 0;
            Inventory inv = owner.inventory;
            Bag bag = owner.bag;
            int haveInv = inv != null ? inv.GetItemCount(iv) : 0;
            int fromInv = haveInv < need ? haveInv : need;
            int removed = 0;
            if (fromInv > 0 && inv != null) removed = inv.DecItem(iv, fromInv, _ignoreModdedItems: true);
            int rest = need - removed;
            if (rest > 0 && bag != null) removed += bag.DecItem(iv, rest, _ignoreModdedItems: true);
            return removed;
        }

        internal static int CountHeld(EntityAlive owner, ItemValue iv)
        {
            if (owner == null || iv == null) return 0;
            int a = owner.inventory != null ? owner.inventory.GetItemCount(iv) : 0;
            int b = owner.bag != null ? owner.bag.GetItemCount(iv) : 0;
            return a + b;
        }

        /// <summary>
        /// 复刻 ItemActionRepair.GetUpgradeItemName：UpgradeBlock.Item 写成单个 'r' 时，
        /// 表示用方块的 RepairItems[0]（金属板修石头那类），必须真的去取 RepairItems。
        /// </summary>
        internal static string UpgradeItemNameOf(Block block)
        {
            if (block == null) return null;
            string text;
            try
            {
                if (!block.Properties.Values.ContainsKey(PropUpgradeItem)) return null;
                text = block.Properties.Values[PropUpgradeItem];
            }
            catch { return null; }
            if (text == null) return null;
            if (text.Length == 1 && text[0] == 'r')
            {
                List<Block.SItemNameCount> list = block.RepairItems;
                if (list == null || list.Count <= 0) return null;
                return list[0].ItemName;
            }
            return text;
        }

        /// <summary>原版 allowedUpgradeItems / restrictedUpgradeItems 是两个逗号分隔的白名单串；
        /// 原版因为这些名单拒收时我们绝不能抽料（否则会「抽了料却升不了级」）。</summary>
        internal static bool UpgradeAllowed(ItemActionRepair inst, string itemName)
        {
            if (inst == null || string.IsNullOrEmpty(itemName)) return true;
            try
            {
                if (!string.IsNullOrEmpty(inst.allowedUpgradeItems) && !CsvHas(inst.allowedUpgradeItems, itemName)) return false;
                if (!string.IsNullOrEmpty(inst.restrictedUpgradeItems) && CsvHas(inst.restrictedUpgradeItems, itemName)) return false;
            }
            catch { return true; }
            return true;
        }

        private static bool CsvHas(string csv, string name)
        {
            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        internal static bool PullThrottled(int itemType)
        {
            try { return itemType == _failType && (Time.time - _failTime) < PullFailThrottleSec; }
            catch { return false; }
        }

        internal static void NotePullFail(int itemType)
        {
            try { _failType = itemType; _failTime = Time.time; } catch { }
        }

        internal static bool StorageCanSupply(ItemValue iv, World world, EntityPlayer player, int need)
        {
            if (iv == null || need <= 0) return false;
            try
            {
                if (iv.type == _cacheType && (Time.time - _cacheTime) < SupplyCacheSec) return _cacheCount >= need;
                int n = AutoPullService.CountInStorage(iv, world, player, need);
                _cacheType = iv.type;
                _cacheCount = n;
                _cacheTime = Time.time;
                return n >= need;
            }
            catch { return false; }
        }

        /// <summary>工具修理三件套：被修工具 → 修理材料 → 需要几个。复刻 ItemActionEntryRepair 自己的算法。</summary>
        internal static bool TryResolveToolRepair(XUiController controller, out EntityPlayerLocal local, out ItemValue kitIv, out int need)
        {
            local = null;
            kitIv = null;
            need = 0;
            // 2026-11-12 日志修复：整条解析 try/catch 兜底 + 逐个判空。
            // 现场：`tool.RepairAmount.Value` / `RepairTools[0].Value` 对部分 UL 物品可能取到
            // null 的 DataItem，NullReference 一路冒到 Patch_ToolRepairRefresh.Postfix 的 catch，
            // 一晚上刷了 65 条「工具修理按钮补丁异常（已忽略）：Object reference not set」。
            // 这里只加防御，不改「够材料才点亮按钮」的语义：任何一步拿不到就返回 false（=不点亮）。
            try
            {
                if (controller == null) return false;
                XUi xui = controller.xui;
                if (xui == null || xui.playerUI == null) return false;
                local = xui.playerUI.entityPlayer as EntityPlayerLocal;
                if (local == null) return false;

                ItemStack stack = null;
                XUiC_ItemStack itemStackCtl = controller as XUiC_ItemStack;
                XUiC_EquipmentStack equipCtl = controller as XUiC_EquipmentStack;
                if (itemStackCtl != null)
                {
                    if (itemStackCtl.ItemStack == null || itemStackCtl.ItemStack.IsEmpty() || itemStackCtl.StackLock) return false;
                    stack = itemStackCtl.ItemStack;
                }
                else if (equipCtl != null)
                {
                    if (equipCtl.ItemStack == null || equipCtl.ItemStack.IsEmpty()) return false;
                    stack = equipCtl.ItemStack;
                }
                else
                {
                    return false;
                }

                if (stack == null || stack.itemValue == null) return false;
                ItemClass tool = ItemClass.GetForId(stack.itemValue.type);
                if (tool == null || tool.RepairTools == null || tool.RepairTools.Length <= 0) return false;

                var amountData = tool.RepairAmount;
                if (amountData == null) return false;
                int amount = amountData.Value;
                if (amount <= 0) return false;

                var kitRef = tool.RepairTools[0];
                if (kitRef == null) return false;
                // RepairTools 的元素是 DataItem<string>（物品名），不是 ItemValue
                string kitName = kitRef.Value;
                if (string.IsNullOrEmpty(kitName)) return false;
                ItemClass kit = ItemClass.GetItemClass(kitName);
                if (kit == null || kit.Id <= 0) return false;

                kitIv = new ItemValue(kit.Id);
                need = Convert.ToInt32(Math.Ceiling((float)Mathf.CeilToInt(stack.itemValue.UseTimes) / (float)amount));
                // 上限保护：残值极大时一次要几百个修理材料，只可能是计算/配置异常，直接交还原版
                if (need <= 0 || need > 200) return false;
                return true;
            }
            catch
            {
                local = null;
                kitIv = null;
                need = 0;
                return false;
            }
        }
    }

    // ---------------------------------------------------------------- ① 方块升级

    [HarmonyPatch(typeof(ItemActionRepair), "RemoveRequiredResource")]
    internal static class Patch_UpgradeAutoPull
    {
        private static bool Prefix(ItemActionRepair __instance, ItemInventoryData data, BlockValue blockValue, ref bool __result)
        {
            try
            {
                if (data == null || data.holdingEntity == null) return true;
                Block block = blockValue.Block;
                if (block == null) return true;
                // 没有 ToBlock 就不是升级方块（修理/降级路径不进这里）
                if (!block.Properties.Values.ContainsKey(Block.PropUpgradeBlockClassToBlock)) return true;

                string itemName = AutoPullPatches.UpgradeItemNameOf(block);
                bool hasItem = !string.IsNullOrEmpty(itemName);
                if (hasItem && !AutoPullPatches.UpgradeAllowed(__instance, itemName)) return true;

                // 原版这三处判假就 return false，交还原版去走失败路径，绝不擅自抽料
                int dummy;
                if (!block.Properties.Values.ContainsKey("UpgradeBlock.UpgradeHitCount")) return true;
                if (!int.TryParse(block.Properties.Values["UpgradeBlock.UpgradeHitCount"], out dummy)) return true;
                if (!hasItem) return true;
                // 原版在 GetBlockName() 为 null 时也 return false；照抄这一条，避免替原版「放行」不该放行的方块
                if (block.GetBlockName() == null) return true;

                int need;
                if (!block.Properties.Values.ContainsKey(Block.PropUpgradeBlockClassItemCount)) return true;
                if (!int.TryParse(block.Properties.Values[Block.PropUpgradeBlockClassItemCount], out need)) return true;
                if (need <= 0) return true;

                ItemValue iv = ItemClass.GetItem(itemName);
                if (iv == null || iv.type <= 0) return true;

                EntityAlive owner = data.holdingEntity;
                EntityPlayer player = owner as EntityPlayer;
                if (player == null) return true;
                if (GameManager.IsDedicatedServer) return true;      // 联机（专服）未验证，只走原版
                EntityPlayerLocal local = owner as EntityPlayerLocal;
                if (local == null) return true;                      // 只服务本机玩家

                int have = AutoPullPatches.CountHeld(owner, iv);
                int pulled = 0;
                if (have < need)
                {
                    int shortfall = need - have;
                    if (AutoPullPatches.PullThrottled(iv.type)) return true;
                    string reason;
                    pulled = AutoPullService.TakeForAutoPull(iv, shortfall, data.world, player, AutoPullService.Purpose.Upgrade, out reason);
                    if (pulled < shortfall)
                    {
                        AutoPullPatches.NotePullFail(iv.type);
                        SnLog.Warn("自动抽取不足：还需 " + (shortfall - pulled) + " 个 "
                            + AutoPullService.NameOf(iv) + " 用于升级（" + reason + "）——交还原版提示缺料");
                        return true;
                    }
                }

                int removed = AutoPullPatches.DeductCombined(owner, iv, need);
                if (removed != need)
                {
                    SnLog.Err("升级扣料异常：需要 " + need + " 实际扣掉 " + removed
                        + "（已从仓库抽 " + pulled + "，差额物品仍在背包里，未凭空生成也未丢失）");
                    return true;
                }
                try { local.AddUIHarvestingItem(new ItemStack(iv, -need)); } catch { }
                __result = true;
                if (SnLog.Once("autopull-upgrade-first"))
                    SnLog.Info("自动取料已生效：方块升级扣料改走「腰带+背包合计」并支持仓库补料。");
                return false;
            }
            catch (Exception e)
            {
                SnLog.Err("升级取料补丁异常（已交还原版）：" + e);
                return true;
            }
        }
    }

    // ---------------------------------------------------------------- ⓪ 方块升级：预检侧
    //
    // 反复出问题的真因（2026-11-14 定位）：
    //   原版 ItemActionRepair.ExecuteAction 的升级分支是
    //       if (!CanRemoveRequiredResource(data, block)) { 挂上材料名提示; return; }
    //   而 CanRemoveRequiredResource 只查「背包单边 >= 需求」或「腰带单边 >= 需求」，
    //   既不合计两边、也完全不看仓库。于是背包/腰带单边不够时它返回 false，
    //   原版就地中止 —— 后面的 RemoveRequiredResource 压根不会被调用，
    //   我们只挂在那里的补料补丁永远执行不到，玩家看到的就是"材料不足"。
    //
    // 这里把「预检」也接管：合计不足先从仓库抽出差额，抽够就放行，
    // 抽不够才交还原版去提示缺料（所以"背包+腰带+仓库都缺"才会报不足）。
    [HarmonyPatch(typeof(ItemActionRepair), "CanRemoveRequiredResource")]
    internal static class Patch_UpgradeCanRemoveAutoPull
    {
        private static bool Prefix(ItemActionRepair __instance, ItemInventoryData data, BlockValue blockValue, ref bool __result)
        {
            try
            {
                if (data == null || data.holdingEntity == null) return true;
                Block block = blockValue.Block;
                if (block == null) return true;
                if (!block.Properties.Values.ContainsKey(Block.PropUpgradeBlockClassToBlock)) return true;

                string itemName = AutoPullPatches.UpgradeItemNameOf(block);
                bool hasItem = !string.IsNullOrEmpty(itemName);
                if (hasItem && !AutoPullPatches.UpgradeAllowed(__instance, itemName)) return true;

                int dummy;
                if (!block.Properties.Values.ContainsKey("UpgradeBlock.UpgradeHitCount")) return true;
                if (!int.TryParse(block.Properties.Values["UpgradeBlock.UpgradeHitCount"], out dummy)) return true;
                if (!hasItem) return true;                 // 原版对 flag=false 直接放行，交还原版
                if (block.GetBlockName() == null) return true;

                int need;
                if (!block.Properties.Values.ContainsKey(Block.PropUpgradeBlockClassItemCount)) return true;
                if (!int.TryParse(block.Properties.Values[Block.PropUpgradeBlockClassItemCount], out need)) return true;
                if (need <= 0) return true;

                ItemValue iv = ItemClass.GetItem(itemName);
                if (iv == null || iv.type <= 0) return true;

                EntityAlive owner = data.holdingEntity;
                EntityPlayer player = owner as EntityPlayer;
                if (player == null) return true;
                if (GameManager.IsDedicatedServer) return true;
                EntityPlayerLocal local = owner as EntityPlayerLocal;
                if (local == null) return true;

                // 背包 + 腰带合计已经够 → 直接放行（不抽料、不改变原版行为）
                int have = AutoPullPatches.CountHeld(owner, iv);
                if (have >= need)
                {
                    __result = true;
                    return false;
                }

                int shortfall = need - have;
                if (AutoPullPatches.PullThrottled(iv.type)) return true;   // 刚失败过，2 秒内不重复尝试
                string reason;
                int pulled = AutoPullService.TakeForAutoPull(iv, shortfall, data.world, player, AutoPullService.Purpose.Upgrade, out reason);
                if (pulled < shortfall)
                {
                    AutoPullPatches.NotePullFail(iv.type);
                    SnLog.Warn("升级预检取料不足：还需 " + (shortfall - pulled) + " 个 "
                        + AutoPullService.NameOf(iv) + " 用于升级（" + reason + "）——交还原版提示缺料");
                    return true;
                }

                __result = true;
                if (SnLog.Once("autopull-upgrade-precheck-first"))
                    SnLog.Info("升级预检已生效：材料不足时先从仓库抽取，背包+腰带+仓库都缺才提示材料不足。");
                return false;
            }
            catch (Exception e)
            {
                SnLog.Err("升级预检取料补丁异常（已交还原版）：" + e);
                return true;
            }
        }
    }

    // ---------------------------------------------------------------- ② 方块修理：检查侧

    [HarmonyPatch(typeof(ItemActionRepair), "canRemoveRequiredItem")]
    internal static class Patch_RepairCheckAutoPull
    {
        private static bool Prefix(ItemActionRepair __instance, ItemInventoryData _data, ItemStack _itemStack, ref bool __result)
        {
            try
            {
                if (_data == null || _data.holdingEntity == null || _itemStack == null || _itemStack.count <= 0) return true;
                ItemValue iv = _itemStack.itemValue;
                if (iv == null || iv.type <= 0) return true;
                EntityAlive owner = _data.holdingEntity;
                EntityPlayer player = owner as EntityPlayer;
                if (player == null) return true;
                if (GameManager.IsDedicatedServer) return true;
                EntityPlayerLocal local = owner as EntityPlayerLocal;
                if (local == null) return true;

                int need = _itemStack.count;
                int haveInv = owner.inventory != null ? owner.inventory.GetItemCount(iv) : 0;
                int haveBag = owner.bag != null ? owner.bag.GetItemCount(iv) : 0;
                // 原版：任一个容器自己够就判过。那种情况完全交还原版，本补丁不动。
                if (haveInv >= need || haveBag >= need) return true;

                int have = haveInv + haveBag;
                int shortfall = need - have;
                if (shortfall > 0)
                {
                    if (AutoPullPatches.PullThrottled(iv.type)) return true;
                    string reason;
                    int pulled = AutoPullService.TakeForAutoPull(iv, shortfall, _data.world, player, AutoPullService.Purpose.Repair, out reason);
                    if (pulled < shortfall)
                    {
                        AutoPullPatches.NotePullFail(iv.type);
                        SnLog.Warn("自动抽取不足：还需 " + (shortfall - pulled) + " 个 "
                            + AutoPullService.NameOf(iv) + " 用于修理方块（" + reason + "）——交还原版中止修理");
                        return true;
                    }
                }
                // 到这里材料已经凑齐（或本来就在腰带+背包分着装）。
                // 不能把 __result 交给原版重算——原版要求单容器够，分装场景会判 false；
                // 真正的扣料由 Patch_RepairDeductCombined 在第二轮循环里做合并扣除。
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                SnLog.Err("修理取料补丁异常（已交还原版）：" + e);
                return true;
            }
        }
    }

    // ---------------------------------------------------------------- ② 方块修理：扣除侧

    [HarmonyPatch(typeof(ItemActionRepair), "removeRequiredItem")]
    internal static class Patch_RepairDeductCombined
    {
        private static bool Prefix(ItemActionRepair __instance, ItemInventoryData _data, ItemStack _itemStack, ref bool __result)
        {
            try
            {
                if (_data == null || _data.holdingEntity == null || _itemStack == null || _itemStack.count <= 0) return true;
                ItemValue iv = _itemStack.itemValue;
                if (iv == null || iv.type <= 0) return true;
                EntityAlive owner = _data.holdingEntity;
                if (!(owner is EntityPlayerLocal)) return true;
                if (GameManager.IsDedicatedServer) return true;

                int need = _itemStack.count;
                int removed = AutoPullPatches.DeductCombined(owner, iv, need);
                __result = removed == need;
                if (!__result)
                    SnLog.Err("修理扣料异常：需要 " + need + " 实际扣掉 " + removed + "（" + AutoPullService.NameOf(iv) + "）");
                return false;
            }
            catch (Exception e)
            {
                SnLog.Err("修理扣料补丁异常（已交还原版）：" + e);
                return true;
            }
        }
    }

    // ---------------------------------------------------------------- ③ 工具修理：按钮可用性

    [HarmonyPatch(typeof(ItemActionEntryRepair), "RefreshEnabled")]
    internal static class Patch_ToolRepairRefresh
    {
        // 只做「够不够」的只读查询，不搬任何东西：按钮亮起来之后，真正抽取发生在 OnActivated。
        // 放在 Postfix 是因为原版在这里把 Enabled/IconName 写成了「材料不足」的样子。
        private static void Postfix(ItemActionEntryRepair __instance)
        {
            try
            {
                // 2026-11-12：先把入口三件套全部判空，再进解析（解析本身也已 try/catch + 判空）。
                if (__instance == null || __instance.Enabled) return;
                if (__instance.state != ItemActionEntryRepair.StateTypes.NotEnoughMaterials) return;
                XUiController ctl = __instance.ItemController;
                if (ctl == null) return;
                EntityPlayerLocal local;
                ItemValue kitIv;
                int need;
                if (!AutoPullPatches.TryResolveToolRepair(ctl, out local, out kitIv, out need)) return;
                if (local == null || kitIv == null || need <= 0) return;
                if (!AutoPullPatches.StorageCanSupply(kitIv, null, local, need)) return;
                __instance.state = ItemActionEntryRepair.StateTypes.Normal;
                __instance.Enabled = true;
                // 原版禁用时会把图标换成书本；重新点亮要换回构造函数里那个扳手图标
                __instance.IconName = "ui_game_symbol_wrench";
                if (SnLog.Once("autopull-toolrepair-first"))
                    SnLog.Info("工具修理取料已生效：仓库网络有修理材料时点亮「修理」按钮，点击即从仓库抽取。");
            }
            catch (Exception e)
            {
                SnLog.Err("工具修理按钮补丁异常（已忽略）：" + e.Message);
            }
        }
    }

    // ---------------------------------------------------------------- ③ 工具修理：点击取料

    [HarmonyPatch(typeof(ItemActionEntryRepair), "OnActivated")]
    internal static class Patch_ToolRepairActivate
    {
        private static bool Prefix(ItemActionEntryRepair __instance)
        {
            try
            {
                EntityPlayerLocal local;
                ItemValue kitIv;
                int need;
                if (!AutoPullPatches.TryResolveToolRepair(__instance != null ? __instance.ItemController : null, out local, out kitIv, out need)) return true;
                World world = SnLocal.World();
                int have = AutoPullPatches.CountHeld(local, kitIv);
                if (have >= need) return true;                 // 身上已经够，原版照旧
                if (AutoPullPatches.PullThrottled(kitIv.type)) return true;
                string reason;
                int pulled = AutoPullService.TakeForAutoPull(kitIv, need - have, world, local, AutoPullService.Purpose.ToolRepair, out reason);
                if (pulled < need - have)
                {
                    AutoPullPatches.NotePullFail(kitIv.type);
                    SnLog.Warn("自动抽取不足：还需 " + (need - have - pulled) + " 个 "
                        + AutoPullService.NameOf(kitIv) + " 用于修理工具（" + reason + "）——交还原版提示缺料");
                }
                // 无论抽到多少都交还原版：它自己会按当下的持有量重算 num，
                // 抽不够时 num2<=0 那就是原版的「材料不足」路径，行为与原版一致。
                return true;
            }
            catch (Exception e)
            {
                SnLog.Err("工具修理取料补丁异常（已交还原版）：" + e);
                return true;
            }
        }
    }
}
