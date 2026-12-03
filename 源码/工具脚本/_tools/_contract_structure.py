# -*- coding: utf-8 -*-
"""摘要 60 条委托的 objective 结构（id / type / phase），用于决定 RallyPoint 插入与 phase 调整。"""
import io
import xml.etree.ElementTree as ET

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
tree = ET.parse(P)
root = tree.getroot()

qs = [q for q in root.iter("quest") if (q.get("id") or "").startswith("xin_contract_")]
print("contract quests:", len(qs))

# 按主题聚合（id = xin_contract_<theme>_t<tier>）
by_theme = {}
for q in qs:
    qid = q.get("id")
    parts = qid.split("_")
    theme = "_".join(parts[2:-1])
    tier = parts[-1]
    props = {p.get("name"): p.get("value") for p in q.findall("property")}
    objs = []
    for o in q.findall("objective"):
        otype = o.get("type")
        oprops = {p.get("name"): p.get("value") for p in o.findall("property")}
        objs.append((otype, oprops.get("phase"), oprops.get("nav_object"), oprops.get("rally_marker_type")))
    by_theme.setdefault(theme, []).append((qid, props.get("difficulty_tier"), objs))

for theme in sorted(by_theme):
    items = by_theme[theme]
    print("\n== theme %s ( %d 条 ) ==" % (theme, len(items)))
    for qid, tier, objs in items[:2]:
        print("  %s tier=%s" % (qid, tier))
        for o in objs:
            print("     type=%-20s phase=%-4s nav=%-22s rally=%s" % (o[0], o[1] or "-", o[2] or "-", o[3] or "-"))
    if len(items) > 2:
        print("  … 其余 %d 条结构相同" % (len(items) - 2))
