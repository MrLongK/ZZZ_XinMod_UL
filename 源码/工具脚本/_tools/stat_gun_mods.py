# -*- coding: utf-8 -*-
# 统计原版 / UL 的 item_modifier：名称、installable_tags、modifier_tags
import io, collections
from lxml import etree

FILES = {
    "原版": r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\item_modifiers.xml",
    "UL": r"E:\Steam\steamapps\common\7 Days To Die\Mods\UndeadLegacy\Config\item_modifiers.xml",
    "自研": r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml",
}

GUN_SLOTS = ("barrelAttachments", "sideAttachments", "smallTopAttachments",
             "mediumTopAttachments", "largeTopAttachments", "bottomAttachments",
             "magazine", "stock", "firingMode", "trigger", "noMods")

for label, path in FILES.items():
    try:
        t = etree.parse(path)
    except Exception as e:
        print(label, "解析失败:", e)
        continue
    nodes = t.xpath("//item_modifier[@type='attachment']")
    print("=" * 20, label, "配件总数 =", len(nodes))
    groups = collections.defaultdict(list)
    for m in nodes:
        tags = m.get("installable_tags") or ""
        mtags = m.get("modifier_tags") or ""
        slots = [s for s in tags.split(",") if s]
        # 只看能装枪的（含任一枪槽位）
        if not any(s in GUN_SLOTS for s in slots):
            continue
        key = ",".join(slots)
        groups[key].append((m.get("name"), mtags))
    for key, items in sorted(groups.items(), key=lambda kv: -len(kv[1])):
        print("  槽位[%s]  %d 件" % (key, len(items)))
    print("  枪械配件合计(去重按槽位组):", sum(len(v) for v in groups.values()))
