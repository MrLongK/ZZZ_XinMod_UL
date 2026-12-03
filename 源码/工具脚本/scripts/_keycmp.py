# -*- coding: utf-8 -*-
import re
src = open(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/Source/随机事件系统/XinRandomEvents.cs", encoding="utf-8").read()
keys = set(re.findall(r'"xin_event[^"]*"', src))
keys = {k.strip('"') for k in keys}
loc = {}
for line in open(r"E:/Steam/steamapps/common/7 Days To Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt", encoding="utf-8"):
    if line.startswith("xin_event"):
        loc[line.split(",")[0]] = line.rstrip("\n").split(",")
missing = sorted(k for k in keys if k not in loc)
print("SRC_KEYS=", len(keys), "LOC_KEYS=", len([k for k in loc]))
print("MISSING_IN_LOCALIZATION=", missing[:20])
# 统计 xin_event 行 english 列是否英文
eng_cn = 0; eng_en = 0
for k, cols in loc.items():
    if len(cols) < 19: continue
    col6 = cols[5]; col18 = cols[17]
    if col18 and col6 == col18: eng_cn += 1
    elif col6 and any(c.isascii() and c.isalpha() for c in col6) and not any('\u4e00' <= ch <= '\u9fff' for ch in col6): eng_en += 1
print("xin_event 行数=", len(loc), " english列=中文:", eng_cn, " english列=英文:", eng_en)
