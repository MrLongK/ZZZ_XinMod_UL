
# -*- coding: utf-8 -*-
# 忠实复刻：真实脚本 82-95（PRE 采集）+ 145-161（改前副本 + _pre_md5.txt）原文，
# hist_dest 指向临时目录（真实 backups / Config 都不写、不改）
import os, glob, shutil, hashlib, datetime, tempfile
SRC = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/_tools/backup_before_change.py"
L = open(SRC, encoding="utf-8").read().split("\n")
collect = "\n".join(L[81:95])    # 82-95
histblk = "\n".join(L[144:161])  # 145-161

def md5_file(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()
def nlines(p):
    return open(p, "rb").read().count(b"\n")

TMP = os.path.join(tempfile.gettempdir(), "fakehist")
shutil.rmtree(TMP, ignore_errors=True); os.makedirs(TMP, exist_ok=True)
g = {"os": os, "glob": glob, "shutil": shutil, "datetime": datetime,
     "md5_file": md5_file, "nlines": nlines,
     "MOD": r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config",
     "FORCE": ["Localization.txt","items.xml","item_modifiers.xml","buffs.xml","ui_display.xml",
               "loot.xml","traders.xml","entityclasses.xml","2_hub_hotkeys.xml"],
     "SMALL": 50*1024,
     "hist_dest": os.path.join(TMP, "20261115_0034_test"),
     "ts": datetime.datetime.now(), "label": "pre", "note": "_test"}
exec(compile(collect, "<collect>", "exec"), g)
print("采集文件数:", len(g["pre"]), "| 合计 %.2f MB" % (sum(x[2] for x in g["pre"])/1048576.0))
exec(compile(histblk, "<hist>", "exec"), g)
rows, dirp = g["rows"], g["hist_dest"]
print("落盘目录:", dirp)
print("目录内文件数:", len(os.listdir(dirp)))
print("PRE md5 == 副本 md5 全部一致:", all(r[1] == r[5] for r in rows))
print("_pre_md5.txt 头部:")
for ln in open(os.path.join(dirp, "_pre_md5.txt"), encoding="utf-8").read().split("\n")[:6]:
    print("   " + ln)
