
# -*- coding: utf-8 -*-
import os, shutil, hashlib, datetime
CACHE = r"C:/Users/Administrator/AppData/Roaming/7DaysToDie/UndeadLegacy/XmlCache"
QDIR = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/quarantine_xmlcache_20261115_0035"
LIVE_ITEMS = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
FILES = ["items.xml", "item_modifiers.xml", "ui_display.xml"]
EXPECT = {"items.xml": ("6518319f0c60bcf476abb7e1cda2b0fb", 9101431),
          "item_modifiers.xml": ("b77a8bebad91ef940b86c6411572764d", 2964179),
          "ui_display.xml": ("cff2c549c0f54c7b4be548179bc1c55c", 241016)}
def md5(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 20), b""):
            h.update(c)
    return h.hexdigest()
os.makedirs(QDIR, exist_ok=True)
rows = []
for n in FILES:
    src = os.path.join(CACHE, n); dst = os.path.join(QDIR, n)
    m, b = md5(src), os.path.getsize(src)
    print("[%s] 移动前: %s %d B（预期 %s %d B 一致: %s）" % (n, m, b, EXPECT[n][0], EXPECT[n][1], (m, b) == EXPECT[n]))
    shutil.move(src, dst)
    m2, b2 = md5(dst), os.path.getsize(dst)
    print("   移动后: 源已不存在=%s ; 隔离件 %s %d B ; md5 一致=%s" % (not os.path.exists(src), m2, b2, m2 == m))
    assert m2 == m and b2 == b
    rows.append((n, m, b))
with open(os.path.join(QDIR, "_md5.txt"), "w", encoding="utf-8") as f:
    f.write("# XmlCache 隔离（只移不删）%s\n" % datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S"))
    for n, m, b in rows:
        f.write("%-20s | %s | %8d B\n" % (n, m, b))
print("--- 隔离目录 ---")
print("  " + QDIR)
for f_ in sorted(os.listdir(QDIR)):
    p = os.path.join(QDIR, f_)
    print("   %-22s %8d B" % (f_, os.path.getsize(p)))
print("--- 剩余 XmlCache ---")
left = sorted(os.listdir(CACHE))
print("   共 %d 项；items.xml/item_modifiers.xml/ui_display.xml 是否已移走: %s"
      % (len(left), [n for n in FILES if n not in left]))
print("--- 卡 3 时序检查：Config\items.xml 现在 ---")
m3 = md5(LIVE_ITEMS); b3 = os.path.getsize(LIVE_ITEMS)
print("   现测 %s %d B mtime %s" % (m3, b3, datetime.datetime.fromtimestamp(os.path.getmtime(LIVE_ITEMS)).strftime("%Y-%m-%d %H:%M:%S")))
print("   与我卡 2 落盘值 52026c4eaa3ed3a4597cf185c2bd6440 / 248815 B 是否一致: %s" % (m3 == "52026c4eaa3ed3a4597cf185c2bd6440" and b3 == 248815))
