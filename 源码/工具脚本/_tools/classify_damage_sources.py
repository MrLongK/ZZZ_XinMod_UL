# -*- coding: utf-8 -*-
"""现状分类统计：哪些弹还在「自己提供绝对伤害」，哪些枪缺基线（区分 EFT）

数据源优先级：XmlCache items.xml（游戏实际加载的最终数据）> Data/Config（原版基准）
"""
import sys, xml.etree.ElementTree as ET, collections
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
VAN = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
MINE = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"

xc = {it.get("name"): it for it in ET.parse(XC).getroot().iter("item") if it.get("name")}
van = {it.get("name"): it for it in ET.parse(VAN).getroot().iter("item") if it.get("name")}
mine = {it.get("name"): it for it in ET.parse(MINE).getroot().iter("item") if it.get("name")}

def prop(it, n):
    for c in it:
        if c.tag == "property" and c.get("name") == n:
            return c.get("value")
    return None

def dmg_sets(it):
    return [(pe.get("operation"), pe.get("value"), (pe.get("tags") or ""))
            for pe in it.iter("passive_effect") if pe.get("name") == "EntityDamage"]

def is_eft(n):
    nl = n.lower()
    return nl.startswith("ammoeft") or nl.startswith("lbd") or "eft" in nl

# ---------- 1) 弹药分类 ----------
cats = collections.Counter()
provide_abs, only_perc, no_dmg = [], [], []
for n in sorted(xc):
    if not n.startswith("ammo") and not n.startswith("ulmAmmo"):
        continue
    if "Projectile" in n:            # 僵尸/载具发射物，不参与
        continue
    eff = dmg_sets(xc[n])
    if is_eft(n):
        cats["EFT 弹（不碰）"] += 1
        continue
    if any(op in ("base_set", "base_add", "base_subtract") for op, _, _ in eff):
        provide_abs.append(n); cats["自己给绝对伤害"] += 1
    elif eff:
        only_perc.append(n); cats["已只给倍率"] += 1
    else:
        no_dmg.append(n); cats["无伤害条目(靠枪)"] += 1
print("== 弹药分类 ==", dict(cats))
print("\n自己给绝对伤害的弹（本轮迁移对象）:", len(provide_abs))
for n in provide_abs:
    print("  %-32s Extends=%-26s dmg=%s" % (n, prop(xc[n], "Extends"), dmg_sets(xc[n])))

# ---------- 2) 枪分类 ----------
gun_cats = collections.Counter()
no_base_guns = []
for n in sorted(xc):
    if not (n.startswith("gun") or n.startswith("ulmGun")):
        continue
    p = xc[n]
    tags = (prop(p, "Tags") or "")
    if "gun" not in tags.split(","):
        continue
    if is_eft(n):
        gun_cats["EFT 枪（不碰）"] += 1
        continue
    base = [x for x in dmg_sets(p) if not x[2]]
    if base:
        gun_cats["已有基线"] += 1
    else:
        gun_cats["缺基线"] += 1
        no_base_guns.append(n)
print("\n== 枪分类 ==", dict(gun_cats))
print("缺基线的非 EFT 枪：", no_base_guns)
