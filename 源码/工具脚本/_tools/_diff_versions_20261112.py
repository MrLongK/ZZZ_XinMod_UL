# -*- coding: utf-8 -*-
import os, glob, struct, zlib, math
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup"
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
S = 881
def load_chunk(reg):
    raw = open(reg, "rb").read()
    H = raw[4096:8192]
    off = struct.unpack("<h", H[4*S:4*S+2])[0]
    ln = H[4*S+3]
    if off < 3 or ln <= 0:
        return None
    s = off * 4096
    dlen = struct.unpack("<i", raw[s:s+4])[0]
    return zlib.decompressobj(-15).decompress(raw[s+16:s+16+dlen][8:])
mg2_0002 = os.path.join(B, "Juvupe Valley__My Game2__20261112_000244", "Region", "r.-2.-2.7rg")
mg2_1758 = os.path.join(B, "Juvupe Valley__My Game2__20261112_175821", "Region", "r.-2.-2.7rg")
mg3_1955 = os.path.join(B, "Juvupe Valley__My Game3__20261112_195534", "Region", "r.-2.-2.7rg")
mg3_2110 = os.path.join(B, "Juvupe Valley__My Game3__20261112_210935", "Region", "r.-2.-2.7rg")
mg3_2114 = os.path.join(B, "Juvupe Valley__My Game3__20261112_211446", "Region", "r.-2.-2.7rg")
vers = [("MG2 00:02", mg2_0002), ("MG2 17:58", mg2_1758), ("MG3 19:55", mg3_1955), ("MG3 21:09", mg3_2110), ("MG3 21:14", mg3_2114)]
data = {}
for tag, p in vers:
    d = load_chunk(p)
    data[tag] = d
    print("%-10s 解出=%s" % (tag, len(d) if d else None))
def cp(a, b):
    n = min(len(a), len(b))
    i = 0
    while i < n and a[i] == b[i]:
        i += 1
    j = 0
    while j < n - i and a[len(a)-1-j] == b[len(b)-1-j]:
        j += 1
    return i, j
pairs = [("MG3 19:55", "MG3 21:09"), ("MG2 00:02", "MG3 19:55"), ("MG2 00:02", "MG2 17:58")]
for x, y in pairs:
    a, b = data[x], data[y]
    if not a or not b:
        continue
    p_, s_ = cp(a, b)
    print("%s vs %s: 共同前缀=%d 共同后缀=%d (len %d vs %d)" % (x, y, p_, s_, len(a), len(b)))
print()
print("MG3 19:55 头 48:", data["MG3 19:55"][:48].hex())
print("MG3 21:09 头 48:", data["MG3 21:09"][:48].hex())
print("MG2 00:02 头 48:", data["MG2 00:02"][:48].hex())
print("MG3 19:55 尾 48:", data["MG3 19:55"][-48:].hex())
print("MG3 21:09 尾 48:", data["MG3 21:09"][-48:].hex())
print("MG2 00:02 尾 48:", data["MG2 00:02"][-48:].hex())