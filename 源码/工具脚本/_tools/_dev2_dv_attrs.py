
# -*- coding: utf-8 -*-
import xml.etree.ElementTree as ET, collections
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
root = ET.parse(P).getroot()
seen = {}
for it in root.iter("item"):
    dt = None
    for pr in it.findall("property"):
        if pr.get("name") == "DisplayType": dt = pr.get("value")
    if not dt or not dt.startswith("xinAmmo"): continue
    for e in it.iter("display_value"):
        n = e.get("name")
        if not n: continue
        key = (dt, n)
        if key not in seen:
            seen[key] = (it.get("name"), dict(e.attrib))
for (dt, n), (item, attrs) in sorted(seen.items()):
    print("%-20s %-22s  sample_item=%-30s attrs=%s" % (dt, n, item, attrs))
