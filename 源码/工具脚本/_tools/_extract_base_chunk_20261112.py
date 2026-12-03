# -*- coding: utf-8 -*-
import os, struct, hashlib, glob
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
cands = [
 ("auto19:03", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_190308", "Region", "r.-2.-2.7rg")),
 ("auto19:36", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_193606", "Region", "r.-2.-2.7rg")),
 ("auto19:55", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_195534", "Region", "r.-2.-2.7rg")),
 ("snap19:36", os.path.join(W.replace("","") if False else r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1936_真删19本前\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg")),
 ("snap19:42", r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1942_清理临时存档前\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"),
 ("FIXED19:55", os.path.join(Q, "r.-2.-2.7rg.FIXED1955")),
 ("LIVE20:42", os.path.join(Q, "r.-2.-2.7rg.LIVE2042_replaced")),
 ("err_uncomp", os.path.join(Q, "error_backup_-40_-48.uncomp.bak")),
 ("err_comp", os.path.join(Q, "error_backup_-40_-48.comp.bak")),
]
for tag, p in cands:
    if not os.path.exists(p):
        print("%-12s MISSING" % tag); continue
    if tag.startswith("err_"):
        d = open(p, "rb").read()
        print("%-12s size=%d md5=%s head16=%s" % (tag, len(d), hashlib.md5(d).hexdigest()[:12], d[:16].hex()))
        continue
    raw = open(p, "rb").read()
    i = 15 * 32 + 23
    H = raw[4096:8192]
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    if off < 3:
        d = raw[0:16+8]
        print("%-12s magic=%r off=%d(异常) len=%d 首部=%s" % (tag, bytes(raw[:3]), off, ln, d.hex()))
        continue
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    pay = raw[s+16:s+16+dlen]
    print("%-12s sectors=%d off=%d len=%d dlen=%d md5(payload)=%s" % (tag, len(raw)//4096, off, ln, dlen, hashlib.md5(pay).hexdigest()[:12]))