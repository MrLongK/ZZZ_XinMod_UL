# -*- coding: utf-8 -*-
"""游戏数据定时备份：把存档槽的 Region / Player / 根目录小文件 + 模组 Config 快照一份。
默认每 30 分钟由 Windows 任务计划调用；保留最近 12 份滚动 + 每天 1 份（保留 7 天）。
用法：python _tools\auto_backup.py [--label 标签]
"""
import os, sys, shutil, time, glob, datetime

B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
SAVES = os.path.join(B, "Saves", "Juvupe Valley")
MODCONF = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
DEST = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\auto"
LOG = os.path.join(DEST, "_auto.log")
KEEP_ROLLING = 12
KEEP_DAILY = 7
SKIP_DIRS = {"ConfigsDump", "DynamicMeshes"}
KEEP_ROOT_EXT = {".json", ".dat", ".bin", ".xml", ".ttw", ".sft", ".nim", ".7dt", ".log"}

def log(msg):
    line = "%s  %s" % (datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S"), msg)
    print(line)
    os.makedirs(DEST, exist_ok=True)
    with open(LOG, "a", encoding="utf-8") as f:
        f.write(line + "\n")

def copytree(src, dst):
    total = 0
    for root, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        rel = os.path.relpath(root, src)
        out = dst if rel == "." else os.path.join(dst, rel)
        os.makedirs(out, exist_ok=True)
        for f in files:
            p = os.path.join(root, f)
            if rel == "." and os.path.splitext(f)[1].lower() not in KEEP_ROOT_EXT:
                continue
            try:
                shutil.copy2(p, os.path.join(out, f))
                total += os.path.getsize(p)
            except OSError as e:
                log("  跳过 %s (%s)" % (os.path.relpath(p, src), e))
    return total

def prune(dest_root):
    stamps = sorted(d for d in glob.glob(os.path.join(dest_root, "*")) if os.path.isdir(d) and os.path.basename(d)[:8].isdigit())
    kept_daily = {}
    for d in stamps:
        day = os.path.basename(d)[:8]
        kept_daily.setdefault(day, []).append(d)
    ordered_days = sorted(kept_daily.keys())
    for day in ordered_days[:-KEEP_DAILY]:
        for d in kept_daily.pop(day):
            shutil.rmtree(d, ignore_errors=True)
    rolling = [d for day in ordered_days for d in kept_daily.get(day, [])]
    for d in rolling[:-KEEP_ROLLING]:
        shutil.rmtree(d, ignore_errors=True)

def main():
    label = ""
    if "--label" in sys.argv:
        label = sys.argv[sys.argv.index("--label") + 1]
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M") + ("_" + label if label else "")
    os.makedirs(DEST, exist_ok=True)
    grand = 0
    slots = [d for d in sorted(glob.glob(os.path.join(SAVES, "*")))
             if os.path.isdir(d) and not os.path.basename(d).startswith("_")]
    if not slots:
        log("没有可备份的存档槽，退出"); return
    for slot in slots:
        name = os.path.basename(slot)
        dst = os.path.join(DEST, name, stamp)
        os.makedirs(dst, exist_ok=True)
        n = copytree(slot, dst)
        grand += n
        log("  槽 %-12s 备份 %d 文件/%.1f MB -> %s" % (name, len(os.listdir(dst)), n / 1048576.0, stamp))
    # 模组 Config
    cfgdst = os.path.join(DEST, "_ModConfig", stamp)
    shutil.copytree(MODCONF, cfgdst, dirs_exist_ok=True)
    log("  模组 Config -> %s" % os.path.basename(cfgdst))
    for slot in slots:
        prune(os.path.join(DEST, os.path.basename(slot)))
    log("完成：本次共 %.1f MB" % (grand / 1048576.0))

main()
