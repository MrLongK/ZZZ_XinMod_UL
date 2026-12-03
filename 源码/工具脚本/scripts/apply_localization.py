#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 artifacts 的 Localization.csv（19 列）落盘进模组 Config\\Localization.txt
- 清理此前写入的 xin 前缀行（旧 7 列格式残留）
- 幂等：可重复跑，结果一致
- 备份到工作区 backups\\
用法: python apply_localization.py [--dry]
"""
import os, sys, io, shutil, datetime, re

WS  = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
SRC = os.path.join(WS, "artifacts", "xinEnchantBooks", "Localization.csv")
BK  = os.path.join(WS, "backups")

HEAD = ("Key,File,Type,UsedInMainMenu,NoTranslate,english,Context / Alternate Text,"
        "german,spanish,french,italian,japanese,koreana,polish,brazilian,russian,turkish,"
        "schinese,tchinese")

# 台子 / 残页（19 列；english=6, schinese=18, tchinese=19）
EXTRA = [
    ("xinEnchantTable",     "blocks", "Enchanting Table",  "附魔台"),
    ("xinEnchantTableDesc", "blocks", "A table that applies enchant books onto melee weapons.",
                                      "把附魔书装到近战武器上的台子。"),
    ("xinBook_Page",        "items",  "Enchant Page",      "附魔残页"),
    ("xinBook_PageDesc",    "items",  "Ten pages can be traded for one common enchant book.",
                                      "十张残页可换一本普通附魔书。"),
]

def build_rows():
    rows = []
    with io.open(SRC, encoding="utf-8") as f:
        lines = f.read().splitlines()
    for ln in lines[1:]:
        if not ln.strip():
            continue
        parts = ln.split(",")
        if len(parts) != 19:
            raise SystemExit("列数不是 19（%d）：%s" % (len(parts), ln[:60]))
        rows.append(ln)
    for k, f_, en, cn in EXTRA:
        e = [""] * 11
        rows.append(",".join([k, f_, "", "", "false", en] + e + [cn, cn]))
    return rows

def main():
    dry = "--dry" in sys.argv
    target = os.path.join(MOD, "Config", "Localization.txt")
    cur = io.open(target, encoding="utf-8-sig").read()
    lines = cur.replace("\r\n", "\n").split("\n")

    # 删掉此前的 xin 行（含旧 7 列残留）
    kept = [ln for ln in lines if ln and not ln.startswith("xin")]
    # 去掉我早先插入的注释标记行
    kept = [ln for ln in kept if not ln.startswith("# =====")]

    if kept[0].split(",")[0] != "Key":
        raise SystemExit("表头异常：" + kept[0][:60])
    hdr_cols = kept[0].split(",")
    if "schinese" not in hdr_cols:
        raise SystemExit("表头里没有 schinese 列")

    rows = build_rows()
    out = kept + rows
    text = "\n".join(out) + "\n"

    print("原有非 xin 行:", len(kept) - 1, "| 新增/重建 xin 行:", len(rows))
    if dry:
        print("[dry] 将写入", target)
        return

    os.makedirs(BK, exist_ok=True)
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    shutil.copy2(target, os.path.join(BK, "Localization.txt.bak_xinLoc_" + stamp))
    io.open(target, "w", encoding="utf-8", newline="\n").write(text)
    print("OK 写回", target, "| 总行数", len(out))

if __name__ == "__main__":
    main()
