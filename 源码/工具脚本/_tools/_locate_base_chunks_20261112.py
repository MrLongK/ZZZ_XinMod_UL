# -*- coding: utf-8 -*-
import os, zlib, struct, math
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
OLD = os.path.join(Q, "r.-2.-2.7rg.good")
def chunks(p):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    out = {}
    for i in range(1024):
        off = struct.unpack("<h", H[4*i:4*i+2])[0]
        ln = H[4*i+3]
        if ln <= 0 or off < 3:
            continue
        s = off*4096
        dlen = struct.unpack("<i", raw[s:s+4])[0]
        try:
            out[i] = len(zlib.decompressobj(-15).decompress(raw[s+16:s+16+dlen][8:]))
        except Exception:
            out[i] = -1
    return out
a = chunks(OLD)
b = chunks(LIVE)
def coords(i):
    lx, lz = i % 32, i // 32
    cx = lx - 31 if lx > 15 else lx + 1 - 0
    return lx, lz
# 用引擎语义反推全局区块号：local lx=16..31 对应 cx<0
def gx(lx, lz):
    cx = lx - 32 if lx >= 16 else lx
    cz = lz - 32 if lz >= 16 else lz
    return cx + (-32 if lx >= 16 else 0), cz + (-32 if lz >= 16 else 0)

def chunk_of(i):
    lx, lz = i % 32, i // 32
    cx = (lx - 31) if lx >= 16 else lx
    cz = (lz - 31) if lz >= 16 else lz
    return cx, cz
print("=== 位置 729W 560S => 方块(-729,-560) 所在区块很可能是 (-46,-35) ===")
for i in [15*32+23, 28*32+17, 27*32+16, 26*32+17, 27*32+18, 28*32+16, 29*32+17, 29*32+15]:
    cx, cz = chunk_of(i)
    print("  表项%4d 区块(%3d,%3d) 19:35解出=%s NOW解出=%s" % (i, cx, cz, a.get(i), b.get(i)))
print()
print("=== 全档解压大小变化最大的 15 个区块 ===")
rows = []
for i in set(a) & set(b):
    if a[i] > 0 and b[i] > 0:
        rows.append((abs(a[i]-b[i]), i, a[i], b[i]))
rows.sort(reverse=True)
for d, i, x, y in rows[:15]:
    cx, cz = chunk_of(i)
    print("  表项%4d 区块(%3d,%3d) old=%d now=%d 差=%s" % (i, cx, cz, x, y, y-x))