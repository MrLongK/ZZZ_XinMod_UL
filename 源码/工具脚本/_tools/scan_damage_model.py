# -*- coding: utf-8 -*-
"""建模：扫描弹药伤害 + 枪的 Magazine_items + 枪自带基伤（以 XmlCache 最终数据为准）

输出：每个口径的基准弹伤害、每把枪的默认弹与自带基伤、无法识别的枪/弹清单。
"""
import sys, xml.etree.ElementTree as ET, json
sys.stdout.reconfigure(encoding="utf-8")

ITEMS = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"

def props(it):
    d = {}
    for c in it:
        if c.tag == "property":
            d[c.get("name")] = c.get("value")
    return d

def eff_damage(it):
    """返回该物品自身写的 EntityDamage 列表 [(op,value,tags)]"""
    out = []
    for pe in it.iter("passive_effect"):
        if pe.get("name") == "EntityDamage" and pe.get("operation") in ("base_set", "base_add", "base_subtract"):
            out.append((pe.get("operation"), pe.get("value"), pe.get("tags") or ""))
    return out

r = ET.parse(ITEMS).getroot()
items = {}
for it in r.iter("item"):
    n = it.get("name")
    if n:
        items[n] = it

# 1) 所有弹药
ammos = {n: it for n, it in items.items() if n.startswith("ammo")}
print("弹药总数:", len(ammos))
unwritten = []
for n, it in ammos.items():
    d = eff_damage(it)
    if not d:
        unwritten.append(n)
print("自身未写 EntityDamage 的弹药（靠 Extends 继承）:", len(unwritten))
print("  样例:", unwritten[:12])

# 2) 基准弹：各口径普通弹
BASE = {
    "9mm": "ammo9mmBulletBall", "762": "ammo762mmBulletBall", "10mm": "ulmAmmo10mmRoundST",
    "44": "ammo44MagnumBulletBall", "556": "ulmAmmo556mmRoundST", "792": "ulmAmmo792mmRoundST",
    "12ga": "ammoShotgunShell", "50cal": "ulmAmmo50CalRoundST",
    "arrow": "ammoArrowStone", "bolt": "ammoCrossbowBoltStone", "turret": "ammoJunkTurretRegular",
}
print("\n== 基准弹实测伤害 ==")
base_dmg = {}
for k, v in BASE.items():
    it = items.get(v)
    if it is None:
        print("  %-6s %-28s 缺失" % (k, v)); continue
    d = eff_damage(it)
    base_dmg[k] = float(d[0][1]) if d else 0.0
    print("  %-6s %-28s dmg=%s  op=%s" % (k, v, d[0][1] if d else None, d[0][0] if d else None))

# 3) 枪：Magazine_items 第一颗 + 自带基伤
print("\n== 枪械统计 ==")
guns, no_mag, no_base = [], [], []
for n, it in items.items():
    if not n.startswith("gun") and not n.startswith("ulmGun"):
        continue
    p = props(it)
    tags = p.get("Tags") or ""
    if "gun" not in tags.split(","):
        continue
    mag = None
    for pe in it.iter("property"):
        if pe.get("name") == "Magazine_items":
            mag = pe.get("value")
            break
    base = [x for x in eff_damage(it) if not x[2]]
    guns.append((n, mag, base))
    if not mag: no_mag.append(n)
    if not base: no_base.append(n)
print("枪总数:", len(guns), "| 无 Magazine_items:", len(no_mag), "| 无自带基伤:", len(no_base))
print("\n样例（前 8 把）：")
for g in guns[:8]:
    print("  %-30s mag=%-40s base=%s" % (g[0], (g[1] or "-")[:40], g[2]))
print("\n无 Magazine_items 样例:", no_mag[:10])
