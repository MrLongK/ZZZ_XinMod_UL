# -*- coding: utf-8 -*-
import shutil, os
for p in (r"D:\\", r"C:\\"):
    t = shutil.disk_usage(p)
    print("%s 总 %.1f GB 可用 %.1f GB" % (p, t.total / 2**30, t.free / 2**30))
AUTO = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\auto"
tot = 0
for root, dirs, files in os.walk(AUTO):
    for f in files:
        try:
            tot += os.path.getsize(os.path.join(root, f))
        except OSError:
            pass
print("backups\\auto 当前占用 %.1f MB" % (tot / 1048576.0))
