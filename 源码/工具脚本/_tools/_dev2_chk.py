
import os, glob
print("=== s_dropRect 出现处 ===")
for p in glob.glob(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/Source/**/StorageNetUi.cs", recursive=True):
    for i, ln in enumerate(open(p, encoding="utf-8").read().split("\n"), 1):
        if "s_dropRect" in ln or "s_searchRect" in ln or "s_tagRect" in ln:
            print("  %s:%d %s" % (os.path.basename(p), i, ln.strip()))
print("=== ps1 BOM 检查 ===")
for p in glob.glob(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/Source/**/*.ps1", recursive=True):
    b = open(p, "rb").read(3)
    print("  %-60s BOM=%s  first=%r" % (p.replace("D:/我的资料/Agent工作区/七日杀MOD制作工作区/", ""), b == b"\xef\xbb\xbf", b))
