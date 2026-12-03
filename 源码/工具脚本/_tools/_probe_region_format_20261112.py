# -*- coding: utf-8 -*-
import os, struct, hashlib
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
CORRUPT = os.path.join(Q, "r.-2.-2.7rg.CORRUPT_20261112")
OLD = os.path.join(Q, "r.-2.-2.7rg.good")

def readloc(p):
    raw = open(p, "rb").read()
    H = raw[4096:4096+4096]
    out = {}
    for i in range(1024):
        cx, cz = i % 32, i // 32
        off, ln = struct.unpack("<hB", H[4*i:4*i+2] + H[4*i+3:4*i+4])
        if off > 0 and ln > 0:
            out[(cx, cz)] = (off, ln)
    return raw, out

raw_c, loc_c = readloc(CORRUPT)
raw_o, loc_o = readloc(OLD)
print("CORRUPT size=%d magic=%r ver=%r chunks=%d" % (len(raw_c), raw_c[:3], raw_c[3:4], len(loc_c)))
print("OLD     size=%d magic=%r ver=%r chunks=%d" % (len(raw_o), raw_o[:3], raw_o[3:4], len(loc_o)))
print("chunks only in CORRUPT:", sorted(set(loc_c)-set(loc_o))[:12])
print("chunks only in OLD    :", sorted(set(loc_o)-set(loc_c))[:12])

def payload(raw, off):
    start = off * 4096
    ln = struct.unpack("<i", raw[start:start+4])[0]
    return raw[start:start+4+16*0+8], ln, raw[start:start+16], raw[start+16:start+16+ln] if ln>0 else b""

# 取两个文件里都存在的同一 chunk，比较 payload 是否相同 / 坐标是否可在 payload 头部找到
same = sorted(set(loc_c) & set(loc_o))[0]
for tag, raw, loc in (("CORRUPT", raw_c, loc_c), ("OLD", raw_o, loc_o)):
    off, ln_s = loc[same]
    head = raw[off*4096:off*4096+16]
    dlen = struct.unpack("<i", head[:4])[0]
    print("%-8s chunk=%s off=%d sectors=%d head16=%s dataLen=%d" % (tag, same, off, ln_s, head.hex(), dlen))

# 结构自检：按 location 表遍历，看 payload 是否越界/长度是否合理
def scan(raw, loc, tag):
    bad = 0; tot = 0
    for k, (off, ln_s) in loc.items():
        tot += 1
        s = off*4096
        if s+16 > len(raw): bad += 1; continue
        dlen = struct.unpack("<i", raw[s:s+4])[0]
        if dlen <= 0 or 16+dlen > ln_s*4096 or s+16+dlen > len(raw):
            bad += 1
    print("%-8s 记录数=%d 长度异常/越界=%d" % (tag, tot, bad))
scan(raw_c, loc_c, "CORRUPT")
scan(raw_o, loc_o, "OLD")

# 同 chunk 内容差异统计
diff = [k for k in (set(loc_c) & set(loc_o)) if raw_c[loc_c[k][0]*4096:loc_c[k][0]*4096+loc_c[k][1]*4096] != raw_o[loc_o[k][0]*4096:loc_o[k][0]*4096+loc_o[k][1]*4096]]
print("两版都有的 chunk = %d，其中内容不同 = %d" % (len(set(loc_c) & set(loc_o)), len(diff)))
print("不同的 chunk 前 20 个:", diff[:20])