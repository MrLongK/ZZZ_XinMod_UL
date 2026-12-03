# -*- coding: utf-8 -*-
r"""改动前的强制快照：玩家存档 + 地图存档 + UL XmlCache + 模组 Config。

用法：python 源码\\工具脚本\\_tools\\backup_before_change.py [--note 说明] [--label pre|post] [--dry-run]
  --label pre （默认）→ 大件快照名 snap_<ts>，参与 KEEP 轮换
  --label post         → 大件快照名 snapP_<ts>，永不被轮换删除
  --dry-run            → 只打印将要做什么（含 PRE md5 表与轮换名单），不建目录、不 copytree、不 rmtree、不写日志

2026-11-15 修订（卡 FIX-BACKUP，依据 qa-auditor 审计 + 实测定因）：
  ① Config 的"改前副本"另存 backups\_confighistory\<ts>_<note>\ —— 不进 snap_*、不参与任何轮换、永不被删；
     （原先 Config 只随 snap_* 走，KEEP=4 轮换把唯一含 Localization 改前件的 0012 快照静默 rmtree 了）
  ② 开头先算 PRE md5 并落档（_pre_md5.txt + _snapshots.log 的 PRE 行 + 控制台表格），事后可证"这是改前"；
  ③ KEEP 4 → 8；rmtree 之前把被删目录里 Config 的 md5 写成 DELETE 行进 _snapshots.log（原先只 print、无痕）；
  ④ --label post → snapP_ 前缀，永不被轮换；
  ⑤ 目录名精确到秒，同名自动加 _2/_3 后缀，不再 dirs_exist_ok 并入旧目录。
"""
import os, sys, shutil, datetime, glob, hashlib

APP  = os.path.expandvars(r"%APPDATA%\7DaysToDie")
UL   = os.path.join(APP, "UndeadLegacy")
MOD  = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
WORK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
BK   = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\其他文件\备份\backups"
HIST = os.path.join(BK, "_confighistory")
LOG  = os.path.join(BK, "_snapshots.log")
KEEP = 8
SMALL = 50 * 1024

# 进 _confighistory 的固定名单（这些大文件也要留，故不受 SMALL 限制）
FORCE = ["Localization.txt", "items.xml", "item_modifiers.xml", "buffs.xml", "ui_display.xml",
         "loot.xml", "traders.xml", "entityclasses.xml", "2_hub_hotkeys.xml"]


def md5_file(p):
    h = hashlib.md5()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def nlines(p):
    try:
        return open(p, "rb").read().count(b"\n")
    except OSError:
        return -1


def dsize(p):
    t = 0
    for root, _, files in os.walk(p):
        for f in files:
            try:
                t += os.path.getsize(os.path.join(root, f))
            except OSError:
                pass
    return t


def unique_dir(base):
    """同名目录已存在时加 _2/_3 后缀，绝不并入旧目录。"""
    cand, i = base, 1
    while os.path.exists(cand):
        i += 1
        cand = "%s_%d" % (base, i)
    return cand


note = ""
if "--note" in sys.argv:
    note = "_" + sys.argv[sys.argv.index("--note") + 1].replace(" ", "")
label = "post" if (("--label" in sys.argv) and (sys.argv[sys.argv.index("--label") + 1].lower() == "post")) else "pre"
dry = "--dry-run" in sys.argv

ts = datetime.datetime.now()
stamp = ts.strftime("%Y%m%d_%H%M%S")
prefix = "snapP_" if label == "post" else "snap_"
dest = unique_dir(os.path.join(BK, prefix + stamp + note))
hist_dest = unique_dir(os.path.join(HIST, stamp + note))

# ── 1. 先算 PRE md5（只读，发生在任何拷贝之前）────────────────────────────
cfg_files = []
for name in FORCE:
    p = os.path.join(MOD, name)
    if os.path.isfile(p):
        cfg_files.append(p)
for p in sorted(glob.glob(os.path.join(MOD, "*.xml")) + glob.glob(os.path.join(MOD, "*.txt"))):
    if os.path.isfile(p) and os.path.getsize(p) < SMALL and p not in cfg_files:
        cfg_files.append(p)

pre = []
for p in cfg_files:
    st = os.stat(p)
    pre.append((os.path.basename(p), md5_file(p), st.st_size, nlines(p),
                datetime.datetime.fromtimestamp(st.st_mtime).strftime("%Y-%m-%d %H:%M:%S")))

srcs = [("Saves", os.path.join(UL, "Saves")),
        ("GeneratedWorlds", os.path.join(UL, "GeneratedWorlds")),
        ("XmlCache", os.path.join(UL, "XmlCache")),
        ("ModConfig", MOD)]

print("=" * 78)
print("备份脚本 %s  label=%s  dry-run=%s" % (ts.strftime("%Y-%m-%d %H:%M:%S"), label, dry))
print("  大件快照目标: %s" % dest)
print("  改前副本目标: %s（永不轮换）" % hist_dest)
print("=" * 78)
print("PRE md5 表（%d 个文件，来自 live Config，拷贝前已固算）:" % len(pre))
for name, m, b, l, mt in pre:
    print("  PRE %s  %s  %8d B  %5d lines  %s" % (m, name.ljust(24), b, l, mt))
print("  PRE 合计: %.2f MB" % (sum(x[2] for x in pre) / 1048576.0))

# ── 2. 计划输出（dry-run 到此为止）──────────────────────────────────────
print("-" * 78)
print("大件快照将复制:")
for name, src in srcs:
    if not os.path.isdir(src):
        print("  %-16s SKIP(不存在)  %s" % (name, src))
    else:
        print("  %-16s %8.1f MB  <- %s" % (name, dsize(src) / 1048576.0, src))

if os.path.isdir(HIST):
    old_hist = sorted(glob.glob(os.path.join(HIST, "*")))
else:
    old_hist = []
print("_confighistory 现有 %d 份（本轮不删任何一份）" % len(old_hist))

snaps_pre = sorted(glob.glob(os.path.join(BK, "snap_*")), key=lambda p: os.path.basename(p))
snaps_post = sorted(glob.glob(os.path.join(BK, "snapP_*")), key=lambda p: os.path.basename(p))
cand = sorted(set(snaps_pre) | ({dest} if label == "pre" else set()), key=lambda p: os.path.basename(p))
will_del = cand[:-KEEP]
print("现存 snap_* %d 份 / snapP_* %d 份（KEEP=%d，snapP_ 永不删）" % (len(snaps_pre), len(snaps_post), KEEP))
if will_del:
    print("轮换将删除（dry-run 不执行）:")
    for p in will_del:
        print("  DELETE %s  (%.1f MB)" % (os.path.basename(p), dsize(p) / 1048576.0))
else:
    print("轮换将删除: 无（本次不触发）")

if dry:
    print("-" * 78)
    print("DRY-RUN：以上均为计划，未建目录、未 copytree、未 rmtree、未写 %s" % LOG)
    sys.exit(0)

# ── 3. 写改前副本（永不轮换）────────────────────────────────────────────
os.makedirs(hist_dest, exist_ok=True)
rows = []
for name, m, b, l, mt in pre:
    src = os.path.join(MOD, name)
    dst = os.path.join(hist_dest, name)
    shutil.copy2(src, dst)
    m2 = md5_file(dst)
    if m2 != m:
        print("  [WARN] 拷贝期间文件被改动: %s  %s -> %s" % (name, m, m2))
    rows.append((name, m, b, l, mt, m2))
with open(os.path.join(hist_dest, "_pre_md5.txt"), "w", encoding="utf-8") as f:
    f.write("# PRE 改前基线 %s  label=%s  note=%s\n" % (ts.strftime("%Y-%m-%d %H:%M:%S"), label, note.strip("_") or "-")
            + "# 字段：文件名 | PRE md5 | 字节 | 行数 | 源 mtime | 副本 md5\n"
            + "# 本目录永不参与轮换、永不被删除（卡 FIX-BACKUP 2026-11-15）\n")
    for name, m, b, l, mt, m2 in rows:
        f.write("%-24s | %s | %8d B | %5d lines | %s | %s\n" % (name, m, b, l, mt, m2))

# ── 4. 大件快照 ─────────────────────────────────────────────────────────
report = []
for name, src in srcs:
    if not os.path.isdir(src):
        report.append("%-24s SKIP(不存在)" % name)
        continue
    dst = os.path.join(dest, name)
    shutil.copytree(src, dst, dirs_exist_ok=True)
    report.append("%-24s %8.1f MB  <- %s" % (name, dsize(src) / 1048576.0, src))

total = dsize(dest)
with open(LOG, "a", encoding="utf-8") as f:
    f.write("%s  %s  %.1f MB  label=%s%s\n" % (ts.strftime("%Y-%m-%d %H:%M:%S"), dest, total / 1048576.0, label,
                                               "  (dry-run 未执行)" if dry else ""))
    for r in report:
        f.write("    " + r + "\n")
    f.write("    ConfigHistory  %s  %.2f MB\n" % (hist_dest, sum(x[2] for x in pre) / 1048576.0))
    for name, m, b, l, mt, m2 in rows:
        f.write("    PRE  %s  %s  %8d B  %5d lines  %s\n" % (m, name.ljust(24), b, l, mt))

# ── 5. 轮换（只轮 snap_*，snapP_* 与 _confighistory 永不删）───────────────
snaps = sorted(glob.glob(os.path.join(BK, "snap_*")), key=lambda p: os.path.basename(p))
victims = snaps[:-KEEP]
for old in victims:
    cfg_dir = os.path.join(old, "ModConfig")
    md5s = []
    if os.path.isdir(cfg_dir):
        for p in sorted(glob.glob(os.path.join(cfg_dir, "*"))):
            if os.path.isfile(p):
                try:
                    md5s.append((os.path.basename(p), md5_file(p)))
                except OSError:
                    pass
    with open(LOG, "a", encoding="utf-8") as f:
        f.write("%s  DELETE  %s  (%.1f MB)\n" % (datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
                                                   old, dsize(old) / 1048576.0))
        for n, m in md5s:
            f.write("    DEL_CONFIG  %s  %s\n" % (m, n))
    shutil.rmtree(old, ignore_errors=True)
    print("已清理旧快照（已记账）:", os.path.basename(old))

print("-" * 78)
print("快照目录:", dest)
print("改前副本:", hist_dest)
print("总大小: %.1f MB" % (total / 1048576.0))
for r in report:
    print(r)
print("现存 snap_*:", [os.path.basename(p) for p in glob.glob(os.path.join(BK, "snap_*"))])
print("现存 snapP_*:", [os.path.basename(p) for p in glob.glob(os.path.join(BK, "snapP_*"))])
print("_confighistory 共 %d 份" % len(glob.glob(os.path.join(HIST, "*"))))
