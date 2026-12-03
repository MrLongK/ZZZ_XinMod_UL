# -*- coding: utf-8 -*-
"""用昨天备份（My Game2 22:28）的三个区块负载 + 修魔数，装回 My Game3 当前档。"""
import os, struct, math, zlib, shutil, time, glob

B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
SRCD = os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game2__20261111_222824", "Region", "r.-2.-2.7rg")
LIVE = os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
SLOTS = [881, 878, 877]

def entry(raw, i):
    H = raw[4096:8192]
    return struct.unpack("<h", H[4 * i:4 * i + 2])[0], H[4 * i + 3]

src = open(SRCD, "rb").read()
live = open(LIVE, "rb").read()
bak = os.path.join(Q, "pre_yesterday_graft_%s" % time.strftime("%H%M%S"))
shutil.copyfile(LIVE, bak)
raw = bytearray(live)
end = len(raw) // 4096
for i in SLOTS:
    soff, sln = entry(src, i)
    if soff < 3 or sln <= 0:
        print("  slot%d 来源无数据" % i); continue
    s = soff * 4096
    sdlen = struct.unpack("<i", src[s:s + 4])[0]
    payload = src[s + 16:s + 16 + sdlen]
    need = int(math.ceil((sdlen + 16) / 4096.0))
    rec = bytearray(need * 4096)
    struct.pack_into("<i", rec, 0, sdlen)
    rec[12:16] = b"ttc\0"
    rec[16:16 + sdlen] = payload
    raw.extend(rec)
    struct.pack_into("<h", raw, 4096 + 4 * i, end)
    raw[4096 + 4 * i + 3] = need
    outn = len(zlib.decompressobj(-15).decompress(payload[8:]))
    print("  slot%d -> off=%d len=%d 解出=%d" % (i, end, need, outn))
    end += need
if bytes(raw[:3]) != b"7rg":
    old = bytes(raw[:4])
    raw[0:4] = b"7rg" + bytes([1])
    print("  魔数 %r -> 7rg" % old)
open(LIVE, "wb").write(bytes(raw))
print("完成，原档备份:", os.path.basename(bak), "扇区:", len(live)//4096, "->", len(raw)//4096)
chk = open(LIVE, "rb").read()
H = chk[4096:8192]
for i in SLOTS:
    off = struct.unpack("<h", H[4*i:4*i+2])[0]; ln = H[4*i+3]
    dlen = struct.unpack("<i", chk[off*4096:off*4096+4])[0]
    print("  复检 slot%d off=%d len=%d dlen=%d 解出=%d" % (i, off, ln, dlen, len(zlib.decompressobj(-15).decompress(chk[off*4096+16:off*4096+16+dlen][8:]))))
print("  magic=%r" % bytes(chk[:4]))
