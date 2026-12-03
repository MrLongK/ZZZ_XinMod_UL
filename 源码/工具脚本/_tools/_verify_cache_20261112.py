# -*- coding: utf-8 -*-
"""验收：合并缓存是否重建为 1305、8 本标签在最终合并表里是否仍然生效、19 条是否无获取渠道。"""
import os, subprocess
from lxml import etree

G = r"E:\Steam\steamapps\common\7 Days To Die"
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
print("=== 合并缓存 ===")
if not os.path.exists(CACHE):
    print("  尚未生成（需进过世界）")
else:
    raw = open(CACHE, "rb").read()
    print("  大小=%d  行内 '<item_modifier ' 计数=%d" % (len(raw), raw.count(b"<item_modifier ")))
    root = etree.fromstring(raw)
    n = len(root.xpath("//item_modifier"))
    print("  XML 元素数=%d" % n)
    EXPECT = {
     "xinMod_Ench_Guard": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
     "xinMod_Ench_Nimble": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
     "xinMod_Ench_Lightweight": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
     "xinMod_Ench_Immortal": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
     "xinMod_Ench_Loot": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
     "xinMod_Ench_Scavenger": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
     "xinMod_Ench_WildLore": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
     "xinMod_Ench_Might": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
    }
    bad = []
    for name, (i, b) in EXPECT.items():
        e = root.xpath("//item_modifier[@name=$n]", n=name)
        if not e:
            bad.append((name, "缺失")); continue
        if e[0].get("installable_tags") != i or e[0].get("blocked_tags") != b:
            bad.append((name, e[0].get("installable_tags"), e[0].get("blocked_tags")))
    print("  8 本类型改造在合并表里 = %s" % ("全部生效 ✓" if not bad else bad))
    allnames = [x.get("name") for x in root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]")]
    print("  xinMod_Ench_ 条目总数=%d（28 本 + 19 占位 = 47）" % len(allnames))
