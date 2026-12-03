# -*- coding: utf-8 -*-
"""枪-弹可用关系矩阵（沿 Extends 链解析 Magazine_items）

用途：修复前后对比。若矩阵完全相同，说明删除冗余注入条目不改变任何装配能力。
"""
import sys, json, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
r = ET.parse(XC).getroot()
defs = {}
for it in r.iter("item"):
    n = it.get("name")
    if n: defs[n] = it

def prop(n, key, depth=0):
    it = defs.get(n)
    if it is None or depth > 12: return None
    for c in it.iter("property"):
        if c.get("name") == key: return c.get("value")
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            return prop(c.get("value").split(",")[0].strip(), key, depth + 1)
    return None

GUNS = ["gunHandgunT0PipePistol", "gunHandgunT1Pistol", "gunHandgunT3SMG5",
        "gunHandgunT2Magnum44", "gunHandgunT3DesertVulture",
        "gunRifleT0PipeRifle", "gunRifleT1HuntingRifle", "gunRifleT2LeverActionRifle", "gunRifleT3SniperRifle",
        "gunMGT0PipeMachineGun", "gunMGT1AK47", "gunMGT2TacticalAR", "gunMGT3M60",
        "gunBowT0PrimitiveBow", "gunBowT1WoodenBow", "gunBowT3CompoundBow",
        "gunBowT1IronCrossbow", "gunBowT3CompoundCrossbow",
        "gunShotgunT0PipeShotgun", "gunShotgunT1DoubleBarrel", "gunShotgunT2PumpShotgun", "gunShotgunT3AutoShotgun"]

matrix = {}
for g in GUNS:
    v = prop(g, "Magazine_items") or ""
    names = [x.strip() for x in v.split(",") if x.strip()]
    matrix[g] = [n for n in names if n.startswith("ammoXin")]

out = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\artifacts\ammo_matrix.json"
json.dump(matrix, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("== 每把枪最终可装的部位弹（沿 Extends 链）==")
for g in GUNS:
    xs = matrix[g]
    print("  %-30s %s" % (g, ("、".join(xs) if xs else "（无）")))
print("\n枪数=%d | 含部位弹的枪=%d | 矩阵已存 -> %s"
      % (len(GUNS), sum(1 for v in matrix.values() if v), out))
