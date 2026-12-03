# -*- utf-8 -*-
"""把指定来源文件里的一个区块负载，graft 进目标地区文件（其余区块不动）。"""
import os, sys, struct, math, zlib, shutil, time, math as m

LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
SRC = os.path.join(Q, "r.-2.-2.7rg.good")      # 19:35
CX, CZ = -40, -48

def idx(cx, cz):
    lx = int(m.fmod(cx, 32)) + (31 if cx < 0 else 0)
    lz = int(m.fmod(cz, 32)) + (31 if cz < 0 else 0)
    return lz * 32 + lx

i = idx(CX, CZ)
def entry(raw):
    H = raw[4096:8192]
    return struct.unpack("<h", H[4*i:4*i+2])[0], H[4*i+3]

src = open(SRC, "rb").read()
soff, sln = entry(src)
s = soff * 4096
sdlen = struct.unpack("<i", src[s:s+4])[0]
payload = src[s + 16:s + 16 + sdlen]
print("来源(19:35) chunk记录 off=%d len=%d dlen=%d 解出=%d" % (soff, sln, sdlen, len(zlib.decompressobj(-15).decompress(payload[8:]))))

live = open(LIVE, "rb").read()
loff, lln = entry(live)
try:
    ls = loff * 4096
    ldlen = struct.unpack("<i", live[ls:ls+4])[0]
    ld = zlib.decompressobj(-15).decompress(live[ls+16:ls+16+ldlen][8:])
    print("当前档 chunk记录 off=%d len=%d dlen=%d 解出=%d" % (loff, lln, ldlen, len(ld)))
except Exception as e:
    print("当前档 chunk 解压失败:", e)

raw = bytearray(live)
end = len(raw) // 4096
need = int(math.ceil((sdlen + 16) / 4096.0))
record = bytearray(need * 4096)
struct.pack_into("<i", record, 0, sdlen)
record[12:16] = b"ttc\0"
record[16:16 + sdlen] = payload
raw.extend(record)
struct.pack_into("<h", raw, 4096 + 4 * i, end)
raw[4096 + 4 * i + 3] = need
if bytes(raw[:3]) != b"7rg":
    raw[0:4] = b"7rg" + bytes([1])

shutil.copyfile(LIVE, os.path.join(Q, "pre_graft_%s" % time.strftime("%H%M%S")))
open(LIVE, "wb").write(bytes(raw))
print("已 graft: chunk(-40,-48) -> off=%d len=%d；文件扇区 %d -> %d" % (end, need, end, end + need))

chk = open(LIVE, "rb").read()
print("复检 magic=%r 表项=(%d,%d)" % (bytes(chk[:4]),) + entry(chk))
s2 = entry(chk)[0] * 4096
d2 = struct.unpack("<i", chk[s2:s2+4])[0]
print("复检 dlen=%d 解出=%d" % (d2, len(zlib.decompressobj(-15).decompress(bytes(chk[s2+16:s2+16+d2])[8:]))))
