# -*- coding: utf-8 -*-
import os, zlib, struct, hashlib
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
def unp(pay):
    return zlib.decompressobj(-15).decompress(pay[8:])
def payload_at(raw, off):
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    return raw[s+16:s+16+dlen], dlen
live = open(os.path.join(Q, "r.-2.-2.7rg.LIVE2042_replaced"), "rb").read()
pay0, d0 = payload_at(live, 0)
try:
    out_live = unp(pay0)
    print("LIVE20:42 记录在 0 号扇区 dlen=%d ttc=%r 解出=%d md5=%s" % (d0, pay0[:4], len(out_live), hashlib.md5(out_live).hexdigest()[:12]))
except Exception as e:
    print("LIVE 解压失败", e)
    out_live = None

def get(p):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    i = 15 * 32 + 23
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    pay, dlen = payload_at(raw, off)
    return unp(pay)
v03 = get(os.path.join(r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy", "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_190308", "Region", "r.-2.-2.7rg"))
v35 = get(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1942_清理临时存档前\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg")
v55 = get(os.path.join(Q, "r.-2.-2.7rg.FIXED1955"))
print("19:03 解出=%d  19:35 解出=%d  19:55 解出=%d" % (len(v03), len(v35), len(v55)))

def firstdiff(a, b):
    n = min(len(a), len(b))
    for i in range(n):
        if a[i] != b[i]:
            return i
    return n
print("35 vs 55 首个差异字节偏移 =", firstdiff(v35, v55), "/ min len", min(len(v35), len(v55)))
print("03 vs 35 首个差异字节偏移 =", firstdiff(v03, v35), "/ min len", min(len(v03), len(v35)))
if out_live is not None:
    print("LIVE vs 35 首个差异 =", firstdiff(out_live, v35), " LIVE vs 55 首个差异 =", firstdiff(out_live, v55))
print("35 前 48 字节:", v35[:48].hex())
print("55 前 48 字节:", v55[:48].hex())
print("35 末 32 字节:", v35[-32:].hex())
print("55 末 32 字节:", v55[-32:].hex())