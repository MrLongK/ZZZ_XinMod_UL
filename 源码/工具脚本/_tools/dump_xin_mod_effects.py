# -*- coding: utf-8 -*-
# 提取自研全部枪械配件：槽位 / modifier_tags / blocked_tags / 每段 effect_group 的 passive_effect 顺序
import io
from lxml import etree

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
t = etree.parse(P)

GUN_KEYS = ("barrelAttachment", "sideAttachment", "scope", "trigger", "grips",
            "stocks", "magazine", "accuracy", "specialDamage", "nightVision")

rows = []
for m in t.xpath("//item_modifier[@type='attachment']"):
    mt = m.get("modifier_tags") or ""
    if not any(k.lower() in mt.lower() for k in GUN_KEYS):
        continue
    name = m.get("name")
    inst = m.get("installable_tags") or ""
    blocked = m.get("blocked_tags") or ""
    effs = []
    for g in m.xpath("effect_group"):
        gname = g.get("name") or ""
        pe = []
        for p in g.xpath("passive_effect"):
            pe.append("%s[%s]=%s" % (p.get("name"), p.get("operation"), p.get("value")))
        trig = [e.get("action") for e in g.xpath("triggered_effect")]
        if pe or trig:
            effs.append("<%s> %s %s" % (gname, "; ".join(pe), ("T:" + ",".join(trig)) if trig else ""))
    rows.append("%s | inst=%s | mod=%s | blocked=%s\n    %s" % (name, inst, mt, blocked, "\n    ".join(effs)))

with io.open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\artifacts\xin_gun_mods_effects.txt", "w", encoding="utf-8") as f:
    f.write("\n".join(rows))
print("wrote", len(rows), "mods")
