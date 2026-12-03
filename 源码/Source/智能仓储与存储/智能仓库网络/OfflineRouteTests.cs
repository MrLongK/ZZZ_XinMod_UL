using System;
using System.Collections.Generic;
using XinStorageNet;

// 独立离线测试：仅编译本文件与 StorageRouteLogic.cs，不加载游戏程序集。
#if !XIN_STORAGE_NET
internal static class OfflineRouteTests
{
    private static int _passed;
    private static int _failed;

    private static StorageRouteChest Chest(string tag, bool access, bool space)
    {
        return new StorageRouteChest { TagId = tag, Accessible = access, HasSpace = space };
    }

    private static void Check(string name, bool condition)
    {
        if (condition) { _passed++; Console.WriteLine("PASS " + name); }
        else { _failed++; Console.WriteLine("FAIL " + name); }
    }

    private static void Main()
    {
        var normalAndMisc = new List<StorageRouteChest> { Chest("misc", true, true), Chest("vehicles", true, true) };
        StorageRouteResult r = StorageRouteLogic.Find(normalAndMisc, null,
            delegate (string tag) { return tag == "vehicles"; }, false);
        Check("正常标签优先于更近的杂项箱", r.Index == 1 && r.Kind == StorageRouteKind.Tagged);
        r = StorageRouteLogic.Find(normalAndMisc, null,
            delegate (string tag) { return tag == "misc"; }, r.NeedsMiscPass);
        Check("未匹配物品第二轮进入杂项箱", r.Index == 0 && r.Kind == StorageRouteKind.Misc);

        var noMisc = new List<StorageRouteChest> { Chest("resources", true, true) };
        string leftTag;
        string reason = StorageRouteLogic.LeftReason(noMisc, null, "misc", true,
            delegate (string tag) { return tag == "misc"; }, out leftTag);
        Check("无杂项箱给出缺箱原因", reason == "no_chest" && leftTag == "misc");
        Check("无杂项箱时不误报没有挂签箱", noMisc.Count == 1);
        reason = StorageRouteLogic.LeftReason(noMisc, null, "vehicles", true,
            delegate (string tag) { return tag == "vehicles"; }, out leftTag);
        Check("明确分类缺箱不误报缺杂项", reason == "no_chest" && leftTag == "vehicles");

        var fullMisc = new List<StorageRouteChest> { Chest("misc", true, false) };
        reason = StorageRouteLogic.LeftReason(fullMisc, null, "misc", true,
            delegate (string tag) { return tag == "misc"; }, out leftTag);
        Check("杂项箱满与缺箱分开", reason == "folder_full" && leftTag == "misc");

        var lockedMisc = new List<StorageRouteChest> { Chest("misc", false, true) };
        reason = StorageRouteLogic.LeftReason(lockedMisc, null, "misc", true,
            delegate (string tag) { return tag == "misc"; }, out leftTag);
        Check("杂项箱无权限单独提示", reason == "no_access");

        var explicitMisc = new List<StorageRouteChest> { Chest("resources", true, true) };
        r = StorageRouteLogic.Find(explicitMisc, "resources",
            delegate (string tag) { return tag == "resources"; }, false);
        Check("局部分类不触发杂项兜底", r.Index == 0 && !r.NeedsMiscPass);
        r = StorageRouteLogic.Find(explicitMisc, "misc",
            delegate (string tag) { return tag == "misc"; }, false);
        Check("局部倒杂项直接进杂项箱", r.Index < 0 && !r.NeedsMiscPass);

        Check("遗漏用途自动归类为载具", StorageRouteLogic.AutomaticPurpose("smallEngine") == "vehicles"
            && StorageRouteLogic.AutomaticPurpose("carBattery") == "vehicles"
            && StorageRouteLogic.AutomaticPurpose("ulmCarEngine") == "vehicles"
            && StorageRouteLogic.AutomaticPurpose("ulmCarBattery") == "vehicles"
            && StorageRouteLogic.AutomaticPurpose("ulmElectricMotor") == "vehicles");
        Check("歧义物品按用途自动裁决", StorageRouteLogic.AutomaticPurpose("drugAtomJunkies") == "medical"
            && StorageRouteLogic.AutomaticPurpose("drinkJarBeer") == "drinks"
            && StorageRouteLogic.AutomaticPurpose("foodFrostbiteSmoothie") == "food"
            && StorageRouteLogic.AutomaticPurpose("modGunScopeLarge") == "mods"
            && StorageRouteLogic.AutomaticPurpose("ulmResourceLithiumBattery") == null);

        Check("严格杂项必须同时无配方参与且无前置类别",
            StorageRouteLogic.EligibleForMisc(false, false)
            && !StorageRouteLogic.EligibleForMisc(true, false)
            && !StorageRouteLogic.EligibleForMisc(false, true)
            && !StorageRouteLogic.EligibleForMisc(true, true));
        Check("词缀令牌不能仅因名称自动进杂项", StorageRouteLogic.AutomaticPurpose("affixBlankToken") == null);
        Check("缺少专属箱不等于获得杂项资格", StorageRouteLogic.EligibleForMisc(false, true) == false);
        Check("指定杂项不合格不误报缺箱", StorageRouteLogic.LeftMessage("strict_misc_ineligible", "杂项").Contains("不符合杂项条件")
            && !StorageRouteLogic.LeftMessage("strict_misc_ineligible", "杂项").Contains("没有杂项箱"));
        Check("合格杂项缺箱提示保持不变", StorageRouteLogic.LeftMessage("no_chest", "杂项").Contains("没有杂项箱"));
        Check("货币安全排除提示不被类别覆盖", StorageRouteLogic.LeftMessage("excluded", "杂项") == "该物品按安全规则保留在背包");

        Console.WriteLine("RESULT passed=" + _passed + " failed=" + _failed);
        Environment.Exit(_failed == 0 ? 0 : 1);
    }
}
#endif
