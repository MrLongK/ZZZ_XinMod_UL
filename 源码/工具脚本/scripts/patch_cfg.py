#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 EnchantBooks.cs 接上 XinEnchCfg（XML 配置 + 全局开关）并消除热路径分配"""
import io, re, sys

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Source\附魔书\EnchantBooks.cs"
s = io.open(P, encoding="utf-8").read()
changed = []

def sub(old, new, label, count=1):
    global s
    if old not in s:
        print("!! 未匹配：", label); return False
    s = s.replace(old, new, count)
    print("OK", label); changed.append(label); return True

# ── 1) using
if "using System.Xml;" not in s:
    s = s.replace("using UnityEngine;", "using UnityEngine;\nusing System.IO;\nusing System.Xml;", 1)
    print("OK using 补充"); changed.append("using")

# ── 2) 插入 XinEnchCfg 配置类
CFG = '''// ───────────────────────── 运行期配置（Config\\xinEnchantConfig.xml）─────────────────────────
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

'''
anchor = "// ───────────────────────── 命中计数类附魔（连击/蓄力/突袭/回响）"
if "class XinEnchCfg" not in s:
    s = s.replace(anchor, CFG + anchor, 1)
    print("OK 插入 XinEnchCfg"); changed.append("XinEnchCfg")

# ── 3) TryGet 零分配缓存
sub('''        list = new List<XinEnchEntry>(8);
        string[] parts = raw.Split(',');''',
'''        if (cacheList != null && cacheIv == _iv && cacheRaw == raw)
        {
            list = cacheList;   // 同一把武器、metadata 未变 → 复用，攻击路径零分配
            return true;
        }

        list = new List<XinEnchEntry>(8);
        string[] parts = raw.Split(',');''', "TryGet 缓存命中分支")

sub('''        return list.Count > 0;
    }

    public static int GetLvl''',
'''        if (list.Count > 0)
        {
            cacheIv = _iv;
            cacheRaw = raw;
            cacheList = list;
        }
        return list.Count > 0;
    }

    public static int GetLvl''', "TryGet 缓存回写")

sub('''public static class XinEnchStore
{
    public const string Key = "xinEnch";''',
'''public static class XinEnchStore
{
    public const string Key = "xinEnch";

    // 命中路径每次攻击都会调 TryGet，绝不能在稳态下反复 new List / Split
    private static ItemValue cacheIv;
    private static string cacheRaw;
    private static List<XinEnchEntry> cacheList;''', "缓存字段声明")

# ── 4) 数值外置（命中侧）
sub('                if (idx < 35)   // 元素基础触发率 35%',
    '                if (idx < (int)(XinEnchCfg.Hit_DotChance * 100f))', "DoT 概率")
sub('                if (idx < (10 + 6 * lvl))',
    '                if (idx < (int)((XinEnchCfg.Hit_DazeChanceBase + XinEnchCfg.Hit_DazeChancePerLvl * lvl) * 100f))', "daze 概率")
sub('                int heal = (int)(_damage * (lvl == 1 ? 0.05f : 0.08f));',
    '                int heal = (int)(_damage * (lvl == 1 ? XinEnchCfg.Steal_Lifesteal1 : XinEnchCfg.Steal_Lifesteal2));', "吸血比例")
sub('                int st = (int)(_damage * (lvl == 1 ? 0.08f : 0.15f));',
    '                int st = (int)(_damage * (lvl == 1 ? XinEnchCfg.Steal_Manasteal1 : XinEnchCfg.Steal_Manasteal2));', "吸耐力比例")
sub('                if (idx < 20) _target.Buffs.AddBuff("buffInjuryStunned01", _attacker.entityId);',
    '                if (idx < (int)(XinEnchCfg.Hit_DisarmChance * 100f)) _target.Buffs.AddBuff("buffInjuryStunned01", _attacker.entityId);', "缴械概率")

# ── 5) 数值外置（连击/蓄力/突袭/回响）
sub('''            if (d.Key == "combo" && cn >= 3) bonus += 0.05f * lvl * (cn - 2);
            else if (d.Key == "charge" && gap >= 2f) bonus += 0.15f * lvl;
            else if (d.Key == "backstrike" && gap >= 5f) bonus += 0.20f * lvl;
            else if (d.Key == "echo" && UnityEngine.Random.value < (0.15f * lvl)) bonus += 0.5f;''',
'''            if (d.Key == "combo" && cn >= XinEnchCfg.Combat_ComboMinHits)
                bonus += XinEnchCfg.Combat_ComboBonusPerLvl * lvl * (cn - XinEnchCfg.Combat_ComboMinHits + 1);
            else if (d.Key == "charge" && gap >= XinEnchCfg.Combat_ChargeGap)
                bonus += XinEnchCfg.Combat_ChargeBonusPerLvl * lvl;
            else if (d.Key == "backstrike" && gap >= XinEnchCfg.Combat_BackstrikeGap)
                bonus += XinEnchCfg.Combat_BackstrikeBonusPerLvl * lvl;
            else if (d.Key == "echo" && UnityEngine.Random.value < (XinEnchCfg.Combat_EchoChancePerLvl * lvl))
                bonus += XinEnchCfg.Combat_EchoBonus;''', "连击类数值")

sub('        float gap = hasPrev ? (now - prev) : 999f;',
    '        float gap = hasPrev ? (now - prev) : 999f;   // 999=从未命中过的哨兵', "gap 注释")
sub('        cn = (hasPrev && gap < 3f) ? cn + 1 : 1;',
    '        cn = (hasPrev && gap < XinEnchCfg.Combat_ComboWindow) ? cn + 1 : 1;', "连击窗口")

# ── 6) 处刑 / 反伤 / 上限
sub('''                if (tgt.Health / tgt.GetMaxHealth() < 0.25f)
                    mult += 0.30f * list[i].Lvl;''',
'''                if (tgt.Health / tgt.GetMaxHealth() < XinEnchCfg.Hit_ExecuteThreshold)
                    mult += XinEnchCfg.Hit_ExecuteBonusPerLvl * list[i].Lvl;''', "处刑阈值与加成")
sub('                int reflect = 4 + (lvl - 1) * 2;',
    '                int reflect = (int)(XinEnchCfg.Hurt_ThornsPerLvlBase + (lvl - 1) * XinEnchCfg.Hurt_ThornsPerLvlStep);', "荆棘反伤")
sub('            if (list.Count >= 200) return;   // 安全上限',
    '            if (list.Count >= XinEnchCfg.Hit_MaxEnchantPerWeapon) return;   // 安全上限（可配，默认 200 等同无上限）', "附魔数量上限")

# ── 7) 全局开关拦截
def insert_in_method(class_marker, method_regex, code, label):
    global s
    i = s.index(class_marker)
    m = re.search(method_regex, s[i:], re.M)
    if not m:
        print("!! 未找到方法：", label); return False
    pos = i + m.end()
    s = s[:pos] + "\n" + code + s[pos:]
    print("OK", label); changed.append(label); return True

insert_in_method("public class Patch_Hit", r'public static void Prefix\([\s\S]*?\)\n    \{',
    "        if (!XinEnchCfg.EnableEffects) return;   // 全局停用", "Patch_Hit 开关")
insert_in_method("public class Patch_PlayerHurt", r'public static void Prefix\([\s\S]*?\)\n    \{',
    "        if (!XinEnchCfg.EnableEffects) return;   // 全局停用", "Patch_PlayerHurt 开关")
insert_in_method("public static class XinEnchBuffSync", r'public static void Sync\([\s\S]*?\)\n    \{',
    "        if (!XinEnchCfg.EnableEffects) { RemoveAll(_ea); return; }   // 全局停用时摘掉常驻 buff", "Sync 开关")
insert_in_method("private static void OnEntityKilled", r'private static void OnEntityKilled\([\s\S]*?\)\n    \{',
    "        if (!XinEnchCfg.EnableEffects) return;   // 全局停用", "击杀开关")

# 附魔台：__result 要能改，必须 ref
sub('Vector3i __2, BlockValue __3, EntityPlayerLocal __4, bool __result)',
    'Vector3i __2, BlockValue __3, EntityPlayerLocal __4, ref bool __result)', "附魔台 __result 改 ref")
sub('''    public static void Postfix(WorldBase __0, int __1, Vector3i __2, BlockValue __3, EntityPlayerLocal __4, ref bool __result)
    {
        if (__result) return;''',
'''    public static void Postfix(WorldBase __0, int __1, Vector3i __2, BlockValue __3, EntityPlayerLocal __4, ref bool __result)
    {
        if (!XinEnchCfg.EnableTable) { __result = false; return; }   // 全局停用附魔台
        if (__result) return;''', "附魔台开关")

# ── 8) InitMod 载入配置
sub('        Log.Out("[XinEnch] 版本 1.0.0 已加载：附魔 47 种，数据落点 Metadata[\\"xinEnch\\"]");',
    '        XinEnchCfg.Load();\n        Log.Out("[XinEnch] 版本 1.1.0 已加载：附魔 47 种，数值走 Config/xinEnchantConfig.xml");', "InitMod 载入配置 + 版本号")

io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("\n完成", len(changed), "项改动")
