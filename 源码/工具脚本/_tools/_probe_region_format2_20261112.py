# -*- coding: utf-8 -*-
import os, struct, hashlib
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
LIVE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"
files = {"CORRUPT": os.path.join(Q, "r.-2.-2.7rg.CORRUPT_20261112"), "OLD": os.path.join(Q, "r.-2.-2.7rg.good"), "LIVE": LIVE}
for tag, p in files.items():
    try:
        raw = open(p, "rb").read()
    except Exception as e:
        print(tag, "READ-FAIL", e); continue
    print("%-7s size=%d (sectors=%d) magic=%r  mtime=%s md5=%s" % (tag, len(raw), len(raw)//4096, raw[:4], __import__("time").strftime("%H:%M:%S", __import__("time").localtime(os.path.getmtime(p))), hashlib.md5(raw).hexdigest()[:10]))

raw = open(files["CORRUPT"], "rb").read()
H = raw[4096:8192]
ent = []
zero_len = []
for i in range(1024):
    off = struct.unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    if ln > 0:
        ent.append((off, ln, i % 32, i // 32))
        if off <= 0 or off < 3: zero_len.append((i % 32, i // 32, off, ln))
print("CORRUPT 有长度的条目=%d，其中 off<3 的=%d" % (len(ent), len(zero_len)))
print("off<3 条目:", zero_len[:8])
offs = sorted(e[0] for e in ent if e[0] >= 3)
print("最小 off=%s 最大 off=%s 条目数=%d 是否从3起连续铺满=%s" % (offs[0] if offs else None, offs[-1] if offs else None, len(offs), None))
cov = 0
for o, l, cx, cz in ent:
    if o >= 3: cov = max(cov, o + l)
print("数据覆盖到最后扇区=%d，文件扇区数=%d" % (cov, len(raw)//4096))
TS = raw[8192:12288]
vals = [struct.unpack("<I", TS[4*i:4*i+4])[0] for i in range(1024)]
print("时间戳头样本 max=%d 非零=%d" % (max(vals), sum(1 for v in vals if v)))
print("sector0 前 32 字节:", raw[:32].hex())
print("sector0 后 16 字节:", raw[4080:4096].hex())
print("location 头前 32 字节:", H[:32].hex())