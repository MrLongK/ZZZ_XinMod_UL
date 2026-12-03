# -*- coding: utf-8 -*-
"""只读探测：UL/原版 items 的 tags 分布，用于核实附魔书 installable_tags / blocked_tags 是否命中。"""
import io, sys, collections
from lxml import etree

PATHS = [
    ("UL", r"E:\Steam\steamapps\common\7 Days to Die\Mods\UndeadLegacy\Config\items.xml"),
    ("VANILLA", r"E:\Steam\steamapps\common\7 Days to Die\Data\Config\items.xml"),
    ("MOD", r"E:\Steam\steamapps\common\7 Days to Die\Mods\ZZZ_XinMod_UL\Config\items.xml"),
]

def tags_of(p):
    try:
        t = etree.parse(p)
    except Exception as e:
        print("解析失败 %s: %s" % (p, e))
        return []
    out = []
    for it in t.iter():
        if not isinstance(it.tag, str):
            continue
        tg = it.get("tags")
        if not tg:
            continue
        nm = it.get("name") or ""
        out.append((nm, tg))
    return out

def main():
    for label, p in PATHS:
        rows = tags_of(p)
        print("\n### %s 带 tags 的节点数: %d" % (label, len(rows)))
        if not rows:
            continue
        cnt = collections.Counter()
        for nm, tg in rows:
            for t in tg.split(","):
                t = t.strip()
                if t:
                    cnt[t] += 1
        for probe in ["melee", "weapon", "tool", "armor", "noMods", "ranged", "gun", "parts", "admin",
                      "zombieHand", "armorChest", "armorHead", "armorLegs", "armorFeet", "armorHands"]:
            print("  %-12s %d" % (probe, cnt.get(probe, 0)))
        print("  -- 带 melee 的样例物品 --")
        n = 0
        for nm, tg in rows:
            if "melee" in [x.strip() for x in tg.split(",")]:
                print("    %s | %s" % (nm, tg))
                n += 1
                if n >= 10:
                    break
        print("  -- 带 weapon,tool 的样例物品 --")
        n = 0
        for nm, tg in rows:
            s = set(x.strip() for x in tg.split(","))
            if "weapon" in s and "tool" in s:
                print("    %s | %s" % (nm, tg))
                n += 1
                if n >= 6:
                    break
        print("  -- 带 armor 的样例物品 --")
        n = 0
        for nm, tg in rows:
            if "armor" in [x.strip() for x in tg.split(",")]:
                print("    %s | %s" % (nm, tg))
                n += 1
                if n >= 6:
                    break

if __name__ == "__main__":
    main()
