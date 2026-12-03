
# -*- coding: utf-8 -*-
import hashlib, xml.etree.ElementTree as ET, collections
CFG = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/"
UI, ITM, IM, LOC = CFG+"ui_display.xml", CFG+"items.xml", CFG+"item_modifiers.xml", CFG+"Localization.txt"
for f in (UI, ITM, IM, LOC):
    raw = open(f, "rb").read()
    print("%-22s md5 %s  %7d B" % (f.split("/")[-1], hashlib.md5(raw).hexdigest(), len(raw)))
    if f.endswith(".xml"): ET.parse(f)
print("ET.parse: 3 个 XML 全部通过")
print("并发复核: ui_display 期望 57e068a97028e5e8afc78b471d7fb62f | items.xml 期望 af121ad39eca02d2fccb1f3624b2aecc")

# 1) 显示块 → entry 表
tree = ET.parse(UI).getroot()
blocks = {}
for b in tree.iter("item_display_info"):
    dt = b.get("display_type")
    blocks.setdefault(dt, []).extend([e.get("name") for e in b.findall("display_entry")])

# 2) items.xml: DisplayType → display_value 名集合 / d 属性集合
it = ET.parse(ITM).getroot()
need = collections.defaultdict(set)
props = collections.defaultdict(set)
for item in it.iter("item"):
    dt = None
    for p in item.findall("property"):
        if p.get("name") == "DisplayType": dt = p.get("value")
    if not dt: continue
    for dv in item.iter("display_value"):
        if dv.get("name"): need[dt].add(dv.get("name"))
    for p in item.findall("property"):
        n = p.get("name")
        if n and n.startswith("d"): props[dt].add(n)

print("\n=== 弹药 13 类的 entry ↔ display_value 对照 ===")
for dt in sorted(k for k in need if k.startswith("xinAmmo")):
    ents = blocks.get(dt, [])
    rev = need[dt]
    print("%-20s entry=%s" % (dt, ents))
    print("%-20s 需要(display_value)=%s  → 完全一致: %s" % ("", sorted(rev), sorted(ents) == sorted(rev)))

print("\n=== 6 本新补书的 entry ↔ d 属性对照 ===")
im = ET.parse(IM).getroot()
for name in ["xinMod_Ench_GiantSlayer","xinMod_Ench_Durability","xinMod_Ench_NightWalker",
             "xinMod_Ench_Thorns","xinMod_Ench_FrostSpike","xinMod_Ench_Rebound","xinMod_Ench_Guard","xinMod_Ench_BloodDrinker"]:
    mod = [m for m in im.iter("item_modifier") if m.get("name") == name][0]
    dt = None; ds = {}
    for p in mod.findall("property"):
        if p.get("name") == "DisplayType": dt = p.get("value")
        n = p.get("name")
        if n and n.startswith("d"): ds[n] = p.get("value")
    ents = blocks.get(dt, [])
    ok = all(e.lstrip("#") in ds for e in ents) if ents else False
    print("%-26s DisplayType=%-12s entry=%-22s d属性=%s  匹配:%s" % (name, dt, ents, ds, ok))
print("\nitem_display_info 计数:", open(UI, encoding="utf-8").read().count("<item_display_info"))
