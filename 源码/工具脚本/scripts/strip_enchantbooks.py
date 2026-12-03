#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 xinEnchantBooks 从模组目录完整剥离（可逆）
- 先把"已装版本"完整存档到 artifacts\\xinEnchantBooks\\installed_20261110\\
- 再把 6 个 Config 还原到"零 xin 痕迹"的备份
- 最后移出 dll 与图标
用法: python strip_enchantbooks.py [--dry]
"""
import os, io, sys, shutil, datetime

WS   = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
MOD  = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
BK   = os.path.join(WS, "backups")
ARCH = os.path.join(WS, "artifacts", "xinEnchantBooks", "installed_20261110")

# 每个目标文件 → 还原源（已逐个核对：源文件 xin 痕迹必须为 0）
RESTORE = {
    "items.xml":        "items.xml.bak_xinEnch_20261110_215759",
    "buffs.xml":        "buffs.xml.bak_xinEnch_20261110_215759",
    "blocks.xml":       "blocks.xml.bak_xinExt_20261110_220050",
    "recipes.xml":      "recipes.xml.bak_xinExt_20261110_220050",
    "loot.xml":         "loot.xml.bak_xinExt_20261110_220050",
    "Localization.txt": "Localization.txt.bak_xinExt_20261110_220050",
}
MARK = ("xinBook_Ench", "xinEnchantTable", "xin_ench_", "xin_debuff_", "xinEnchPool", "xinBook_Page")

def traces(path):
    s = io.open(path, encoding="utf-8", errors="replace").read()
    return sum(s.count(m) for m in MARK)

def main():
    dry = "--dry" in sys.argv
    # 1) 自检：还原源必须无痕迹
    print("── 还原源自检 ──")
    for dst, src in RESTORE.items():
        p = os.path.join(BK, src)
        if not os.path.exists(p):
            raise SystemExit("备份缺失：" + src)
        t = traces(p)
        print("  %-18s ← %s | 痕迹 %d" % (dst, src, t))
        if t != 0:
            raise SystemExit("还原源本身含 xin 痕迹，拒绝继续：" + src)

    cur = os.path.join(MOD, "Config")
    moves = [("XinEnchantBooks.dll", os.path.join(MOD, "XinEnchantBooks.dll")),
             ("xinEnchBookIcon.png", os.path.join(MOD, "UIAtlases", "ItemIconAtlas", "xinEnchBookIcon.png"))]

    if dry:
        print("\n[dry] 将存档到：", ARCH)
        print("[dry] 将还原 %d 个 Config，并移出 %d 个产物" % (len(RESTORE), len(moves)))
        return

    # 2) 存档"已装版本"
    os.makedirs(os.path.join(ARCH, "Config"), exist_ok=True)
    for dst in RESTORE:
        shutil.copy2(os.path.join(cur, dst), os.path.join(ARCH, "Config", dst))
    for name, p in moves:
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(ARCH, name))
    print("\n已存档 ->", ARCH)

    # 3) 还原 Config
    for dst, src in RESTORE.items():
        shutil.copy2(os.path.join(BK, src), os.path.join(cur, dst))
        print("  还原", dst, "| 痕迹", traces(os.path.join(cur, dst)))

    # 4) 移出产物
    for name, p in moves:
        if os.path.exists(p):
            os.remove(p)
            print("  已移出", name)

    # 5) 终检
    print("\n── 剥离后终检 ──")
    leftover = [(d, traces(os.path.join(cur, d))) for d in RESTORE]
    bad = [x for x in leftover if x[1] != 0]
    print("  Config 残留痕迹文件：", bad if bad else "无 ✅")
    print("  dll 存在：", os.path.exists(os.path.join(MOD, "XinEnchantBooks.dll")))
    print("  图标存在：", os.path.exists(os.path.join(MOD, "UIAtlases", "ItemIconAtlas", "xinEnchBookIcon.png")))

if __name__ == "__main__":
    main()
