# -*- coding: utf-8 -*-
"""阶段A 校验：新 82 条表 vs 改动前 63 条表（63 条内容必须逐条一致），并核对 8 本类型改造标签。"""
import io, re, sys
from lxml import etree

NEW = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
OLD = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\restore_20261112\item_modifiers.xml.pre82"

def elems(p):
    root = etree.parse(p).getroot()
    out = {}
    order = []
    for im in root.xpath("//item_modifier"):
        n = im.get("name")
        order.append(n)
        attrs = dict(im.attrib)
        props = [(x.get("name"), x.get("value")) for x in im.findall("property")]
        groups = etree.tostring(im, encoding="unicode")
        out[n] = (attrs, props, groups)
    return out, order

new, new_order = elems(NEW)
old, old_order = elems(OLD)
print("新表条目=%d  旧表条目=%d" % (len(new), len(old)))

diff = []
for n in old_order:
    if n not in new:
        diff.append((n, "新表缺失"))
        continue
    a_old, p_old, g_old = old[n]
    a_new, p_new, g_new = new[n]
    if a_old != a_new:
        diff.append((n, "属性不同"))
    elif p_old != p_new:
        diff.append((n, "property 不同"))
    elif g_old != g_new:
        diff.append((n, "结构不同"))
print("63 条中内容有差异的 = %d %s" % (len(diff), diff[:6]))
if diff:
    sys.exit("ABORT: 当前 63 条被改动，需人工核对")

EXPECT = {
 "xinMod_Ench_Guard": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Nimble": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Lightweight": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Immortal": ("armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Loot": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_Scavenger": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_WildLore": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_Might": ("tool", "noMods,ranged,gun,armor,parts,admin,zombieHand"),
}
bad = []
for n, (i, b) in EXPECT.items():
    if new[n][0].get("installable_tags") != i or new[n][0].get("blocked_tags") != b:
        bad.append(n)
print("8 本类型改造标签保持 = %s" % ("OK" if not bad else bad))
if bad:
    sys.exit("ABORT: 类型改造标签被破坏")

raw = io.open(NEW, "rb").read()
print("换行 CRLF=%d  LF总数=%d  BOM=%s  文件字节=%d" % (raw.count(b"\r\n"), raw.count(b"\n"), raw[:3] == b"\xef\xbb\xbf", len(raw)))
print("RESULT: PASS")
