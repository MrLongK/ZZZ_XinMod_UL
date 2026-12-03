# -*- coding: utf-8 -*-
import os, glob, struct, zlib, math
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup"
def slot_of(cx, cz):
    lx = int(math.fmod(cx, 32)) + (31 if cx < 0 else 0)
    lz = int(math.fmod(cz, 32)) + (31 if cz < 0 else 0)
    return lz * 32 + lx
S = slot_of(-46, -36)
dirs = sorted(glob.glob(os.path.join(B, "*")), key=lambda p: os.path.getmtime(p))
print("slot(-46,-36) =", S)
for d in dirs:
    reg = os.path.join(d, "Region", "r.-2.-2.7rg")
    tag = os.path.basename(d)
    if not os.path.exists(reg):
        print("%-46s 无 r.-2.-2.7rg" % tag); continue
    raw = open(reg, "rb").read()
    H = raw[4096:8192]
    off = struct.unpack("<h", H[4*S:4*S+2])[0]
    ln = H[4*S+3]
    if off < 3 or ln <= 0:
        print("%-46s 该区块无数据 off=%d len=%d" % (tag, off, ln)); continue
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    try:
        n = len(zlib.decompressobj(-15).decompress(raw[s+16:s+16+dlen][8:]))
        st = "OK"
    except Exception as e:
        n = -1
        st = "解压失败"
    print("%-46s magic=%r 区块(-46,-36) dlen=%-6d 解出=%-6d %s" % (tag, bytes(raw[:3]), dlen, n, st))