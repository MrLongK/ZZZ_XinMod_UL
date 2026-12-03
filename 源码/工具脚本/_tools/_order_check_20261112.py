# -*- coding: utf-8 -*-
"""离线校验：置换后的 82 条模组顺序，与「删前合并缓存(1305)」里的模组条目相对顺序是否一致。"""
import os
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
C053 = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1936_真删19本前\XmlCache\item_modifiers.xml"

mod_names = [e.get("name") for e in etree.parse(MOD).getroot().xpath("//item_modifier")]
cache_root = etree.parse(C053).getroot()
cache_names = [e.get("name") for e in cache_root.xpath("//item_modifier")]
print("模组表=%d 条，删前合并缓存=%d 条" % (len(mod_names), len(cache_names)))

in_cache = [n for n in mod_names if n in set(cache_names)]
missing = [n for n in mod_names if n not in set(cache_names)]
print("模组条目在删前缓存中命中 %d/%d" % (len(in_cache), len(mod_names)))
if missing:
    print("  未命中：", missing[:8])

# 相对顺序比对：在缓存中按出现位置排出的模组条目序列，应与模组表顺序一致
pos = {n: i for i, n in enumerate(cache_names)}
seq_cache = sorted(in_cache, key=lambda n: pos[n])
same = seq_cache == in_cache
print("相对顺序一致 =", same)
if not same:
    for a, b in zip(in_cache, seq_cache):
        if a != b:
            print("  首个不一致：模组表 %s vs 缓存顺序 %s" % (a, b)); break
print("模组条目在缓存里的位置区间：%d .. %d" % (min(pos[n] for n in in_cache), max(pos[n] for n in in_cache)))
