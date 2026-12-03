# -*- coding: utf-8 -*-
import os, zlib, struct, math, time
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
LIVE = os.path.join(B, "Saves", "Juvupe Valley", "My Game3", "Region", "r.-2.-2.7rg")
def idx(cx, cz):
    lx = int(math.fmod(cx, 32)) + (31 if cx < 0 else 0)
    lz = int(math.fmod(cz, 32)) + (31 if cz < 0 else 0)
    return lz * 32 + lx
def load(p):
    return open(p, "rb").read()
def entry(raw, i):
    H = raw[4096:8192]
    return struct.unpack("<h", H[4*i:4*i+2])[0], H[4*i+3]
def payload(p, cx, cz):
    raw = load(p)
    off, ln = entry(raw, idx(cx, cz))
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    return raw[s+16:s+16+dlen], off, ln
def un(pay):
    return zlib.decompressobj(-15).decompress(pay[8:])
# 当前存档整体健康检查
raw = load(LIVE)
print("NOW magic=%r sectors=%d" % (bytes(raw[:4]), len(raw)//4096))
bad = [(i % 32, i // 32) for i in range(1024) if (lambda e: e[1] > 0 and e[0] < 3)(entry(raw, i))]
print("NOW 表项 off<3 的区块数 =", len(bad), bad[:6])
v35 = un(payload(os.path.join(Q, "r.-2.-2.7rg.good"), -40, -48)[0])
v55 = un(payload(os.path.join(Q, "r.-2.-2.7rg.FIXED1955"), -40, -48)[0])
def cp(a, b, skip):
    n = min(len(a), len(b))
    i = skip
    while i < n and a[i] == b[i]:
        i += 1
    j = 0
    while j < n - i and a[len(a) - 1 - j] == b[len(b) - 1 - j]:
        j += 1
    return i, j
p, s = cp(v35, v55, 12)
print("chunk(-40,-48) 19:35 解出=%d / 19:55 解出=%d" % (len(v35), len(v55)))
print("共同前缀=%d 共同后缀=%d ⇒ 差异段长 %d vs %d" % (p, s, len(v35) - p - s, len(v55) - p - s))
print("19:35 前 64:", v35[:64].hex())
print("19:55 前 64:", v55[:64].hex())
print("19:35 差异起点附近:", v35[max(0,p-8):p+24].hex())
print("19:55 差异起点附近:", v55[max(0,p-8):p+24].hex())