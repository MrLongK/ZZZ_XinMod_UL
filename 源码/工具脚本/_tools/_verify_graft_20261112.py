# -*- coding: utf-8 -*-
import os, struct, math, zlib
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
raw = open(LIVE, "rb").read()
print("文件: sectors=%d magic=%r" % (len(raw)/4096, bytes(raw[:4])))
def idx(cx, cz):
    return (int(math.fmod(cz,32)) + (31 if cz<0 else 0))*32 + int(math.fmod(cx,32)) + (31 if cx<0 else 0)
def ent(i):
    H = raw[4096:8192]
    return struct.unpack("<h", H[4*i:4*i+2])[0], H[4*i+3]
i = idx(-40, -48)
off, ln = ent(i)
print("chunk(-40,-48) 表索引=%d off=%d len=%d" % (i, off, ln))
s = off*4096
dlen = struct.unpack("<i", raw[s:s+4])[0]
pay = raw[s+12:s+4+0] if False else raw[s+16:s+16+dlen]
magic4 = raw[s+12:s+16]
print("  dlen=%d 记录内 magic=%r" % (dlen, magic4))
print("  解出=%d 字节" % len(zlib.decompressobj(-15).decompress(pay[8:])))
bad = [j for j in range(1024) if (lambda e: e[1] > 0 and e[0] < 3)(ent(j))]
print("全档 off<3 表项数=%d" % len(bad))