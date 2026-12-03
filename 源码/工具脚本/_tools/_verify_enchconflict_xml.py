# -*- coding: utf-8 -*-
"""复核：item_modifiers.xml 的 xinEnchAll 已删、其余属性一字未变、CRLF 保持。"""
import io, json, os
import xml.etree.ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
CFG = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml")
SNAP = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\enchconflict_20261112_2353\ench_attrs_before.json"

def ench(root):
    return [e for e in root.iter("item_modifier") if (e.get("name") or "").startswith("xinMod_Ench")]

def strip_all(v):
    return ",".join([p for p in (v or "").split(",") if p.strip() != "xinEnchAll"])

before = json.load(io.open(SNAP, encoding="utf-8"))
raw = open(CFG, "rb").read()
ET.parse(CFG)
root = ET.fromstring(raw)
enchs = ench(root)

print("total_item_modifier = %d  (expect 82)" % len(list(root.iter("item_modifier"))))
print("xinMod_Ench_count   = %d  (expect 47)" % len(enchs))
print("xinEnchAll_left     = %d  (expect 0)" % raw.count(b"xinEnchAll"))
print("CRLF pairs = %d / total LF = %d" % (raw.count(b"\r\n"), raw.count(b"\n")))

bad = []
for e in enchs:
    n = e.get("name")
    b = before.get(n)
    if b is None:
        bad.append([n, "missing_in_snapshot"]); continue
    if e.get("installable_tags") != b["installable_tags"]:
        bad.append([n, "installable_tags", b["installable_tags"], e.get("installable_tags")])
    if e.get("blocked_tags") != b["blocked_tags"]:
        bad.append([n, "blocked_tags", b["blocked_tags"], e.get("blocked_tags")])
    if e.get("modifier_tags") != strip_all(b["modifier_tags"]):
        bad.append([n, "modifier_tags", b["modifier_tags"], e.get("modifier_tags")])
print("attr_consistency = %s" % ("PASS" if not bad else bad))

# 抽 3 条样例打印
for name in sorted(before)[:3]:
    e = [x for x in enchs if x.get("name") == name][0]
    print("  %-32s before=%s" % (name, before[name]["modifier_tags"]))
    print("  %-32s after =%s" % ("", e.get("modifier_tags")))
