# -*- coding: utf-8 -*-
"""弹药伤害建模（含 Extends 继承链解析）

解析规则（对应引擎 ItemClassesFromXml 继承 + MinEffectGroup 遍历）：
  · 子物品继承父物品的 property 与 effect_group；子自己写的 effect_group 追加在父之后
  · 同 name 的 passive_effect 按 XML 顺序依次应用：base_set 覆盖、base_add 累加、perc_add 累乘
本脚本只算「无 tags 限定」的 EntityDamage 基线（perk 类 tags 效果需要玩家等级，不计入）
"""
import sys, xml.etree.ElementTree as ET, collections
sys.stdout.reconfigure(encoding="utf-8")

XCACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
SELF = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"

root = ET.parse(XCACHE).getroot()
defs = {}
for it in root.iter("item"):
    n = it.get("name")
    if n:
        defs[n] = it

def prop(it, name):
    for c in it:
        if c.tag == "property" and c.get("name") == name:
            return c.get("value")
    return None

def own_effects(it):
    """该节点自身写的 (op,value,tags) EntityDamage 序列"""
    return [(pe.get("operation"), pe.get("value"), (pe.get("tags") or ""))
            for pe in it.iter("passive_effect") if pe.get("name") == "EntityDamage"]

cache = {}
def chain(name, depth=0):
    """返回从根父到自身的 EntityDamage 序列（父在前）"""
    if name in cache:
        return cache[name]
    it = defs.get(name)
    if it is None or depth > 12:
        cache[name] = []
        return []
    parent = prop(it, "Extends")
    seq = []
    if parent:
        p = parent.split(",")[0].strip()
        seq = list(chain(p, depth + 1))
    seq += own_effects(it)
    cache[name] = seq
    return seq

def base_of(name):
    """无 tags 的 EntityDamage 基线（模拟 ModValue）"""
    b, p = 0.0, 1.0
    for op, val, tags in chain(name):
        if tags:
            continue
        try:
            v = float(val.split(",")[0])
        except Exception:
            continue
        if op == "base_set":
            b = v
        elif op == "base_add":
            b += v
        elif op == "base_subtract":
            b -= v
        elif op == "perc_set":
            p = v
        elif op == "perc_add":
            p += v
        elif op == "perc_subtract":
            p -= v
    return b * p

ammos = sorted(n for n in defs if n.startswith("ammo"))
print("弹药总数:", len(ammos))
counts = collections.Counter()
for n in ammos:
    own = own_effects(defs[n])
    if not own:
        counts["继承(自身未写)"] += 1
    elif all(o[0] in ("base_set",) for o in own):
        counts["自写 base_set"] += 1
    else:
        counts["自写 其它"] += 1
print("分类:", dict(counts))

print("\n== 代表弹实测基线 ==")
for n in ["ammo9mmBulletBall", "ammo9mmBulletHP", "ammo9mmBulletAP", "ammo762mmBulletBall",
          "ammoShotgunShell", "ammoShotgunSlug", "ammoArrowStone", "ammoCrossbowBoltStone",
          "ammoJunkTurretRegular", "ulmAmmo10mmRoundST", "ulmAmmo50CalRoundST",
          "ammoXin9mmSkullpiercer", "ammoXin762Tungsten"]:
    if n in defs:
        print("  %-30s base=%-8s Extends=%-26s own=%s" % (n, round(base_of(n), 2),
              prop(defs[n], "Extends"), own_effects(defs[n])))

# 弹药来源：是否在本模组里定义
try:
    mine = ET.parse(SELF).getroot()
    mynames = set(it.get("name") for it in mine.iter("item") if it.get("name"))
except Exception:
    mynames = set()
print("\n本模组定义的弹药:", len([n for n in ammos if n in mynames]))
eft = [n for n in ammos if n.upper().startswith(("AMMOLBD", "LBD")) or "eft" in n.lower()]
print("疑似 EFT/第三方前缀弹药:", len(eft), eft[:6])
