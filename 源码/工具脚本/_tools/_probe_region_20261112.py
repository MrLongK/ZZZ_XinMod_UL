# -*- coding: utf-8 -*-
import hashlib, os
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
cands = [
 ("CURRENT 19:55", os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")),
 ("snap1936", os.path.join(W, "backups", "snap_20261112_1936_真删19本前", "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")),
 ("snap1942", os.path.join(W, "backups", "snap_20261112_1942_清理临时存档前", "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")),
 ("snap2006", os.path.join(W, "backups", "snap_20261112_2006_ench_audit", "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")),
 ("auto195534", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_195534", "Region", "r.-2.-2.7rg")),
 ("auto193606", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_193606", "Region", "r.-2.-2.7rg")),
]
for k, p in cands:
    try:
        raw = open(p, "rb").read()
    except Exception as e:
        print("%-14s READ-FAIL %r" % (k, e)); continue
    hdr = raw[:4096]
    print("%-14s size=%9d md5=%s head24=%s hdrZeros=%4d sectors=%d" % (
        k, len(raw), hashlib.md5(raw).hexdigest()[:12], raw[:24].hex(), hdr.count(0), len(raw)//4096))
