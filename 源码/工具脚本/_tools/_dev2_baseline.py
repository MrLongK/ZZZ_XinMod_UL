
# -*- coding: utf-8 -*-
import os, shutil, hashlib, datetime
CFG = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config"
DST = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/_config_baseline_20261115_0030"
FILES = ["Localization.txt", "item_modifiers.xml", "ui_display.xml", "items.xml"]
os.makedirs(DST, exist_ok=True)
rows = []
for f in FILES:
    src = os.path.join(CFG, f); dst = os.path.join(DST, f)
    shutil.copy2(src, dst)
    raw = open(dst, "rb").read()
    lines = raw.decode("utf-8").count("\n")
    rows.append((f, hashlib.md5(raw).hexdigest(), len(raw), lines,
                 datetime.datetime.fromtimestamp(os.path.getmtime(src)).strftime("%Y-%m-%d %H:%M:%S")))
    assert hashlib.md5(open(src,"rb").read()).hexdigest() == rows[-1][1], "copy mismatch " + f
hdr = ("# 改后基线（2026-11-15 00:30 现场复制，非改前快照）\n"
       "# 用途：未来唯一可信的回滚/对比点；文件取自 live Config，逐件已与源 md5 比对一致\n"
       "# 字段：文件名 | md5 | 字节 | 行数(LF 计数) | 源 mtime\n")
out = [hdr]
for f, md5, b, l, m in rows:
    out.append("%-20s | %s | %8d B | %5d 行 | %s\n" % (f, md5, b, l, m))
open(os.path.join(DST, "_md5.txt"), "w", encoding="utf-8").write("".join(out))
print("DST:", DST)
for f, md5, b, l, m in rows:
    print(f"{f:20s} {md5} {b:8d} B {l:5d} lines  mtime {m}")
print("files in dir:", sorted(os.listdir(DST)))
print("dir size:", sum(os.path.getsize(os.path.join(DST,x)) for x in os.listdir(DST)))
