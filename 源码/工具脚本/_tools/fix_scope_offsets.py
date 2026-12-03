# -*- coding: utf-8 -*-
"""
修法：让自研 4 件瞄具补齐 UL 官方镜的两类关键数据
1) item_property_overrides name="*" 补 ScopeCameraRotation="0,0,0"
   （否则枪身自带 rotation 会经 ItemActionULM_Zoom.ApplyZoomRotation 旋转持枪模型 → 镜片/相机错位）
2) 按槽位照抄 UL 官方镜的全部 per-weapon item_property_overrides（镜座位置对齐）
   LimbScope(红点/smallTop)  ← modGunScopeSmall
   TorsoScope(mediumTop)     ← modGunScopeMedium
   SkullScope(largeTop)      ← modGunScopeLarge
   ThermalScope(largeTop)    ← modGunScopeLarge
数据源：UL 合并后的缓存 XmlCache/item_modifiers.xml（已含原版 + UL set + UL insertAfter）
"""
import io
from lxml import etree

CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"

MAP = {
    "modGunXinLimbScope": "modGunScopeSmall",
    "modGunXinTorsoScope": "modGunScopeMedium",
    "modGunXinSkullScope": "modGunScopeLarge",
    "modGunXinThermalScope": "modGunScopeLarge",
}

cache = etree.parse(CACHE)
tgt = etree.parse(TARGET)

report = []
for ours, official in MAP.items():
    nodes = tgt.xpath("/configs/append/item_modifier[@name=$n]", n=ours)
    if not nodes:
        report.append("!! 未找到 %s" % ours)
        continue
    m = nodes[0]
    off = cache.xpath("/item_modifiers/item_modifier[@name=$n]", n=official)[0]

    # --- 1) 星号组补 ScopeCameraRotation ---
    star = m.xpath("item_property_overrides[@name='*']")
    if star:
        s = star[0]
        if not s.xpath("property[@name='ScopeCameraRotation']"):
            p = etree.SubElement(s, "property")
            p.set("name", "ScopeCameraRotation")
            p.set("value", "0,0,0")
            report.append("%s: [*] 补 ScopeCameraRotation=0,0,0" % ours)

    # --- 2) 照抄官方 per-weapon override ---
    existing = {o.get("name") for o in m.xpath("item_property_overrides") if o.get("name") != "*"}
    added = 0
    anchor = star[0] if star else None
    for o in off.xpath("item_property_overrides"):
        nm = o.get("name")
        if nm == "*" or nm in existing:
            continue
        new = etree.Element("item_property_overrides")
        new.set("name", nm)
        for pr in o.xpath("property"):
            q = etree.SubElement(new, "property")
            q.set("name", pr.get("name"))
            q.set("value", pr.get("value"))
        anchor.addnext(new)
        anchor = new
        added += 1
    report.append("%s ← %s：抄入 %d 条 per-weapon override" % (ours, official, added))

print("\n".join(report))

src = io.open(TARGET, "rb").read()
with io.open(TARGET + ".bak_scopeoffsets", "wb") as f:
    f.write(src)
tgt.write(TARGET, encoding="UTF-8", xml_declaration=True)
print("已写盘，备份:", TARGET + ".bak_scopeoffsets")
