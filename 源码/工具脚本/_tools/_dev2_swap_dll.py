
# -*- coding: utf-8 -*-
import os, shutil, hashlib
MOD = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL"
STAMP = ".bak_20261115_0035"
PAIRS = [
    ("02-001_Hub.dll", "f5dc21ef1ec8e0da56f35f89d5f30a9f", 156672),
    ("06-020_XinCompass.dll", "d33f970b46dab44acb0dbd45dbff2ce6", 46592),
]
def md5(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 20), b""):
            h.update(c)
    return h.hexdigest()

for name, expect, expect_bytes in PAIRS:
    dll = os.path.join(MOD, name)
    new = dll + ".new"
    m_dll, b_dll = md5(dll), os.path.getsize(dll)
    print("[%s] 落位前 .dll: %s %d B" % (name, m_dll, b_dll))
    if not os.path.exists(new):
        print("  !! .new 不存在，跳过"); continue
    m_new, b_new = md5(new), os.path.getsize(new)
    print("  .new: %s %d B" % (m_new, b_new))
    assert b_new == expect_bytes and m_new == expect, "new 件与预期不符"
    bak = dll + STAMP
    shutil.copy2(dll, bak)
    print("  已备份旧件 -> %s  (md5 %s / %d B)" % (os.path.basename(bak), md5(bak), os.path.getsize(bak)))
    shutil.copy2(new, dll)
    os.remove(new)
    m_after, b_after = md5(dll), os.path.getsize(dll)
    print("  落位后 .dll: %s %d B  <- 与预期一致: %s ; .new 已删除: %s"
          % (m_after, b_after, m_after == expect, not os.path.exists(new)))
    assert m_after == expect and b_after == expect_bytes

print("--- 目录复核 ---")
for name, _, _ in PAIRS:
    for suf in ["", STAMP, ".new"]:
        p = os.path.join(MOD, name + suf)
        print("  %-52s %s" % (name + suf, ("%d B  md5 %s" % (os.path.getsize(p), md5(p))) if os.path.exists(p) else "不存在"))
print("--- 遗留只记录不处理 ---")
p = os.path.join(MOD, "plugins", "XinBloodMoonCareer.dll.new")
import datetime
print("  plugins/XinBloodMoonCareer.dll.new: %d B  md5 %s  mtime %s" % (
    os.path.getsize(p), md5(p),
    datetime.datetime.fromtimestamp(os.path.getmtime(p)).strftime("%Y-%m-%d %H:%M:%S")))
