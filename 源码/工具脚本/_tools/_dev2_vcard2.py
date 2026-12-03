
# -*- coding: utf-8 -*-
import hashlib, sys, re
import xml.etree.ElementTree as ET
OURS = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
TP   = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZ_更多高价值物品重制版/Config/items.xml"
BAK  = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/snap_20261115_0022_card2_revolver/ModConfig/items.xml"

# 1) 在第三方文件里跑同一条 XPath，确认命中 1 条、且原值是枪自己的名单
root = ET.parse(TP).getroot()
hits = root.findall(".//item[@name='超级回收左轮']/property[@class='Action1']/property[@name='Allowed_upgrade_items']")
print("xpath hits in third-party file:", len(hits))
print("original value items:", len(hits[0].get("value").split(",")) if hits else None)
print("original starts:", hits[0].get("value")[:40])
print("gun has ulm* entries:", any(x.startswith("ulm") for x in hits[0].get("value").split(",")))

# 2) 我们文件的插入块
our = open(OURS, encoding="utf-8").read()
m = re.search(r'<set xpath="(/items/item\[@name=\'超级回收左轮\']/property\[@class=\'Action1\'\]/property\[@name=\'Allowed_upgrade_items\'\]/@value)"\s*(?:/>)?>(.*?)</set>', our, re.S)
print("our set found:", bool(m))
if m:
    xp, val = m.group(1), m.group(2)
    print("xpath:", xp)
    print("value item count:", len(val.split(",")))
    print("dupes:", [x for x in set(val.split(",")) if val.split(",").count(x) > 1])
    print("first 3:", val.split(",")[:3], "last 2:", val.split(",")[-2:])
    ulv = re.search(r'Allowed_upgrade_items" value="([^"]*)"', open(r"E:/Steam/steamapps/common/7 Days to Die/Mods/UndeadLegacy/Config/items.xml", encoding="utf-8").read().split("\n")[4748]).group(1)
    gunv = hits[0].get("value")
    ul = [x.strip() for x in ulv.split(",")]; gun = [x.strip() for x in gunv.split(",")]
    u = list(ul) + [x for x in gun if x not in ul]
    print("equals UL union gun (order & all):", val.split(",") == u, "| set equal:", set(val.split(",")) == set(u))
    print("missing from our value:", [x for x in u if x not in val.split(",")])
    print("extra in our value:", [x for x in val.split(",") if x not in u])

# 3) 差异范围
la = open(OURS, encoding="utf-8").read().split("\n"); lb = open(BAK, encoding="utf-8").read().split("\n")
import difflib
print("lines new/bak:", len(la), len(lb))
print("ET.parse ours OK:", bool(ET.parse(OURS).getroot() is not None))
print("md5 new:", hashlib.md5(open(OURS,'rb').read()).hexdigest(), "bak:", hashlib.md5(open(BAK,'rb').read()).hexdigest())
