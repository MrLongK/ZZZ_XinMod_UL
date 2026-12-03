using System;
using System.Collections.Generic;

// Minimal game API doubles. These tests never deploy or load these types in game.
public class ItemValue
{
    public int type;
    public ItemClass ItemClass;
    public ItemValue(int type, bool createDefaultParts = false) { this.type = type; ItemClass = ItemClass.GetForId(type); }
}
public class ItemStack
{
    public ItemValue itemValue;
    public int count;
    public ItemStack(ItemValue value, int count) { itemValue = value; this.count = count; }
}
public class Recipe
{
    public int itemValueType;
    public List<ItemStack> ingredients = new List<ItemStack>();
    public string Name;
}
public static class CraftingManager
{
    public static readonly List<Recipe> Recipes = new List<Recipe>();
    public static bool ThrowOnQuery;
    public static List<Recipe> GetRecipes(string name)
    {
        if (ThrowOnQuery) throw new InvalidOperationException("simulated recipe query failure");
        return Recipes.FindAll(delegate (Recipe r) { return r.Name == name; });
    }
    public static List<Recipe> GetAllRecipes() { return Recipes; }
    public static Recipe GetScrapableRecipe(ItemValue value, int count) { return null; }
}
public class ItemClass
{
    private static readonly Dictionary<int, ItemClass> ByType = new Dictionary<int, ItemClass>();
    private readonly int _type;
    private readonly string _name;
    private readonly string _groups;
    private readonly bool _block;
    public readonly FastItemTags ItemTags;
    private ItemClass(int type, string name, string groups, bool block, string tags)
    {
        _type = type; _name = name; _groups = groups; _block = block; ItemTags = new FastItemTags(tags);
    }
    public string GetItemName() { return _name; }
    public string[] Groups { get { return _groups.Split(','); } }
    public bool IsBlock() { return _block; }
    public Block GetBlock() { return new Block { GroupNames = Groups }; }
    public static ItemClass GetForId(int type) { return ByType[type]; }
    public static ItemValue GetItem(string name)
    {
        foreach (ItemClass item in ByType.Values)
            if (item._name == name) return new ItemValue(item._type, false);
        throw new InvalidOperationException("Unknown item " + name);
    }
    public static void Add(int type, string name, string groups, bool block, string tags)
    {
        ByType[type] = new ItemClass(type, name, groups, block, tags);
    }
}
public class BlockProperties
{
    public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
}
public class Block
{
    public string[] GroupNames;
    public readonly BlockProperties Properties = new BlockProperties();
}
public struct FastItemTags
{
    private readonly string _text;
    public FastItemTags(string text) { _text = text; }
    public override string ToString() { return _text ?? ""; }
}
public static class Localization
{
    public static string Get(string key) { return key; }
}
namespace XinStorageNet
{
    internal static class SnCfg
    {
        public static string ReadAllTextUtf8(string path) { return System.IO.File.ReadAllText(path); }
    }
    internal static class SnLog
    {
        public static void Info(string text) { Console.WriteLine("INFO " + text); }
        public static void Warn(string text) { Console.WriteLine("WARN " + text); }
        public static void Err(string text) { Console.WriteLine("ERR " + text); }
        public static void Count(string text) { }
        public static bool Once(string key) { return true; }
    }
}
