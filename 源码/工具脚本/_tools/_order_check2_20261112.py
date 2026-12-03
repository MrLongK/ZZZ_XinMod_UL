# -*- coding: utf-8 -*-
"""用 17:58 备份自带的 ConfigsDump(1305) 作权威参照，核对重建后的 82 条相对顺序。"""
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
REF = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\restore_20261112\autobackup_175821\ConfigsDump\item_modifiers.xml"

mod_names = [e.get("name") for e in etree.parse(MOD).getroot().xpath("//item_modifier")]
ref_root = etree.parse(REF).getroot()
ref_names = [e.get("name") for e in ref_root.xpath("//item_modifier")]
print("模组表=%d  权威合并表(17:58 ConfigsDump)=%d" % (len(mod_names), len(ref_names)))

pos = {n: i for i, n in enumerate(ref_names)}
missing = [n for n in mod_names if n not in pos]
print("模组条目在权威表中命中 %d/%d；未命中 %s" % (len(mod_names) - len(missing), len(mod_names), missing[:6]))

seq_ref = sorted((n for n in mod_names if n in pos), key=lambda n: pos[n])
print("相对顺序一致 =", seq_ref == [n for n in mod_names if n in pos])
if seq_ref != [n for n in mod_names if n in pos]:
    for a, b in zip(mod_names, seq_ref):
        if a != b:
            print("  首个不一致:", a, "vs", b); break
span = (min(pos[n] for n in mod_names if n in pos), max(pos[n] for n in mod_names if n in pos))
print("模组条目在权威表中的位置区间 = %d .. %d（共 %d 条）" % (span[0], span[1], span[1] - span[0] + 1))
print("权威表条数 = 1305 校验:", len(ref_names) == 1305)
