# -*- coding: utf-8 -*-
"""离线验证：迁移后伤害 = 迁移前伤害（枪基线 + 弹原值）

对应引擎语义：
  迁移前 = G(枪基线) + E(弹 base_set)          ← ItemValue.GetValue 先弹后枪，base 相加
  迁移后 = B(枪基线，缺基线者补 D) × (1 + mult)  ← 弹只给 perc_add
"""
import sys, re, io, os, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

MINE = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"

# 迁移前基准（脚本 _tools/migrate_damage_apply.py 的 G/D 表）
G = {"9mm": 64.0, "762": 68.0, "10mm": 30.0, "44": 107.0, "556": 108.0,
     "792": 310.0, "12ga": 0.0, "50cal": 340.0, "arrow": 80.0, "bolt": 50.0}
D = {"12ga": 18.0, "9mm": 32.0}

def key(n):
    nl = n.lower()
    for k, pats in [("9mm", ("9mm",)), ("762", ("762", "7.62")), ("10mm", ("10mm",)),
                    ("44", ("44",)), ("556", ("556", "5.56")), ("792", ("792", "7.92")),
                    ("12ga", ("12gauge", "shotgun")), ("50cal", ("50cal",)),
                    ("arrow", ("arrow",)), ("bolt", ("bolt",))]:
        if any(p in nl for p in pats):
            return k
    return None

BAK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\items.xml.bak_20261108_183700_dmgun"
orig = {}
for it in ET.parse(BAK).getroot().iter("item"):
    n0 = it.get("name") or ""
    if n0.startswith("ammoXin"):
        for pe in it.iter("passive_effect"):
            if pe.get("name") == "EntityDamage" and pe.get("operation") == "base_set":
                orig[n0] = float(pe.get("value"))

r = ET.parse(MINE).getroot()
fails = []
rows = []
for it in r.iter("item"):
    n = it.get("name") or ""
    if not n.startswith("ammoXin"):
        continue
    k = key(n)
    for pe in it.iter("passive_effect"):
        if pe.get("name") != "EntityDamage":
            continue
        op, val = pe.get("operation"), pe.get("value")
        if op != "perc_add":
            rows.append((n, k, "仍为 " + op, None)); continue
        if k is None:
            rows.append((n, k, "无口径", None)); continue
        g = G.get(k, 0.0)
        base = g if g > 0 else D.get(k, 0.0)
        after = round(base * (1 + float(val)), 2)
        rows.append((n, k, "倍率 %s -> %s" % (val, after), after))

print("== 自研弹迁移后（代表枪上）==")
for n, k, msg, after in rows:
    print("  %-32s %-5s %s" % (n, k, msg))

# 一致性：迁移后应等于 G + E（E 由倍率反推）
print("\n== 一致性检查（迁移后 == 迁移前，容差 0.15）==")
bad = 0
for n, k, msg, after in rows:
    if after is None:
        continue
    g = G.get(k, 0.0)
    base = g if g > 0 else D.get(k, 0.0)
    e = orig.get(n, 0.0)
    before = round(g + e, 2)
    if abs(after - before) > 0.15:
        bad += 1
        print("  [不一致] %-30s 前=%s 后=%s" % (n, before, after))
print("不一致条数:", bad, "| 3 颗炮塔弹按设计保留 base_set（炮塔不读弹药 effect_group）")

# 枪基线补丁检查
aps = [a.get("xpath") for a in r.findall("append")]
base_guns = [x for x in aps if "XinGunBaseDamage" in ET.tostring(next(a for a in r.findall("append")
             if a.get("xpath") == x)).decode("utf-8", "ignore")] if False else None
n_base = 0
for a in r.findall("append"):
    if "XinGunBaseDamage" in ET.tostring(a, encoding="unicode"):
        n_base += 1
print("\n补基线枪 append 段数:", n_base)
