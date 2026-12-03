
# -*- coding: utf-8 -*-
import xml.etree.ElementTree as ET, collections
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
root = ET.parse(P).getroot()
vals = collections.defaultdict(set)
for it in root.iter("item"):
    dt = None
    for pr in it.findall("property"):
        if pr.get("name") == "DisplayType": dt = pr.get("value")
    if not dt or not dt.startswith("xinAmmo"): continue
    for e in it.iter("display_value"):
        n = e.get("name")
        if n: vals[(dt, n)].add(e.get("value"))
for (dt, n) in sorted(vals):
    sv = sorted(vals[(dt, n)], key=lambda x: float(x.split(",")[-1]))
    print("%-20s %-22s values=%s" % (dt, n, sv))
