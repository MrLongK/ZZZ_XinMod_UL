# -*- coding: utf-8 -*-
import os, struct, zlib, math
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
SRC = os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game2__20261111_222824", "Region", "r.-2.-2.7rg")
CUR = os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")
def slot(cx, cz):
    return (int(math.fmod(cz,32)) + (31 if cz<0 else 0))*32 + int(math.fmod(cx,32)) + (31 if cx<0 else 0)
slots = [(881, -46, -36), (913, -46, -35), (912, -47, -35), (882, -45, -36), (880, -47, -36)]
for tag, p in (("昨天备份", SRC), ("My Game3 当前", CUR)):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    print("===", tag, "magic=%r" % bytes(raw[:3]))
    for s, cx, cz in slots:
        off = struct.unpack("<h", H[4*s:4*s+2])[0]
        ln = H[4*s+3]
        if off < 3 or ln <= 0:
            print("   slot%-4d (%d,%d) 无数据" % (s, cx, cz)); continue
        dd = raw[off*4096:][:4]
        dlen = struct.unpack("<i", dd)[0]
        n = len(zlib.decompressobj(-15).decompress(raw[off*4096+16:off*4096+16+dlen][8:]))
        print("   slot%-4d (%d,%d) dlen=%-6d 解出=%d" % (s, cx, cz, dlen, n))