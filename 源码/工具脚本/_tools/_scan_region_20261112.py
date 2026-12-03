# -*- coding: utf-8 -*-
import os, glob, hashlib
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
S = os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region")
BKP = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1942_清理临时存档前\Saves\Juvupe Valley\My Game3\Region"
files = sorted(glob.glob(os.path.join(S, "*")))
rg = [f for f in files if f.endswith(".7rg")]
bad, ok = [], 0
for p in rg:
    n = os.path.basename(p)
    try:
        head = open(p, "rb").read(8)
    except Exception as e:
        print("  读取失败:", n, e); continue
    if head[:3] == b"7rg":
        ok += 1
    else:
        bad.append((n, os.path.getsize(p), head.hex()))
print("Region 7rg 文件数=%d 头正常=%d 头异常=%d" % (len(rg), ok, len(bad)))
for n, sz, h in bad: print("  BAD:", n, sz, h)
print()
print("=== 与 19:35 快照比对 ===")
diffs = []
for p in rg:
    n = os.path.basename(p)
    q = os.path.join(BKP, n)
    if not os.path.exists(q):
        diffs.append((n, "仅在当前档存在")); continue
    a = open(p, "rb").read(); b = open(q, "rb").read()
    if hashlib.md5(a).hexdigest() != hashlib.md5(b).hexdigest():
        diffs.append((n, "size %d -> %d" % (len(b), len(a))))
print("不同的文件数 = %d / %d" % (len(diffs), len(rg)))
for n, d in diffs: print("  ", n, d)