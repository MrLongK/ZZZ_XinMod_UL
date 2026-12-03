# -*- coding: utf-8 -*-
import os, struct, math
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
C = os.path.join(Q, "r.-2.-2.7rg.CORRUPT_20261112")
L = os.path.join(Q, "r.-2.-2.7rg.good")
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
def analyze(p, tag):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    bad = []
    lens = {}
    for i in range(1024):
        off = struct.unpack("<h", H[4*i:4*i+2])[0]
        ln = H[4*i+3]
        if ln <= 0:
            continue
        lens[ln] = lens.get(ln, 0) + 1
        s = off * 4096
        dlen = struct.unpack("<i", raw[s:s+4])[0] if s + 4 <= len(raw) else -1
        need = math.ceil((dlen + 16) / 4096) if dlen > 0 else -1
        if off < 3 or dlen <= 0 or need != ln:
            bad.append((i % 32, i // 32, off, ln, dlen, need))
    print("%-10s sectors=%d 长度分布=%s 不一致=%d" % (tag, len(raw)//4096, sorted(lens.items()), len(bad)))
    for b in bad[:6]:
        print("    BAD cx=%d cz=%d off=%d len=%d dlen=%d need=%d" % b)
analyze(C, "CORRUPT1955")
analyze(L, "OLD1935")
analyze(LIVE, "LIVE2042")