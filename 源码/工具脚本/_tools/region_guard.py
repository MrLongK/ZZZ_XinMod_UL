# -*- coding: utf-8 -*-
"""区块档守卫：修文件魔数 + 把写在非法扇区(off<3)的区块记录搬回文件末尾。
用法：python _tools/region_guard.py [Region目录]
每次启动游戏前跑一次；发现异常先备份原件到 backups\region_fix_20261112\。"""
import os, sys, struct, math, shutil, time

REG = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Juvupe Valley\My Game3\Region"
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
if len(sys.argv) > 1:
    REG = sys.argv[1]

def fix_file(p):
    raw = bytearray(open(p, "rb").read())
    if len(raw) < 12288:
        return "过小跳过"
    events = []
    need_magic = bytes(raw[:3]) != b"7rg"
    H = raw[4096:8192]
    end = len(raw) // 4096
    for i in range(1024):
        off = struct.unpack("<h", H[4 * i:4 * i + 2])[0]
        ln = H[4 * i + 3]
        if ln <= 0 or off >= 3:
            continue
        start = off * 4096
        if start + 16 > len(raw):
            events.append("表项%d off=%d 越界，跳过" % (i, off))
            continue
        dlen = struct.unpack("<i", raw[start:start + 4])[0]
        magic = bytes(raw[start + 12:start + 16])
        if dlen <= 0 or magic != b"ttc\0":
            events.append("表项%d off=%d 记录不可信(dlen=%d magic=%r)，跳过" % (i, off, dlen, magic))
            continue
        need = int(math.ceil((dlen + 16) / 4096.0))
        copy = bytes(raw[start:start + need * 4096])
        if len(copy) < need * 4096:
            events.append("表项%d off=%d 记录不完整，跳过" % (i, off))
            continue
        raw.extend(copy)
        struct.pack_into("<h", raw, 4096 + 4 * i, end)
        raw[4096 + 4 * i + 3] = need
        events.append("表项%d off=%d -> off=%d len=%d" % (i, off, end, need))
        end += need
    if need_magic:
        old = bytes(raw[:4])
        raw[0:4] = b"7rg" + bytes([1])
        events.append("魔数 %r -> b'7rg\\x01'" % old)
    if events:
        stamp = time.strftime("%Y%m%d_%H%M%S")
        bak = os.path.join(BK, "guard_%s_%s" % (os.path.basename(p), stamp))
        shutil.copyfile(p, bak)
        open(p, "wb").write(bytes(raw))
        return "已修复%d项(原件%s): %s" % (len(events), os.path.basename(bak), " | ".join(events[:6]))
    return "正常"

print("Region:", REG)
for n in sorted(os.listdir(REG)):
    if not n.endswith(".7rg"):
        continue
    r = fix_file(os.path.join(REG, n))
    if r != "正常":
        print("  %-16s %s" % (n, r))
print("扫描完成")
