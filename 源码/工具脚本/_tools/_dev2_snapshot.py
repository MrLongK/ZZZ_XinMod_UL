
# -*- coding: utf-8 -*-
import hashlib, xml.etree.ElementTree as ET
CFG = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/"
IM = CFG + "item_modifiers.xml"
lines = open(IM, "rb").read().decode("utf-8").split("\r\n")
def block_lines(book):
    h = [i for i, l in enumerate(lines) if '<item_modifier name="%s"' % book in l][0]
    e = [i for i in range(h, len(lines)) if "</item_modifier>" in lines[i]][0] + 1
    return h + 1, e
for book, prop in [("xinMod_Ench_Guard", "PhysicalDamageResist"), ("xinMod_Ench_BloodDrinker", "HealthSteal")]:
    h, e = block_lines(book)
    print("[%s] 块 %d-%d" % (book, h, e))
    for i in range(h - 1, e):
        if "passive_effect" in lines[i] or 'name="d' in lines[i]:
            print("   L%d %s" % (i + 1, lines[i].strip()))
print()
print("=== 最终四文件 md5 快照 ===")
for f in ["Localization.txt", "item_modifiers.xml", "ui_display.xml", "items.xml"]:
    p = CFG + f
    raw = open(p, "rb").read()
    extra = ""
    if f.endswith(".xml"):
        try:
            ET.parse(p); extra = " ET.parse OK"
        except Exception as ex:
            extra = " ET.parse FAIL " + str(ex)
    print("%-20s %s  %8d B  %5d 行%s" % (f, hashlib.md5(raw).hexdigest(), len(raw), raw.decode("utf-8").count("\n"), extra))
print()
print("=== 需重建的 XmlCache 三件仍是 quarantine 状态（只读检查）===")
import os
for f in ["items.xml", "item_modifiers.xml", "ui_display.xml"]:
    print("  XmlCache/%s 存在: %s" % (f, os.path.exists(r"C:/Users/Administrator/AppData/Roaming/7DaysToDie/UndeadLegacy/XmlCache/" + f)))
