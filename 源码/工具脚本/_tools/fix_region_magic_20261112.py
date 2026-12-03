# -*- coding: utf-8 -*-
"""修复 19:55 坏档的 4 字节文件头魔数，并装回存档（就地前先做结构断言）。"""
import os, struct, math, shutil, sys
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
C = os.path.join(Q, "r.-2.-2.7rg.CORRUPT_20261112")
OUT = os.path.join(Q, "r.-2.-2.7rg.FIXED1955")
SAVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
HOLD = os.path.join(Q, "r.-2.-2.7rg.LIVE2042_replaced")

def check(raw, tag):
    ok = True
    if raw[:3] != b"7rg":
        print("%s 魔数异常 %r" % (tag, raw[:4])); ok = False
    ver = raw[3]
    H = raw[4096:8192]
    ent, bad = 0, 0
    for i in range(1024):
        off = struct.unpack("<h", H[4*i:4*i+2])[0]
        ln = H[4*i+3]
        if ln <= 0:
            continue
        ent += 1
        s = off * 4096
        dlen = struct.unpack("<i", raw[s:s+4])[0] if s + 4 <= len(raw) else -1
        if off < 3 or dlen <= 0 or math.ceil((dlen+16)/4096.0) > ln or s + 16 + dlen > len(raw):
            bad += 1
    print("%s 版本=%d 扇区=%d 条目=%d 结构异常=%d" % (tag, ver, len(raw)//4096, ent, bad))
    return ok and ent == 1024 and bad == 0

raw = bytearray(open(C, "rb").read())
print("原始头: %r" % bytes(raw[:4]))
raw[0:4] = b"7rg" + bytes([1])
open(OUT, "wb").write(raw)
print("已写修复件:", OUT)
if not check(bytes(raw), "FIXED"):
    sys.exit("ABORT: 修复件结构校验未过，不装回")
# 关注 chunk (23,15)（反复被写到 0 号扇区的那个 chunk）
H = raw[4096:8192]
i = 15 * 32 + 23
off = struct.unpack("<h", H[4*i:4*i+2])[0]
ln = H[4*i+3]
s = off * 4096
dlen = struct.unpack("<i", raw[s:s+4])[0]
print("chunk(cx=23,cz=15) 位于 off=%d len=%d dlen=%d" % (off, ln, dlen))
if off < 3 or dlen <= 0:
    sys.exit("ABORT: 关键 chunk 表项异常，不装回")
raw_check = open(SAVE, "rb").read()
print("当前存档件头: %r 大小=%d" % (bytes(raw_check[:4]), len(raw_check)))
shutil.move(SAVE, HOLD)
shutil.copyfile(OUT, SAVE)
print("已装回:", SAVE)
print("旧件移出:", HOLD)
print("装回后校验:", check(open(SAVE, "rb").read(), "INSTALLED"))