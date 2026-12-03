
# -*- coding: utf-8 -*-
# 忠实复刻：把真实脚本 183-201 行的轮换块原文取出，在 /tmp 沙箱里跑（真实 backups 一个字节都不碰）
import os, glob, shutil, hashlib, datetime, tempfile
SRC = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/_tools/backup_before_change.py"
lines = open(SRC, encoding="utf-8").read().split("\n")
block = "\n".join(lines[182:201])   # 183~201 行（1-based）
print("复刻的源码行（183-201）长度:", len(block), "字符")

FAKE = os.path.join(tempfile.gettempdir(), "fakebk_rot")
shutil.rmtree(FAKE, ignore_errors=True)
os.makedirs(FAKE, exist_ok=True)
for i in range(1, 10):                      # 9 个 snap_*（超过 KEEP=8 ⇒ 应删最旧 1 个）
    d = os.path.join(FAKE, "snap_20261115_000%d_a" % i, "ModConfig")
    os.makedirs(d, exist_ok=True)
    open(os.path.join(d, "Localization.txt"), "w").write("snap%d\n" % i)
p = os.path.join(FAKE, "snapP_20261115_0001_post", "ModConfig")   # snapP_ 必须永不删
os.makedirs(p, exist_ok=True); open(os.path.join(p, "Localization.txt"), "w").write("post\n")

def md5_file(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()
def dsize(p):
    t = 0
    for root, _, files in os.walk(p):
        for f in files:
            t += os.path.getsize(os.path.join(root, f))
    return t

g = {"os": os, "glob": glob, "shutil": shutil, "datetime": datetime, "md5_file": md5_file, "dsize": dsize,
     "BK": FAKE, "LOG": os.path.join(FAKE, "_snapshots.log"), "KEEP": 8}
exec(compile(block, "<rotation-block>", "exec"), g)

print("--- 沙箱 _snapshots.log 里的 DELETE 记账 ---")
print(open(g["LOG"], encoding="utf-8").read())
print("剩余 snap_*:", len(glob.glob(os.path.join(FAKE, "snap_*"))), "| 剩余 snapP_*:", len(glob.glob(os.path.join(FAKE, "snapP_*"))))
print("snapP 是否幸存:", os.path.isdir(os.path.join(FAKE, "snapP_20261115_0001_post")))
