
# -*- coding: utf-8 -*-
import xml.etree.ElementTree as ET, collections, json, hashlib
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
print("items.xml md5", hashlib.md5(open(P,"rb").read()).hexdigest(), "bytes", len(open(P,"rb").read()))
root = ET.parse(P).getroot()
by_type = collections.defaultdict(lambda: {"items": [], "dv": collections.Counter(), "props": collections.Counter()})
untyped = []
for it in root.iter("item"):
    name = it.get("name")
    dt = None
    props = {}
    for pr in it.findall("property"):
        n = pr.get("name")
        if n == "DisplayType": dt = pr.get("value")
        if n and n.startswith("d"): props[n] = pr.get("value")
    dvs = [e.get("name") for e in it.iter("display_value") if e.get("name")]
    if dt and dt.startswith("xinAmmo"):
        rec = by_type[dt]
        rec["items"].append(name)
        for k, v in props.items(): rec["props"][k] += 1
        for d in dvs: rec["dv"][d] += 1
    elif dt:
        pass
print("=== xinAmmo* DisplayType 分类汇总（块数 / d属性 / display_value） ===")
for dt in sorted(by_type):
    r = by_type[dt]
    print("\n[%s] items=%d" % (dt, len(r["items"])))
    print("   items:", r["items"])
    print("   props(d*):", dict(r["props"]))
    print("   display_value:", dict(r["dv"]))
