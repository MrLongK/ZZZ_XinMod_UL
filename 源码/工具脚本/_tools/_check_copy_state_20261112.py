# -*- coding: utf-8 -*-
import os, struct, zlib, math
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
paths = [
 ("昨天副本(改名后进过)", os.path.join(B, "Saves", "Juvupe Valley", "My Game2 From Yesterday", "Region", "r.-2.-2.7rg")),
 ("昨天原始备份", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game2__20261111_222824", "Region", "r.-2.-2.7rg")),
 ("My Game3 当前", os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")),
]
S = 881
for tag, p in paths:
    if not os.path.exists(p):
        print(tag, "缺失"); continue
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    off = struct.unpack("<h", H[4*S:4*S+2])[0]
    ln = H[4*S+3]
    dlen = struct.unpack("<i", raw[off*4096:off*4096+4])[0] if off >= 3 else 0
    n = 0
    if dlen > 0:
        try:
            n = len(zlib.decompressobj(-15).decompress(raw[off*4096+16:off*4096+16+dlen][8:]))
        except Exception:
            n = -1
    print("%-22s magic=%r 扇区=%-5d 881: off=%-5d len=%d dlen=%-6d 解出=%d" % (tag, bytes(raw[:3]), len(raw)//4096, off, ln, dlen, n))