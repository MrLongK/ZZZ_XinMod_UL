
# -*- coding: utf-8 -*-
import hashlib, xml.etree.ElementTree as ET
IM = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
names = ["xinMod_Ench_GiantSlayer","xinMod_Ench_Durability","xinMod_Ench_NightWalker",
         "xinMod_Ench_Thorns","xinMod_Ench_FrostSpike","xinMod_Ench_Rebound"]
txt = open(IM, "rb").read().decode("utf-8").split("\r\n")
for n in names:
    h = [i for i, l in enumerate(txt, 1) if '<item_modifier name="%s"' % n in l][0]
    e = [i for i in range(h, len(txt)) if "</item_modifier>" in txt[i]][0] + 1
    dtl = [i for i in range(h, e) if "DisplayType" in txt[i-1]][0]
    dl  = [i for i in range(h, e) if '<property name="dEntityDamage"' in txt[i-1]
           or '<property name="dDegradationPerUse"' in txt[i-1]
           or '<property name="dPhysicalDamageResist"' in txt[i-1] and i < dtl+2][-1]
    print("%-26s 块 %d-%d | DisplayType L%d: %s" % (n, h, e, dtl, txt[dtl-1].strip()))
    print("%-26s              d 属性 L%d: %s" % ("", dl, txt[dl-1].strip()))
print("md5", hashlib.md5(open(IM,"rb").read()).hexdigest())
print("ET.parse OK:", bool(ET.parse(IM)))
