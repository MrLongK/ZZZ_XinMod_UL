
import re, io
G = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
lines = open(G, encoding="utf-8").read().split("\n")
blocks = []
cur = None
start = None
for i, ln in enumerate(lines, 1):
    if "<item_modifier " in ln and 'name="xinMod_Ench' in ln:
        cur = [ln]; start = i
    elif cur is not None:
        cur.append(ln)
        if "</item_modifier>" in ln:
            blocks.append((start, i, cur)); cur = None
out = []
for s, e, blk in blocks:
    name = re.search(r'name="([^"]+)"', blk[0]).group(1)
    keep = []
    for ln in blk[1:]:
        t = ln.strip()
        if t.startswith("<property") and ('DescriptionKey' in t or 'Extends' in t or 'CustomIcon' in t or 'DisplayType' in t or 'TraderStageTemplate' in t):
            continue
        if t.startswith("<property") or 'effect' in t or 'buff' in t or t.startswith("</item_modifier") and False:
            if t.startswith("<property") or t.startswith("<passive_effect") or t.startswith("<triggered_effect") or t.startswith("<buff"):
                keep.append(t)
    out.append(f"### {name} [{s}-{e}]")
    out.extend(["  " + k for k in keep])
print("\n".join(out))
