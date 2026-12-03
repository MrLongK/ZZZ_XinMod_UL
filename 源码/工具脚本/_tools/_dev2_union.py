
# -*- coding: utf-8 -*-
import re
UL = r"E:/Steam/steamapps/common/7 Days to Die/Mods/UndeadLegacy/Config/items.xml"
TP = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZ_更多高价值物品重制版/Config/items.xml"
ul = open(UL, encoding="utf-8").read().split("\n")[4748]
gun = open(TP, encoding="utf-8").read().split("\n")[9099]
def val(ln):
    return re.search(r'Allowed_upgrade_items" value="([^"]*)"', ln).group(1)
ul_v, gun_v = val(ul), val(gun)
ul_l = [x.strip() for x in ul_v.split(",") if x.strip()]
gun_l = [x.strip() for x in gun_v.split(",") if x.strip()]
print("UL count", len(ul_l), "gun count", len(gun_l))
union = list(ul_l)
for x in gun_l:
    if x not in union:
        union.append(x)
print("gun-only:", [x for x in gun_l if x not in ul_l])
print("union count", len(union))
print("DUPES in UL:", [x for x in set(ul_l) if ul_l.count(x) > 1])
print("DUPES in gun:", [x for x in set(gun_l) if gun_l.count(x) > 1])
s = ",".join(union)
print("STRLEN", len(s))
print("VALUE:")
print(s)
