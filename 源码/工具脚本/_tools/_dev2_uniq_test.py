
import os, shutil, tempfile
SRC = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/_tools/backup_before_change.py"
L = open(SRC, encoding="utf-8").read().split("\n")
fn = "\n".join(L[59:66])   # 60-66 def unique_dir ... return cand
T = os.path.join(tempfile.gettempdir(), "uniqtest"); shutil.rmtree(T, ignore_errors=True); os.makedirs(T)
g = {"os": os}
exec(compile(fn, "<unique_dir>", "exec"), g)
base = os.path.join(T, "20261115_0034_x")
print("首次:", os.path.basename(g["unique_dir"](base)))
os.makedirs(base)
print("同名已存在:", os.path.basename(g["unique_dir"](base)))
os.makedirs(base + "_2")
print("再同名:", os.path.basename(g["unique_dir"](base)))
