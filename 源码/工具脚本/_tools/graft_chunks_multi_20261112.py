# -*- coding: utf-8 -*-
"""把 19:35 副本里指定的若干区块负载 graft 进当前地区文件（其余区块不动）。"""
import os, struct, math, zlib, shutil, time, sys
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
SRC = os.path.join(Q, "r.-2.-2.7rg.good")
try:
    SLOTS = [int(x) for x in sys.argv[1].split(",")] if len(sys.argv) > 1 else [881, 878, 877]
except ValueError:
    SLOTS = [881, 878, 877]
def entry(raw, i):
    H = raw[4096:8192]
    return struct.unpack("<h", H[4*i:4*i+2])[0], H[4*i+3]
def chunk_name(i):
    lx, lz = i % 32, i // 32
    cx = -64 if lx == 31 else -(63 - lx)
    cz = -64 if lz == 31 else -(63 - lz)
    return "(%d,%d)" % (cx, cz)
if not os.path.exists(SRC):
    sys.exit("来源缺失")
live = open(LIVE, "rb").read()
if bytes(live[:3]) != b"7rg":
    sys.exit("当前档魔数异常，先跑 region_guard")
raw = bytearray(live)
end = len(raw) // 4096
changed = 0
for i in SLOTS:
    sraw = open(SRC, "rb").read()
    soff, sln = entry(sraw, i)
    if soff < 3 or sln <= 0:
        print("  跳过 slot%d %s：来源无数据" % (i, chunk_name(i))); continue
    s = soff * 4096
    sdlen = struct.unpack("<i", sraw[s:s+4])[0]
    payload = sraw[s+16:s+16+sdlen]
    try:
        out = zlib.decompressobj(-15).decompress(payload[8:])
    except Exception as e:
        print("  跳过 slot%d %s：解压失败 %r" % (i, chunk_name(i), e)); continue
    need = int(math.ceil((sdlen + 16) / 4096.0))
    rec = bytearray(need * 4096)
    struct.pack_into("<i", rec, 0, sdlen)
    rec[12:16] = b"ttc\x00"
    rec[16:16 + sdlen] = payload
    raw.extend(rec)
    struct.pack_into("<h", raw, 4096 + 4 * i, end)
    raw[4096 + 4 * i + 3] = need
    print("  graft slot%d %s -> off=%d len=%d 解出=%d" % (i, chunk_name(i), end, need, len(out)))
    end += need
    changed += 1
if not changed:
    sys.exit("未发生任何移植")
stamp = time.strftime("%H%M%S")
bk = os.path.join(Q, "pre_graft_%s" % stamp)
open(bk, "wb").write(live)
if bytes(raw[:3]) != b"7rg":
    raw[0:4] = b"7rg" + bytes([1])
open(LIVE, "wb").write(bytes(raw))
print("完成：%d 个区块移植；原档备份 %s；文件扇区 %d -> %d" % (changed, os.path.basename(bk), len(live)//4096, len(raw)//4096))