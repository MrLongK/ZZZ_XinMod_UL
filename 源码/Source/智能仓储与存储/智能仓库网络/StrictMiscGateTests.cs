using System;
using System.Collections.Generic;
using System.Reflection;
using XinStorageNet;

// Independent strict-misc gate tests, compiled without game assemblies.
internal static class StrictMiscGateTests
{
    private static int _passed;
    private static int _failed;

    private static void Check(string name, bool condition)
    {
        if (condition) { _passed++; Console.WriteLine("PASS " + name); }
        else { _failed++; Console.WriteLine("FAIL " + name); }
    }

    private static Recipe AddRecipe(string output, int type, params int[] ingredientTypes)
    {
        var recipe = new Recipe { Name = output, itemValueType = type };
        foreach (int ingredientType in ingredientTypes)
            recipe.ingredients.Add(new ItemStack(new ItemValue(ingredientType, false), 1));
        CraftingManager.Recipes.Add(recipe);
        return recipe;
    }

    private static void LoadTables(Dictionary<string, string> mapping, Dictionary<string, string> manual)
    {
        Type type = typeof(TagCatalog);
        FieldInfo loaded = type.GetField("s_tablesLoaded", BindingFlags.Static | BindingFlags.NonPublic);
        loaded.SetValue(null, false);
        var mapped = (Dictionary<string, string>)type.GetField("s_mappedCat", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var manually = (Dictionary<string, string>)type.GetField("s_manualCat", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        mapped.Clear(); manually.Clear();
        foreach (var pair in mapping) mapped[pair.Key] = pair.Value;
        foreach (var pair in manual) manually[pair.Key] = pair.Value;
    }

    private static void Main()
    {
        ItemClass.Add(1, "palletEmpty", "Resources", true, "");
        ItemClass.Add(2, "affixBlankToken", "", false, "");
        ItemClass.Add(3, "strictlyUseless", "", false, "");
        ItemClass.Add(4, "unknownIngredient", "", false, "");
        ItemClass.Add(5, "burningBarrelPlayer", "Furniture,Player", true, "");
        ItemClass.Add(6, "craftableUnknown", "", false, "");
        ItemClass.Add(7, "casinoCoin", "Resources", false, "dukes");
        AddRecipe("craftableUnknown", 6, 1);
        AddRecipe("madeFromUnknownIngredient", 6, 4);
        AddRecipe("madeFromAffixToken", 6, 2);

        Check("无配方且无前置类别才能进杂项", TagCatalog.Accepts("misc", ItemClass.GetForId(3)));
        Check("普通方块不能进杂项", !TagCatalog.Accepts("misc", ItemClass.GetForId(1)));
        Check("普通方块按前置规则归资源", TagCatalog.Accepts("resources", ItemClass.GetForId(1)));
        Check("配方产物不能进杂项", !TagCatalog.Accepts("misc", ItemClass.GetForId(6)));
        Check("配方材料不能进杂项", !TagCatalog.Accepts("misc", ItemClass.GetForId(4)));
        Check("配方材料未识别时显示未分类而非杂项", TagCatalog.TagOf(ItemClass.GetForId(4)) == null);
        Check("词缀令牌不能仅凭名字绕过配方门禁", !TagCatalog.Accepts("misc", ItemClass.GetForId(2)));
        CraftingManager.Recipes.Clear();
        var cache = (Dictionary<int, bool>)typeof(TagCatalog).GetField("s_craftingParticipation", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        cache.Clear();
        Check("无配方无用途的令牌可经严格门禁入杂项", TagCatalog.Accepts("misc", ItemClass.GetForId(2)));
        Check("燃烧桶按照明用途归电气", TagCatalog.Accepts("electrical", ItemClass.GetForId(5))
            && !TagCatalog.Accepts("misc", ItemClass.GetForId(5)));

        AddRecipe("craftableUnknown", 6, 1);
        AddRecipe("madeFromUnknownIngredient", 6, 4);
        AddRecipe("madeFromAffixToken", 6, 2);
        cache.Clear();
        LoadTables(new Dictionary<string, string> { { "craftableunknown", "misc" } }, new Dictionary<string, string>());
        Check("映射表旧杂项不能绕过配方门禁", !TagCatalog.Accepts("misc", ItemClass.GetForId(6)));
        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string>());
        Check("映射表非空分类不会被后续查询污染", TagCatalog.Accepts("resources", ItemClass.GetForId(1))
            && TagCatalog.TagOf(ItemClass.GetForId(1)) == "resources");
        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string> { { "craftableunknown", "misc" } });
        Check("人工旧杂项不能凌驾新定义", !TagCatalog.Accepts("misc", ItemClass.GetForId(6)));
        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string> { { "casinocoin", "resources" } });
        Check("货币人工资源例外保持有效", TagCatalog.Accepts("resources", ItemClass.GetForId(7)));
        Check("货币人工资源例外不进杂项", !TagCatalog.Accepts("misc", ItemClass.GetForId(7)));

        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string> { { "strictlyuseless", "" } });
        Check("空人工分类不破坏严格杂项资格", TagCatalog.Accepts("misc", ItemClass.GetForId(3))
            && TagCatalog.TagOf(ItemClass.GetForId(3)) == "misc");
        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string> { { "casinocoin", "" } });
        Check("空人工分类不关闭货币硬排除", TagCatalog.IsHardExcluded(ItemClass.GetForId(7))
            && !TagCatalog.Accepts("misc", ItemClass.GetForId(7)));
        LoadTables(new Dictionary<string, string>(), new Dictionary<string, string>());
        CraftingManager.ThrowOnQuery = true;
        cache.Clear();
        Check("配方查询异常时本次拒绝杂项", !TagCatalog.Accepts("misc", ItemClass.GetForId(3)));
        CraftingManager.ThrowOnQuery = false;
        Check("配方查询异常不缓存后续可恢复", TagCatalog.Accepts("misc", ItemClass.GetForId(3)));

        Console.WriteLine("RESULT passed=" + _passed + " failed=" + _failed);
        Environment.Exit(_failed == 0 ? 0 : 1);
    }
}
