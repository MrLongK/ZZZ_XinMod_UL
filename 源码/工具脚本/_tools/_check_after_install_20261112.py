# -*- coding: utf-8 -*-
import os, struct, glob
REG = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region"
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
files = sorted(glob.glob(os.path.join(REG, "*.7rg")))
bad = []
for p in files:
    raw = open(p, "rb").read()
    if raw[:3] != b"7rg":
        bad.append((os.path.basename(p), bytes(raw[:4]), len(raw)))
print("存档内 .7rg 总数=%d 魔数异常=%d" % (len(files), len(bad)))
for b in bad:
    print("  BAD:", b)
def info(p, tag):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    i = 15 * 32 + 23
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    dlen = struct.unpack("<i", raw[off*4096:off*4096+4])[0] if off >= 3 else 0
    print("%-12s chunk(23,15): off=%d len=%d dlen=%d" % (tag, off, ln, dlen))
info(os.path.join(Q, "r.-2.-2.7rg.good"), "OLD1935")
info(os.path.join(Q, "r.-2.-2.7rg.FIXED1955"), "FIXED1955")
info(os.path.join(Q, "r.-2.-2.7rg.LIVE2042_replaced"), "LIVE2042")