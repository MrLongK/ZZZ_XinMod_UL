# -*- coding: utf-8 -*-
import os, struct, zlib, math, glob

S = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game2"
print("=== .ttp ===")
for p in sorted(glob.glob(os.path.join(S, "Player", "*.ttp*"))):
    print("  %-36s %d" % (os.path.basename(p), os.path.getsize(p))) 
meta = glob.glob(os.path.join(S, "Player", "*.ttp.meta"))
if meta:
    txt = open(meta[0], "rb").read().decode("utf-8", "replace")
    i = txt.find('<PlayerMetaInfo')
    print("  meta:", txt[i:i+140].replace("\n", " ") if i >= 0 else txt[:100])

print("=== 4 个 region 文件体检 ===")
for n in ["r.-1.-1.7rg", "r.-1.-2.7rg", "r.-2.-1.7rg", "r.-2.-2.7rg"]:
    p = os.path.join(S, "Region", n)
    if not os.path.exists(p):
        print("  %-14s 缺失" % n); continue
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    bad = 0
    for i in range(1024):
        off = struct.unpack("<h", H[4*i:4*i+2])[0]
        ln = H[4*i+3]
        if ln > 0 and off < 3:
            bad += 1
    print("  %-14s magic=%r 扇区=%d off<3=%d" % (n, bytes(raw[:3]), len(raw)//4096, bad))

print("=== 家区块 (-46,-36)=slot881 与 (-46,-35)=slot913 ===")
raw = open(os.path.join(S, "Region", "r.-2.-2.7rg"), "rb").read()
H = raw[4096:8192]
for i, tag in ((881, "(-46,-36) 家"), (913, "(-46,-35) 站位")):
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    n = len(zlib.decompressobj(-15).decompress(raw[s+16:s+16+dlen][8:]))
    print("  slot%d %s: off=%d len=%d dlen=%d 解出=%d" % (i, tag, off, ln, dlen, n))
