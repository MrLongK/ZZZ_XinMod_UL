# -*- coding: utf-8 -*-
# 输出 原版/UL 所有 attachment 型 item_modifier 明细（名称 | installable_tags | modifier_tags）
import io
from lxml import etree

FILES = {
    "ORIG": r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\item_modifiers.xml",
    "UL": r"E:\Steam\steamapps\common\7 Days To Die\Mods\UndeadLegacy\Config\item_modifiers.xml",
}

out = []
for label, path in FILES.items():
    t = etree.parse(path)
    nodes = t.xpath("//item_modifier[@type='attachment']")
    out.append("==== %s (%d attachments) ====" % (label, len(nodes)))
    for m in nodes:
        inst = m.get("installable_tags") or ""
        mt = m.get("modifier_tags") or ""
        # 只要可能装枪的：含 Attachment/turret/magazine/stock/firingMode/trigger/grip/scope/nightVision
        probe = (inst + "|" + mt).lower()
        if any(k in probe for k in ("attachment", "turret", "magazine", "stock", "firingmode", "trigger", "grip", "scope", "nightvision", "silencer", "barrel", "muzzle", "paint", "weapon")):
            out.append("%s | %s | %s" % (m.get("name"), inst, mt))

with io.open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\artifacts\gun_mods_dump.txt", "w", encoding="utf-8") as f:
    f.write("\n".join(out))
print("wrote", len(out), "lines")
