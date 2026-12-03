// 近战附魔书系统 v2 · 玩法层（xinEnchantBooks）
// 作者：Xinyu莘禹
// 编译：Roslyn csc（C#5 语法，勿用 ?. / $"..." / out var / 元组 / nameof）
// 数据落点：ItemValue.Metadata["xinEnch"] = "id:lvl,id:lvl,..."（存档只持久化 Metadata，Meta 只有 16 位）

using System;
using System.Collections.Generic;
using HarmonyLib;
using System.Reflection;
using UnityEngine;
using System.IO;
using System.Xml;

// ───────────────────────── 附魔数据表 ─────────────────────────
public class XinEnchDef
{
    public int Id;
    public string Key;      // 与 XML 里 xin_ench_<Key>_<lvl> / 书 xinBook_Ench_<Key>_<Roman> 对应
    public int MaxLvl;
    public string Group;    // A/A2/B/C/D/E/-
    public string Rarity;   // 普通/稀有/史诗/传说
    public int Price;       // 公爵币
    public string Channel;  // 被=buff被动 命=命中 杀=击杀 受=受击 补=耐久

    public XinEnchDef(int id, string key, int maxLvl, string group, string rarity, int price, string channel)
    {
        Id = id; Key = key; MaxLvl = maxLvl; Group = group; Rarity = rarity; Price = price; Channel = channel;
    }
}

public static class XinEnchTable
{
    public const int MetadataVersion = 1;

    public static readonly XinEnchDef[] All = new XinEnchDef[]
    {
        new XinEnchDef(1,  "sharp",       5, "A",  "普通", 250,  "被"),
        new XinEnchDef(2,  "undead",      5, "A",  "普通", 250,  "被"),
        new XinEnchDef(3,  "arthropod",   5, "A",  "普通", 250,  "被"),
        new XinEnchDef(4,  "giant",       3, "A",  "稀有", 800,  "命"),
        new XinEnchDef(5,  "dragon",      2, "A",  "传说", 5000, "被"),
        new XinEnchDef(6,  "armorpen",    4, "A2", "稀有", 800,  "命"),
        new XinEnchDef(7,  "density",     3, "-",  "稀有", 800,  "命"),
        new XinEnchDef(8,  "heavy",       3, "-",  "普通", 250,  "命"),
        new XinEnchDef(9,  "execute",     3, "-",  "史诗", 2000, "命"),
        new XinEnchDef(10, "backstrike",  3, "-",  "稀有", 800,  "命"),
        new XinEnchDef(11, "fire",        2, "B",  "普通", 250,  "命"),
        new XinEnchDef(12, "frost",       2, "B",  "普通", 250,  "命"),
        new XinEnchDef(13, "poison",      3, "B",  "稀有", 800,  "命"),
        new XinEnchDef(14, "bleed",       3, "B",  "普通", 250,  "命"),
        new XinEnchDef(15, "lightning",   3, "B",  "史诗", 2000, "命"),
        new XinEnchDef(16, "lifesteal",   2, "B",  "稀有", 800,  "命"),
        new XinEnchDef(17, "manasteal",   2, "B",  "普通", 250,  "命"),
        new XinEnchDef(18, "knockback",   2, "-",  "普通", 250,  "被"),
        new XinEnchDef(19, "daze",        2, "-",  "稀有", 800,  "命"),
        new XinEnchDef(20, "cripple",     2, "-",  "稀有", 800,  "命"),
        new XinEnchDef(21, "disarm",      1, "-",  "史诗", 2000, "命"),
        new XinEnchDef(22, "looting",     3, "C",  "稀有", 800,  "杀"),
        new XinEnchDef(23, "durability",  3, "D",  "普通", 250,  "被"),
        new XinEnchDef(24, "mending",     1, "D",  "史诗", 2000, "杀"),
        new XinEnchDef(25, "scavenger",   3, "C",  "史诗", 2000, "杀"),
        new XinEnchDef(26, "wildlore",    3, "C",  "传说", 5000, "杀"),
        new XinEnchDef(27, "immortal",    1, "D",  "传说", 5000, "补"),
        new XinEnchDef(28, "light",       3, "-",  "普通", 250,  "被"),
        new XinEnchDef(29, "swift",       3, "-",  "普通", 250,  "被"),
        new XinEnchDef(30, "power",       2, "-",  "普通", 250,  "被"),
        new XinEnchDef(31, "nimble",      1, "-",  "稀有", 800,  "被"),
        new XinEnchDef(32, "combo",       3, "-",  "史诗", 2000, "命"),
        new XinEnchDef(33, "charge",      3, "-",  "稀有", 800,  "命"),
        new XinEnchDef(34, "berserk",     3, "-",  "史诗", 2000, "被"),
        new XinEnchDef(35, "onslaught",   2, "-",  "稀有", 800,  "杀"),
        new XinEnchDef(36, "echo",        2, "-",  "史诗", 2000, "命"),
        new XinEnchDef(37, "executioner", 1, "-",  "稀有", 800,  "杀"),
        new XinEnchDef(38, "soulharvest", 3, "-",  "传说", 5000, "杀"),
        new XinEnchDef(39, "nightwalker", 2, "E",  "普通", 250,  "被"),
        new XinEnchDef(40, "bloodmoon",   2, "E",  "稀有", 800,  "被"),
        new XinEnchDef(41, "dawn",        2, "E",  "普通", 250,  "被"),
        new XinEnchDef(42, "hellfire",    2, "E",  "稀有", 800,  "被"),
        new XinEnchDef(43, "raindance",   1, "E",  "稀有", 800,  "被"),
        new XinEnchDef(44, "thorns",      3, "-",  "普通", 250,  "受"),
        new XinEnchDef(45, "frostspike",  2, "-",  "稀有", 800,  "受"),
        new XinEnchDef(46, "rebound",     2, "-",  "稀有", 800,  "受"),
        new XinEnchDef(47, "guard",       2, "-",  "普通", 250,  "被")
    };

    private static Dictionary<int, XinEnchDef> byId;
    private static Dictionary<string, XinEnchDef> byKey;

    public static void EnsureInit()
    {
        if (byId != null) return;
        byId = new Dictionary<int, XinEnchDef>(64);
        byKey = new Dictionary<string, XinEnchDef>(64, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < All.Length; i++)
        {
            byId[All[i].Id] = All[i];
            byKey[All[i].Key] = All[i];
        }
    }

    public static XinEnchDef Get(int id)
    {
        EnsureInit();
        XinEnchDef d;
        if (byId.TryGetValue(id, out d)) return d;
        return null;
    }

    public static XinEnchDef GetByKey(string key)
    {
        EnsureInit();
        XinEnchDef d;
        if (key != null && byKey.TryGetValue(key, out d)) return d;
        return null;
    }
}

// ───────────────────────── 词条与存取 ─────────────────────────
public class XinEnchEntry
{
    public int Id;
    public int Lvl;
    public XinEnchEntry(int id, int lvl) { Id = id; Lvl = lvl; }
}

public static class XinEnchStore
{
    public const string Key = "xinEnch";

    // 命中路径每次攻击都会调 TryGet，绝不能在稳态下反复 new List / Split
    private static ItemValue cacheIv;
    private static string cacheRaw;
    private static List<XinEnchEntry> cacheList;

    /// 解析 Metadata 串 "1:5,11:2"；无数据返回 false（高频路径：先判 HasMetadata 早退）
    public static bool TryGet(ItemValue _iv, out List<XinEnchEntry> list)
    {
        list = null;
        if (_iv == null) return false;
        string raw;
        if (!_iv.TryGetMetadata(Key, out raw) || string.IsNullOrEmpty(raw)) return false;

        if (cacheList != null && cacheIv == _iv && cacheRaw == raw)
        {
            list = cacheList;   // 同一把武器、metadata 未变 → 复用，攻击路径零分配
            return true;
        }

        list = new List<XinEnchEntry>(8);
        string[] parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p.Length == 0) continue;
            int c = p.IndexOf(':');
            if (c <= 0) continue;
            int id, lvl;
            if (!int.TryParse(p.Substring(0, c), out id)) continue;
            if (!int.TryParse(p.Substring(c + 1), out lvl)) continue;
            XinEnchDef d = XinEnchTable.Get(id);
            if (d == null) continue;
            if (lvl < 1) lvl = 1;
            if (lvl > d.MaxLvl) lvl = d.MaxLvl;
            list.Add(new XinEnchEntry(id, lvl));
        }
        if (list.Count > 0)
        {
            cacheIv = _iv;
            cacheRaw = raw;
            cacheList = list;
        }
        return list.Count > 0;
    }

    public static int GetLvl(List<XinEnchEntry> list, int id)
    {
        if (list == null) return 0;
        for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return list[i].Lvl;
        return 0;
    }

    public static void Save(ItemValue _iv, List<XinEnchEntry> list)
    {
        if (_iv == null) return;
        if (list == null || list.Count == 0)
        {
            _iv.RemoveMetaData(Key);
            return;
        }
        System.Text.StringBuilder sb = new System.Text.StringBuilder(64);
        for (int i = 0; i < list.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(list[i].Id);
            sb.Append(':');
            sb.Append(list[i].Lvl);
        }
        _iv.SetMetadata(Key, sb.ToString());
    }

    /// 冲突校验：返回 null=可加，非 null=拒绝原因
    public static string CanApply(List<XinEnchEntry> list, XinEnchDef def, out bool isUpgrade)
    {
        isUpgrade = false;
        if (list == null) list = new List<XinEnchEntry>();

        // 同 ID：可升级 / 已满级
        int cur = GetLvl(list, def.Id);
        if (cur > 0)
        {
            if (cur >= def.MaxLvl) return "该附魔已达最高等级（" + Rarity2Roman(def.MaxLvl) + "）";
            isUpgrade = true;
            return null;
        }
        // 同组互斥（A / C / D / E；A2 独立；B 元素同元素禁重复已在上面拦截）
        if (def.Group != null && def.Group != "-" && def.Group != "B")
        {
            for (int i = 0; i < list.Count; i++)
            {
                XinEnchDef other = XinEnchTable.Get(list[i].Id);
                if (other == null) continue;
                if (other.Group == def.Group)
                    return "与已有附魔「" + other.Key + "」互斥（同为冲突组 " + def.Group + "）";
            }
        }
        return null;
    }

    public static string Rarity2Roman(int lvl)
    {
        string[] r = { "", "I", "II", "III", "IV", "V" };
        if (lvl >= 1 && lvl <= 5) return r[lvl];
        return lvl.ToString();
    }
}

// ───────────────────────── 近战武器判定 ─────────────────────────
public static class XinEnchUtil
{
    public static bool IsMelee(ItemValue _iv)
    {
        if (_iv == null || _iv.ItemClass == null) return false;
        string n = _iv.ItemClass.Name;
        if (string.IsNullOrEmpty(n)) return false;
        if (!n.StartsWith("meleeWpn") && !n.StartsWith("meleeTool")) return false;
        if (n.IndexOf("Admin", StringComparison.Ordinal) >= 0) return false;
        if (n.IndexOf("Parts", StringComparison.Ordinal) >= 0) return false;
        return true;
    }

    public static ItemValue HeldItem(Inventory _inv)
    {
        if (_inv == null) return null;
        return _inv.holdingItemItemValue;
    }
}

// ───────────────────────── buff 挂摘（[被] 类生效的唯一途径）─────────────────────────
public static class XinEnchBuffSync
{
    /// 幂等：先摘本模组所有 buff，再按附魔挂上
    public static void Sync(EntityAlive _ea, ItemValue _held)
    {
        if (!XinEnchCfg.EnableEffects) { RemoveAll(_ea); return; }   // 全局停用时摘掉常驻 buff
        if (_ea == null) return;
        RemoveAll(_ea);

        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(_held, out list)) return;

        int added = 0;
        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null) continue;
            if (d.Channel != "被") continue;           // 命中/击杀/受击/耐久 类不常驻
            if (d.Key == "knockback") continue;         // 击退走 buff 内的 triggered_effect，也在下面挂
            string b = "xin_ench_" + d.Key + "_" + list[i].Lvl;
            if (_ea.Buffs.AddBuff(b) == EntityBuffs.BuffStatus.Added) added++;
        }
        // 击退与狂战攻速附加
        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null) continue;
            if (d.Key == "knockback")
            {
                _ea.Buffs.AddBuff("xin_ench_knockback_" + list[i].Lvl);
                added++;
            }
            if (d.Key == "berserk")
            {
                _ea.Buffs.AddBuff("xin_ench_berserk_as_" + list[i].Lvl);
                added++;
            }
        }
        if (added > 0 && !_ea.isEntityRemote)
            Log.Out("[XinEnch] 已生效：武器 " + _held.ItemClass.Name + " 挂载 " + added + " 个附魔被动");
    }

    public static void RemoveAll(EntityAlive _ea)
    {
        if (_ea == null || _ea.Buffs == null) return;
        XinEnchTable.EnsureInit();
        for (int i = 0; i < XinEnchTable.All.Length; i++)
        {
            XinEnchDef d = XinEnchTable.All[i];
            for (int lv = 1; lv <= d.MaxLvl; lv++)
            {
                _ea.Buffs.RemoveBuff("xin_ench_" + d.Key + "_" + lv, false);
            }
            // 狂战攻速附加 buff 也摘掉
            if (d.Key == "berserk")
                for (int lv = 1; lv <= d.MaxLvl; lv++)
                    _ea.Buffs.RemoveBuff("xin_ench_berserk_as_" + lv, false);
        }
    }
}

// ───────────────────────── 命中侧效果（[命] 类）─────────────────────────
public static class XinEnchHitLogic
{
    /// 元素 DoT / 控制 / 能量汲取：按概率 AddBuff 到目标
    public static void ApplyOnHit(EntityAlive _attacker, EntityAlive _target, ItemValue _weapon, float _damage)
    {
        if (_attacker == null || _target == null || _weapon == null) return;
        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(_weapon, out list)) return;

        int idx = _attacker.rand.RandomRange(0, 100);

        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null || d.Channel != "命") continue;
            int lvl = list[i].Lvl;

            if (d.Key == "fire" || d.Key == "frost" || d.Key == "poison" || d.Key == "bleed"
                || d.Key == "cripple" || d.Key == "lightning")
            {
                if (idx < (int)(XinEnchCfg.Hit_DotChance * 100f))
                    _target.Buffs.AddBuff("xin_debuff_" + d.Key + "_" + lvl, _attacker.entityId);
            }
            else if (d.Key == "daze")
            {
                if (idx < (int)((XinEnchCfg.Hit_DazeChanceBase + XinEnchCfg.Hit_DazeChancePerLvl * lvl) * 100f))
                {
                    _target.Buffs.AddBuff("xin_debuff_stun", _attacker.entityId);
                }
            }
            else if (d.Key == "lifesteal")
            {
                // 伤害 5%/8% 转生命
                int heal = (int)(_damage * (lvl == 1 ? XinEnchCfg.Steal_Lifesteal1 : XinEnchCfg.Steal_Lifesteal2));
                if (heal < 1) heal = 1;
                if (idx < 40) _attacker.AddHealth(heal);
            }
            else if (d.Key == "manasteal")
            {
                int st = (int)(_damage * (lvl == 1 ? XinEnchCfg.Steal_Manasteal1 : XinEnchCfg.Steal_Manasteal2));
                if (st < 1) st = 1;
                if (idx < 40) _attacker.AddStamina((float)st);
            }
            else if (d.Key == "disarm")
            {
                // 原版无缴械机制，用眩晕近似（V2.6 无 KilledBy / 无卸下武器 API）
                if (idx < (int)(XinEnchCfg.Hit_DisarmChance * 100f)) _target.Buffs.AddBuff("xin_debuff_stun", _attacker.entityId);
            }
        }
    }
}

// ───────────────────────── 运行期配置（Config\xinEnchantConfig.xml）─────────────────────────
// 红线：数值一律走 XML/Config，C# 里不留裸常量。只在本类里保留"读不到文件时的默认值"。
public static class XinEnchCfg
{
    public static bool Enabled = true;
    public static bool EnableTable = true;
    public static bool EnableDrops = true;
    public static bool EnableEffects = true;

    public static float Hit_DotChance = 0.35f;
    public static float Hit_DazeChanceBase = 0.10f;
    public static float Hit_DazeChancePerLvl = 0.06f;
    public static float Hit_DisarmChance = 0.20f;
    public static float Hit_ExecuteThreshold = 0.25f;
    public static float Hit_ExecuteBonusPerLvl = 0.30f;
    public static int Hit_MaxEnchantPerWeapon = 200;

    public static float Steal_Lifesteal1 = 0.05f;
    public static float Steal_Lifesteal2 = 0.08f;
    public static float Steal_Manasteal1 = 0.08f;
    public static float Steal_Manasteal2 = 0.15f;

    public static int Combat_ComboMinHits = 3;
    public static float Combat_ComboWindow = 3f;
    public static float Combat_ComboBonusPerLvl = 0.05f;
    public static float Combat_ChargeGap = 2f;
    public static float Combat_ChargeBonusPerLvl = 0.15f;
    public static float Combat_BackstrikeGap = 5f;
    public static float Combat_BackstrikeBonusPerLvl = 0.20f;
    public static float Combat_EchoChancePerLvl = 0.15f;
    public static float Combat_EchoBonus = 0.5f;

    public static float Hurt_ThornsPerLvlBase = 4f;
    public static float Hurt_ThornsPerLvlStep = 2f;

    private static bool B(XmlElement _e, string _n, bool _d)
    {
        if (_e == null) return _d;
        string v = _e.GetAttribute(_n);
        if (string.IsNullOrEmpty(v)) return _d;
        return v.Trim().ToLower() == "true";
    }

    private static float F(XmlElement _e, string _n, float _d)
    {
        if (_e == null) return _d;
        string v = _e.GetAttribute(_n);
        if (string.IsNullOrEmpty(v)) return _d;
        float r;
        if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r)) return r;
        return _d;
    }

    private static int I(XmlElement _e, string _n, int _d)
    {
        if (_e == null) return _d;
        string v = _e.GetAttribute(_n);
        if (string.IsNullOrEmpty(v)) return _d;
        int r;
        if (int.TryParse(v, out r)) return r;
        return _d;
    }

    /// 只在 InitMod 里调用一次；缺文件或缺属性都回退默认值，绝不抛异常打断模组加载
    public static void Load()
    {
        try
        {
            string dir = System.Reflection.Assembly.GetExecutingAssembly().Location;
            dir = System.IO.Path.GetDirectoryName(dir);
            string p = System.IO.Path.Combine(System.IO.Path.Combine(dir, "Config"), "xinEnchantConfig.xml");
            if (!System.IO.File.Exists(p))
            {
                Log.Out("[XinEnch] 未找到 Config/xinEnchantConfig.xml，全部使用内置默认值");
                return;
            }
            XmlDocument doc = new XmlDocument();
            doc.Load(p);
            XmlElement root = doc.DocumentElement;

            XmlElement g = root["Global"];
            Enabled = B(g, "Enabled", Enabled);
            // 总开关关掉时，三个分项一起失效（数据与已附魔武器保留）
            EnableTable = Enabled && B(g, "EnableTable", EnableTable);
            EnableDrops = Enabled && B(g, "EnableDrops", EnableDrops);
            EnableEffects = Enabled && B(g, "EnableEffects", EnableEffects);

            XmlElement h = root["Hit"];
            Hit_DotChance = F(h, "DotChance", Hit_DotChance);
            Hit_DazeChanceBase = F(h, "DazeChanceBase", Hit_DazeChanceBase);
            Hit_DazeChancePerLvl = F(h, "DazeChancePerLvl", Hit_DazeChancePerLvl);
            Hit_DisarmChance = F(h, "DisarmChance", Hit_DisarmChance);
            Hit_ExecuteThreshold = F(h, "ExecuteHealthThreshold", Hit_ExecuteThreshold);
            Hit_ExecuteBonusPerLvl = F(h, "ExecuteBonusPerLvl", Hit_ExecuteBonusPerLvl);
            Hit_MaxEnchantPerWeapon = I(h, "MaxEnchantPerWeapon", Hit_MaxEnchantPerWeapon);

            XmlElement st = root["Steal"];
            Steal_Lifesteal1 = F(st, "Lifesteal1", Steal_Lifesteal1);
            Steal_Lifesteal2 = F(st, "Lifesteal2", Steal_Lifesteal2);
            Steal_Manasteal1 = F(st, "Manasteal1", Steal_Manasteal1);
            Steal_Manasteal2 = F(st, "Manasteal2", Steal_Manasteal2);

            XmlElement c = root["Combat"];
            Combat_ComboMinHits = I(c, "ComboMinHits", Combat_ComboMinHits);
            Combat_ComboWindow = F(c, "ComboWindow", Combat_ComboWindow);
            Combat_ComboBonusPerLvl = F(c, "ComboBonusPerLvl", Combat_ComboBonusPerLvl);
            Combat_ChargeGap = F(c, "ChargeGap", Combat_ChargeGap);
            Combat_ChargeBonusPerLvl = F(c, "ChargeBonusPerLvl", Combat_ChargeBonusPerLvl);
            Combat_BackstrikeGap = F(c, "BackstrikeGap", Combat_BackstrikeGap);
            Combat_BackstrikeBonusPerLvl = F(c, "BackstrikeBonusPerLvl", Combat_BackstrikeBonusPerLvl);
            Combat_EchoChancePerLvl = F(c, "EchoChancePerLvl", Combat_EchoChancePerLvl);
            Combat_EchoBonus = F(c, "EchoBonus", Combat_EchoBonus);

            XmlElement hu = root["Hurt"];
            Hurt_ThornsPerLvlBase = F(hu, "ThornsPerLvlBase", Hurt_ThornsPerLvlBase);
            Hurt_ThornsPerLvlStep = F(hu, "ThornsPerLvlStep", Hurt_ThornsPerLvlStep);

            Log.Out("[XinEnch] 配置已载入：Enabled=" + Enabled + " 附魔台=" + EnableTable
                + " 掉落=" + EnableDrops + " 效果=" + EnableEffects);
        }
        catch (Exception e)
        {
            Log.Error("[XinEnch] 配置读取失败，回退默认值：" + e.Message);
        }
    }
}

// ───────────────────────── 命中计数类附魔（连击/蓄力/突袭/回响）─────────────────────────
public static class XinEnchCombat
{
    private static Dictionary<int, float> lastHit = new Dictionary<int, float>(128);
    private static Dictionary<int, int> comboN = new Dictionary<int, int>(128);

    /// 返回额外伤害倍率（0 表示无加成）。状态按目标 entityId 记录，超量即清空防泄漏。
    public static float OnHitBonus(EntityAlive _tgt, List<XinEnchEntry> _list)
    {
        float bonus = 0f;
        int tid = _tgt.entityId;
        float now = Time.time;
        float prev;
        bool hasPrev = lastHit.TryGetValue(tid, out prev);
        float gap = hasPrev ? (now - prev) : 999f;   // 999=从未命中过的哨兵
        lastHit[tid] = now;

        int cn;
        if (!comboN.TryGetValue(tid, out cn)) cn = 0;
        cn = (hasPrev && gap < XinEnchCfg.Combat_ComboWindow) ? cn + 1 : 1;
        comboN[tid] = cn;

        for (int i = 0; i < _list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(_list[i].Id);
            if (d == null || d.Channel != "命") continue;
            int lvl = _list[i].Lvl;
            if (d.Key == "combo" && cn >= XinEnchCfg.Combat_ComboMinHits)
                bonus += XinEnchCfg.Combat_ComboBonusPerLvl * lvl * (cn - XinEnchCfg.Combat_ComboMinHits + 1);
            else if (d.Key == "charge" && gap >= XinEnchCfg.Combat_ChargeGap)
                bonus += XinEnchCfg.Combat_ChargeBonusPerLvl * lvl;
            else if (d.Key == "backstrike" && gap >= XinEnchCfg.Combat_BackstrikeGap)
                bonus += XinEnchCfg.Combat_BackstrikeBonusPerLvl * lvl;
            else if (d.Key == "echo" && UnityEngine.Random.value < (XinEnchCfg.Combat_EchoChancePerLvl * lvl))
                bonus += XinEnchCfg.Combat_EchoBonus;
        }
        if (comboN.Count > 512) comboN.Clear();
        if (lastHit.Count > 512) lastHit.Clear();
        return bonus;
    }
}

// ───────────────────────── 初始化 ─────────────────────────
public class XinEnchInit : IModApi
{
    public const string Version = "1.1.0";

    public void InitMod(Mod _modInstance)
    {
        XinEnchTable.EnsureInit();
        // 数值与全局开关统一从 Config\xinEnchantConfig.xml 读入（红线要求）
        XinEnchCfg.Load();
        Log.Out("[XinEnch] 版本 " + Version + " 已加载：附魔 " + XinEnchTable.All.Length + " 种，"
                + "数据落点 Metadata[\"" + XinEnchStore.Key + "\"]");

        Harmony harmony = new Harmony("XinyuXin.EnchantBooks");
        patched = 0; failed = 0;

        // 手动逐个挂载：Block.OnBlockActivated / ItemActionAttack.Hit 都有重载，
        // PatchAll 的自动解析会抛 Ambiguous match 并中断后续全部注册，故按参数个数精确取。
        Hook(harmony, typeof(Inventory), "setHeldItemByIndex", 2, false, typeof(Patch_SetHeldItem), "换持挂摘附魔");
        Hook(harmony, typeof(ItemActionAttack), "Hit", 22, true, typeof(Patch_Hit), "命中改伤/元素分发");
        Hook(harmony, typeof(EntityPlayer), "DamageEntity", 4, false, typeof(Patch_PlayerHurt), "玩家受击");
        Hook(harmony, typeof(EntityPlayerLocal), "DamageEntity", 4, false, typeof(Patch_PlayerHurt), "玩家受击(本地override)");
        Hook(harmony, typeof(XUiC_ItemInfoWindow), "GetBindingValueInternal", 2, false, typeof(Patch_ItemInfo), "物品信息窗附魔行");
        Hook(harmony, typeof(Block), "OnBlockActivated", 5, false, typeof(Patch_EnchantTable), "附魔台交互");

        // 击杀用原生事件，零 Harmony
        try
        {
            ModEvents.EntityKilled.RegisterHandler(OnEntityKilled);
            Log.Out("[XinEnch] 已注册原生事件：ModEvents.EntityKilled");
        }
        catch (Exception e)
        {
            Log.Error("[XinEnch] 击杀事件注册失败：" + e.Message);
        }

        Log.Out("[XinEnch] 挂载完成：成功 " + patched + " / 失败 " + failed);
    }

    private static int patched;
    private static int failed;

    /// 按「方法名 + 参数个数 + 是否静态」精确取方法，绕开 Harmony 的重载歧义报错
    private static MethodInfo FindMethod(Type _t, string _name, int _argc, bool _requireStatic)
    {
        MethodInfo[] ms = _t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
        for (int i = 0; i < ms.Length; i++)
        {
            MethodInfo m = ms[i];
            if (m.Name != _name) continue;
            if (m.GetParameters().Length != _argc) continue;
            if (m.IsStatic != _requireStatic) continue;
            return m;
        }
        return null;
    }

    /// 单点挂载：任何一个挂点失败都不影响其余挂点（PatchAll 会一抛全挂）
    private static void Hook(Harmony _h, Type _owner, string _name, int _argc, bool _requireStatic,
                             Type _patchClass, string _label)
    {
        try
        {
            MethodInfo target = FindMethod(_owner, _name, _argc, _requireStatic);
            if (target == null)
            {
                failed++;
                Log.Error("[XinEnch] 挂点未找到：" + _label + " -> " + _owner.Name + "." + _name + "(" + _argc + " 参)");
                return;
            }
            MethodInfo pf = AccessTools.Method(_patchClass, "Prefix");
            MethodInfo sf = AccessTools.Method(_patchClass, "Postfix");
            _h.Patch(target,
                pf == null ? null : new HarmonyMethod(pf),
                sf == null ? null : new HarmonyMethod(sf));
            patched++;
            Log.Out("[XinEnch] 已挂载：" + _label + " -> " + _owner.Name + "." + _name);
        }
        catch (Exception e)
        {
            failed++;
            Log.Error("[XinEnch] 挂载失败：" + _label + " :: " + e.Message);
        }
    }

    private static void OnEntityKilled(ref ModEvents.SEntityKilledData _data)
    {
        if (!XinEnchCfg.EnableEffects) return;   // 全局停用
        Entity killed = _data.KilledEntitiy;
        Entity killer = _data.KillingEntity;
        if (killer == null) return;
        EntityAlive ka = killer as EntityAlive;
        if (ka == null || ka.isEntityRemote) return;

        ItemValue w = ka.inventory != null ? ka.inventory.holdingItemItemValue : null;
        if (w == null) return;
        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(w, out list)) return;

        // [杀] 类：处刑者之息 / 猛攻已由 buff 侧处理，这里做日志与能量回收
        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null || d.Channel != "杀") continue;
            if (d.Key == "executioner")
            {
                ka.AddStamina(80f);
                Log.Out("[XinEnch] 处刑者之息：击杀回满耐力");
            }
            else if (d.Key == "mending")
            {
                float repair = 20f * list[i].Lvl;
                w.UseTimes = Math.Max(0f, w.UseTimes - repair);
                Log.Out("[XinEnch] 修补：武器耐久恢复 " + repair);
            }
            else if (d.Key == "soulharvest")
            {
                int heal = 10 * list[i].Lvl;
                ka.AddHealth(heal);
                Log.Out("[XinEnch] 灵魂收割：回复生命 " + heal);
            }
            else if (d.Key == "onslaught")
            {
                ka.Buffs.AddBuff("xin_ench_onslaught_" + list[i].Lvl);
                Log.Out("[XinEnch] 猛攻：击杀后攻速提升（" + list[i].Lvl + " 级）");
            }
        }
    }
}

// ───────────────────────── Harmony 补丁 ─────────────────────────

/// 1. 换持：挂摘附魔被动（Inventory.entity 是持有者）
public class Patch_SetHeldItem
{
    [HarmonyPostfix]
    public static void Postfix(Inventory __instance)
    {
        if (__instance == null || __instance.entity == null) return;
        ItemValue held = __instance.holdingItemItemValue;
        // 未附魔武器：HasMetadata 为 false，一次字典查找即返回（零分配）
        if (held == null || !held.HasMetadata(XinEnchStore.Key)) return;
        XinEnchBuffSync.Sync(__instance.entity, held);
    }
}

/// 2. 命中：改伤害 + 元素/控制/汲血分发
/// 注：ItemActionAttack.Hit 返回 void，Postfix 拿不到伤害值 ⇒ 全部逻辑放 Prefix。
/// 不声明 EnumAttackMode 参数（该类型在当前引用集下解析不到，且 Simulate 分支不需要过滤）。
public class Patch_Hit
{
    [HarmonyPrefix]
    public static void Prefix(WorldRayHitInfo hitInfo, int _attackerEntityId, ref float _entityDamage,
                              ItemValue damagingItemValue)
    {
        if (!XinEnchCfg.EnableEffects) return;   // 全局停用
        if (hitInfo == null || damagingItemValue == null) return;
        if (!damagingItemValue.HasMetadata(XinEnchStore.Key)) return;

        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(damagingItemValue, out list)) return;

        EntityAlive tgt = ItemActionAttack.GetEntityFromHit(hitInfo) as EntityAlive;
        Entity attackerEntity = GameManager.Instance != null
            ? GameManager.Instance.World.GetEntity(_attackerEntityId) : null;
        EntityAlive atk = attackerEntity as EntityAlive;

        float mult = 1f;

        // 连击 / 蓄力 / 突袭 / 回响
        if (tgt != null) mult += XinEnchCombat.OnHitBonus(tgt, list);

        // 处刑：目标生命低于 25% 时额外加伤
        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null) continue;
            if (d.Key == "execute" && tgt != null && tgt.Health > 0 && tgt.GetMaxHealth() > 0)
            {
                if (tgt.Health / tgt.GetMaxHealth() < XinEnchCfg.Hit_ExecuteThreshold)
                    mult += XinEnchCfg.Hit_ExecuteBonusPerLvl * list[i].Lvl;
            }
        }
        if (mult > 1f) _entityDamage *= mult;

        // [命] 类：元素 DoT / 控制 / 汲血（目标存在且不等于自己）
        if (atk != null && tgt != null && tgt != atk)
            XinEnchHitLogic.ApplyOnHit(atk, tgt, damagingItemValue, _entityDamage);
    }
}

/// 3. 受击：[受] 类（荆棘 / 寒霜之刺 / 回弹）
public class Patch_PlayerHurt
{
    [HarmonyPrefix]
    public static void Prefix(EntityPlayer __instance, DamageSource _damageSource, ref int _strength)
    {
        if (!XinEnchCfg.EnableEffects) return;   // 全局停用
        if (__instance == null || _damageSource == null) return;
        ItemValue w = __instance.inventory != null ? __instance.inventory.holdingItemItemValue : null;
        if (w == null || !w.HasMetadata(XinEnchStore.Key)) return;

        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(w, out list)) return;

        EntityAlive attacker = null;
        Entity a = GameManager.Instance.World.GetEntity(_damageSource.getEntityId());
        attacker = a as EntityAlive;

        for (int i = 0; i < list.Count; i++)
        {
            XinEnchDef d = XinEnchTable.Get(list[i].Id);
            if (d == null || d.Channel != "受") continue;
            int lvl = list[i].Lvl;
            if (d.Key == "thorns")
            {
                // 反弹固定值 4/6/8
                int reflect = (int)(XinEnchCfg.Hurt_ThornsPerLvlBase + (lvl - 1) * XinEnchCfg.Hurt_ThornsPerLvlStep);
                if (attacker != null && attacker != __instance)
                {
                    DamageSource src = new DamageSource(EnumDamageSource.External, EnumDamageTypes.Bashing);
                    attacker.DamageEntity(src, reflect, false, 1f);
                }
            }
            else if (d.Key == "frostspike" && attacker != null)
            {
                attacker.Buffs.AddBuff("xin_debuff_frost_" + lvl, __instance.entityId);
            }
            else if (d.Key == "rebound" && attacker != null)
            {
                attacker.Buffs.AddBuff("xin_debuff_stun", __instance.entityId);
            }
        }
    }
}

/// 4. tooltip：背包/物品信息窗追加附魔行（GetItemValueActionInfo 无调用点，改挂这里）
public class Patch_ItemInfo
{
    [HarmonyPostfix]
    public static void Postfix(XUiC_ItemInfoWindow __instance, ref string value, string bindingName)
    {
        if (bindingName == null) return;
        if (bindingName != "itemdescription" && bindingName != "itemname") return;
        if (__instance == null || __instance.itemStack == null) return;

        ItemValue iv = __instance.itemStack.itemValue;
        if (iv == null || !iv.HasMetadata(XinEnchStore.Key)) return;

        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(iv, out list)) return;

        System.Text.StringBuilder sb = new System.Text.StringBuilder(128);
        sb.Append(value);
        if (bindingName == "itemname")
        {
            for (int i = 0; i < list.Count; i++)
            {
                XinEnchDef d = XinEnchTable.Get(list[i].Id);
                if (d == null) continue;
                sb.Append(" §").Append(d.Rarity).Append("·").Append(d.Key).Append(" ")
                  .Append(XinEnchStore.Rarity2Roman(list[i].Lvl));
            }
        }
        else
        {
            sb.Append("\n附魔（").Append(list.Count).Append("）：");
            for (int i = 0; i < list.Count; i++)
            {
                XinEnchDef d = XinEnchTable.Get(list[i].Id);
                if (d == null) continue;
                sb.Append("\n· ").Append(d.Key).Append(" ")
                  .Append(XinEnchStore.Rarity2Roman(list[i].Lvl))
                  .Append(" [").Append(d.Rarity).Append("]");
            }
        }
        value = sb.ToString();
    }
}

/// 5. 附魔台交互（MVP：手持附魔书右键 = 给背包里第一把近战武器附魔）
public class Patch_EnchantTable
{
    [HarmonyPostfix]
    public static void Postfix(WorldBase __0, int __1, Vector3i __2, BlockValue __3, EntityPlayerLocal __4, ref bool __result)
    {
        if (!XinEnchCfg.EnableTable) { __result = false; return; }   // 全局停用附魔台
        if (__result) return;
        if (__3.Block == null) return;
        if (__3.Block.GetBlockName() != "xinEnchantTable") return;
        EntityPlayerLocal player = __4;
        if (player == null) return;

        ItemValue heldBook = player.inventory.holdingItemItemValue;
        if (heldBook == null || heldBook.ItemClass == null) return;
        if (!heldBook.ItemClass.Name.StartsWith("xinBook_Ench_")) return;

        // 解析书 → 附魔 ID + 等级
        XinEnchDef def = null;
        int bookLvl = 0;
        if (!ResolveBook(heldBook.ItemClass.Name, out def, out bookLvl))
        {
            Log.Out("[XinEnch] 无法识别的附魔书：" + heldBook.ItemClass.Name);
            return;
        }

        // 找背包内第一把近战武器
        ItemValue weapon = null;
        for (int i = 0; i < player.inventory.slots.Length; i++)
        {
            ItemValue sv = player.inventory.slots[i].itemValue;
            if (sv == null || sv.ItemClass == null) continue;
            if (!XinEnchUtil.IsMelee(sv)) continue;
            weapon = sv;
            break;
        }
        if (weapon == null)
        {
            GameManager.ShowTooltip(player, "需要背包里有一把近战武器", false, false, 0f);
            return;
        }

        List<XinEnchEntry> list;
        if (!XinEnchStore.TryGet(weapon, out list)) list = new List<XinEnchEntry>();

        bool isUpgrade;
        string err = XinEnchStore.CanApply(list, def, out isUpgrade);
        if (err != null)
        {
            GameManager.ShowTooltip(player, err, false, false, 0f);
            Log.Out("[XinEnch] 拒绝附魔：" + err);
            return;
        }

        if (isUpgrade)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == def.Id) list[i].Lvl = list[i].Lvl + 1;
        }
        else
        {
            if (list.Count >= XinEnchCfg.Hit_MaxEnchantPerWeapon) return;   // 安全上限（可配，默认 200 等同无上限）
            list.Add(new XinEnchEntry(def.Id, bookLvl));
        }
        XinEnchStore.Save(weapon, list);
        player.inventory.DecHoldingItem(1);      // 消耗附魔书

        GameManager.ShowTooltip(player,
            (isUpgrade ? "附魔升级：" : "附魔成功：") + def.Key + " " + XinEnchStore.Rarity2Roman(
                isUpgrade ? XinEnchStore.GetLvl(list, def.Id) : bookLvl), false, false, 0f);
        Log.Out("[XinEnch] 已生效：" + weapon.ItemClass.Name + " -> " + def.Key
                + " 等级 " + XinEnchStore.GetLvl(list, def.Id) + "（本会话首次交互）");

        // 立即刷新被动 buff
        XinEnchBuffSync.Sync(player, weapon);
    }

    private static bool ResolveBook(string itemName, out XinEnchDef def, out int lvl)
    {
        def = null; lvl = 0;
        if (!itemName.StartsWith("xinBook_Ench_")) return false;
        string rest = itemName.Substring("xinBook_Ench_".Length);
        int us = rest.LastIndexOf('_');
        if (us <= 0) return false;
        string key = rest.Substring(0, us);
        string roman = rest.Substring(us + 1);
        def = XinEnchTable.GetByKey(key);
        if (def == null) return false;
        string[] r = { "I", "II", "III", "IV", "V" };
        for (int i = 0; i < r.Length; i++)
            if (roman == r[i]) { lvl = i + 1; return true; }
        return false;
    }
}
