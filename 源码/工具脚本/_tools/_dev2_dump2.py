
import re
G = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
lines = open(G, encoding="utf-8").read().split("\n")
blocks, cur, start = [], None, None
for i, ln in enumerate(lines, 1):
    if "<item_modifier " in ln and 'name="xinMod_Ench' in ln:
        cur, start = [ln], i
    elif cur is not None:
        cur.append(ln)
        if "</item_modifier>" in ln:
            blocks.append((start, i, cur)); cur = None
for s, e, blk in blocks:
    name = re.search(r'name="([^"]+)"', blk[0]).group(1)
    tags = re.search(r'installable_tags="([^"]+)"', blk[0]).group(1)
    reqs = [l.strip() for l in blk if "<requirement" in l]
    # effect_group boundaries with tiered
    groups = [l.strip() for l in blk if l.strip().startswith("<effect_group")]
    print(f"{name} | tags={tags} | req={reqs} | groups={groups}")
