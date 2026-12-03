
import hashlib, glob, os
targets = glob.glob(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/**/06-020_XinCompass.dll", recursive=True)
print("找到 %d 份 Compass 副本：" % len(targets))
for p in sorted(targets):
    raw = open(p, "rb").read()
    print("  %-8d B  md5 %s  %s" % (len(raw), hashlib.md5(raw).hexdigest(), p.replace("D:/我的资料/Agent工作区/七日杀MOD制作工作区/", "")))
