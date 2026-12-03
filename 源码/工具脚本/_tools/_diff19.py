# -*- coding: utf-8 -*-
import re
old = open(r"backups\display_unify_20261112\item_modifiers.xml.v82_full_before_delete", encoding="utf-8").read()
cur = open(r"E:\Steam\steamapps\common\7 Days to Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml", encoding="utf-8").read()
pat = re.compile(r'<item_modifier name="([^"]+)"')
o = pat.findall(old); c = pat.findall(cur)
print("旧表条目数:", len(o)); print("当前条目数:", len(c))
dead = [x for x in o if x not in c]
print("删掉的条目数:", len(dead))
for x in dead: print("  -", x)
add = [x for x in c if x not in o]
print("新增条目数:", len(add))
for x in add: print("  +", x)
