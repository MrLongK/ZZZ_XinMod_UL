# -*- coding: utf-8 -*-
import os, zlib, struct, hashlib, time
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
LIVE = os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")
print("LIVE mtime=%s size=%d" % (time.strftime("%H:%M:%S", time.localtime(os.path.getmtime(LIVE))), os.path.getsize(LIVE)))
# 玩家位置 743W 569S -> 方块 x=-743 z=-569 -> chunk(-47,-36) -> region(-2,-2) 局部索引
cx, cz = -47, -36
import math
lx = int(math.fmod(cx, 32)) + (31 if cx < 0 else 0)
lz = int(math.fmod(cz, 32)) + (31 if cz < 0 else 0)
i = lz * 32 + lx
print("庇护所区块 chunk(%d,%d) 局部(%d,%d) 表索引=%d" % (cx, cz, lx, lz, i))
def payload(p, i):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    if off < 3 or ln <= 0:
        return None, off, ln, bytes(raw[:4])
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    return raw[s+16:s+16+dlen], off, ln, bytes(raw[:3])
def un(pay):
    return zlib.decompressobj(-15).decompress(pay[8:])
cands = [
 ("19:03", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_190308", "Region", "r.-2.-2.7rg")),
 ("19:35", os.path.join(Q, "r.-2.-2.7rg.good")),
 ("19:55", os.path.join(Q, "r.-2.-2.7rg.FIXED1955")),
 ("20:42", os.path.join(Q, "r.-2.-2.7rg.LIVE2042_replaced")),
 ("NOW", LIVE),
]
for tag, p in cands:
    if not os.path.exists(p):
        print(tag, "MISSING"); continue
    pay, off, ln, mag = payload(p, i)
    if pay is None:
        print("%-6s 表项异常 off=%d len=%d magic=%r" % (tag, off, ln, mag)); continue
    try:
        d = un(pay)
        print("%-6s off=%d len=%d dlen=%d 解出=%d md5=%s 头16=%s" % (tag, off, ln, len(pay), len(d), hashlib.md5(d).hexdigest()[:10], d[:16].hex()))
    except Exception as e:
        print("%-6s off=%d dlen=%d 解压失败 %r" % (tag, off, len(pay), e))