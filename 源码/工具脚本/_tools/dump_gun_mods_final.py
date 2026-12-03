# -*- coding: utf-8 -*-
# 导出枪械配件清单：原版 + 自研，带中英文显示名
import io, csv
from lxml import etree

ORIG_MOD = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\item_modifiers.xml"
ORIG_LOC = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\Localization.txt"
XIN_MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
XIN_LOC = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"

GUN_KEYS = ("barrelAttachment", "sideAttachment", "scope", "trigger", "grips",
            "stocks", "magazine", "accuracy", "specialDamage", "nightVision", "dye")


def load_loc(path):
    d = {}
    with io.open(path, "r", encoding="utf-8-sig", newline="") as f:
        for line in f:
            k = line.split(",", 1)[0]
            if k.startswith("mod"):
                flds = next(csv.reader([line]))
                if len(flds) > 17:
                    d[k] = (flds[5], flds[17])
    return d


def collect(modpath):
    t = etree.parse(modpath)
    res = []
    for m in t.xpath("//item_modifier[@type='attachment']"):
        mt = m.get("modifier_tags") or ""
        inst = m.get("installable_tags") or ""
        if not any(k.lower() in mt.lower() for k in GUN_KEYS):
            continue
        res.append((m.get("name"), inst, mt))
    return res


loc_orig = load_loc(ORIG_LOC)
loc_xin = load_loc(XIN_LOC)

lines = []
for label, items, loc in (("ORIG", collect(ORIG_MOD), loc_orig),
                          ("XIN", collect(XIN_MOD), loc_xin)):
    lines.append("==== %s (%d) ====" % (label, len(items)))
    for name, inst, mt in items:
        en, cn = loc.get(name, ("", ""))
        lines.append("%s | slot=%s | tag=%s | en=%s | cn=%s" % (name, inst, mt, en, cn))

p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\artifacts\gun_mods_final.txt"
with io.open(p, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("wrote", len(lines), "lines ->", p)
