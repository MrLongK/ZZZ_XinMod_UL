
import hashlib, glob, os, datetime
G = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL"
p = G + "/_backup/02-001_Hub.dll.bak_20261115_004126"
raw = open(p, "rb").read()
print("Hub v2.7.0 旧件: %d B md5 %s" % (len(raw), hashlib.md5(raw).hexdigest()))
logs = sorted(glob.glob(r"C:/Temp/xin_*.log"), key=os.path.getmtime)
print("受控启动日志 %d 份：" % len(logs))
for l in logs:
    print("   %-28s %7d B  %s" % (os.path.basename(l), os.path.getsize(l),
          datetime.datetime.fromtimestamp(os.path.getmtime(l)).strftime("%H:%M")))
