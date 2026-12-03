# -*- coding: utf-8 -*-
import struct, zlib
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
raw = open(LIVE, "rb").read()
print("文件: 扇区=%d magic=%r" % (len(raw)//4096, bytes(raw[:4])))
H = raw[4096:8192]
bad = 0
for i in range(1024):
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    if ln > 0 and off < 3:
        bad += 1
print("off<3 异常表项 =", bad)
for i in (881, 878, 877, 503, 913):
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    s = off*4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    try:
        n = len(zlib.decompressobj(-15).decompress(raw[s+16:s+16+dlen][8:]))
        st = "OK"
    except Exception as e:
        n = -1
        st = "FAIL %r" % e
    print("  slot%-4d off=%-5d len=%d dlen=%-6d 解出=%-6d %s" % (i, off, ln, dlen, n, st))