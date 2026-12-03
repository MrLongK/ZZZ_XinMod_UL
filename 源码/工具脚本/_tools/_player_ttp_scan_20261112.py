# -*- coding: utf-8 -*-
import os, glob, io
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
def meta_line(p):
    try:
        t = io.open(p, "rb").read().decode("utf-8", "replace")
    except Exception as e:
        return "读取失败 %r" % e
    return t.replace("\x00", " ").strip()[:220]
cands = [
 ("My Game3 (当前)", os.path.join(B, "Saves", "Juvupe Valley", "My Game3")),
 ("My Game2 From Yesterday", os.path.join(B, "Saves", "Juvupe Valley", "My Game2 From Yesterday")),
 ("原始备份 昨天22:28", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game2__20261111_222824")),
 ("自动备份 21:14 (My Game3)", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_211446")),
 ("自动备份 21:09 (My Game3)", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_210935")),
]
for tag, d in cands:
    print("===", tag, "===")
    for p in sorted(glob.glob(os.path.join(d, "Player", "*.ttp*"))):
        print("   %-34s %8d  %s" % (os.path.basename(p), os.path.getsize(p), os.path.splitext(p)[1]))
    for p in sorted(glob.glob(os.path.join(d, "Player", "*.ttp.meta"))):
        print("   meta:", meta_line(p))