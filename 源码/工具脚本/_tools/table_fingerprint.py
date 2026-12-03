# -*- coding: utf-8 -*-
"""表指纹：记录 UL 原表 / 模组表 / 合并缓存 的条目数与模组 name 序列哈希。
用法：python _tools\table_fingerprint.py [备注]
改模组前后各跑一次；name 序列哈希变化 => 必须走「断获取→清实例→测试槽验证」。"""
import os, sys, hashlib, time, io, glob
from lxml import etree

G = r"E:\Steam\steamapps\common\7 Days To Die"
UL = os.path.join(G, "Mods", "UndeadLegacy", "Config", "item_modifiers.xml")
VAN = os.path.join(G, "Data", "Config", "item_modifiers.xml")
MOD = os.path.join(G, "Mods", "ZZZ_XinMod_UL", "Config", "item_modifiers.xml")
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
LOG = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\table_fingerprint.log"

def count(p):
    if not os.path.exists(p):
        return None, None
    root = etree.parse(p).getroot()
    names = [e.get("name") for e in root.xpath("//item_modifier") if e.get("name")]
    return len(names), names

res = {}
for tag, p in (("原版", VAN), ("UL", UL), ("模组", MOD), ("合并缓存", CACHE)):
    n, names = count(p)
    res[tag] = (n, names)

note = sys.argv[1] if len(sys.argv) > 1 else ""
mod_names = res["模组"][1] or []
seq_hash = hashlib.sha256("\n".join(mod_names).encode("utf-8")).hexdigest()[:16]
line = "%s  note=%-22s 原版=%-4s UL=%-4s 模组=%-3s 合并=%-4s modSeqSha=%s" % (
    time.strftime("%Y-%m-%d %H:%M:%S"), note,
    res["原版"][0], res["UL"][0], res["模组"][0], res["合并缓存"][0], seq_hash)
print(line)
with io.open(LOG, "a", encoding="utf-8") as f:
    f.write(line + "\n")
print("已追加到", LOG)
