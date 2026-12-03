
import shutil, os
for p in ("C:\\", "D:\\", "E:\\"):
    try:
        t, u, f = shutil.disk_usage(p)
        print("%s 总 %.1f GB  已用 %.1f GB  剩余 %.2f GB (%.1f%%)" % (p, t/2**30, u/2**30, f/2**30, 100.0*f/t))
    except Exception as e:
        print(p, "ERR", e)
def dsize(p):
    t = 0
    for root, _, fs in os.walk(p):
        for x in fs:
            try: t += os.path.getsize(os.path.join(root, x))
            except OSError: pass
    return t
for p in (r"%APPDATA%\7DaysToDie\UndeadLegacy\Saves_AutoBackup".replace("%APPDATA%", os.environ.get("APPDATA","")),
          r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup",
          r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups"):
    if os.path.isdir(p):
        print("%-70s %.2f GB" % (p, dsize(p)/2**30))
