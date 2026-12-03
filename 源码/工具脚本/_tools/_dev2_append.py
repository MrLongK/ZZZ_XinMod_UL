
dst = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/_spec_draft_20261115.md"
add = open(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/_tools/_dev2_append.txt", encoding="utf-8").read()
old = open(dst, "rb").read()
new = (old.decode("utf-8").rstrip("\n") + "\n" + add).encode("utf-8")
open(dst, "wb").write(new)
import hashlib
print("append 后 md5", hashlib.md5(new).hexdigest(), "bytes", len(new), "lines", new.decode('utf-8').count("\n"))
print("事实 4/5/6 命中:", [k for k in ["事实 4", "事实 5", "事实 6"] if k in new.decode("utf-8")])
