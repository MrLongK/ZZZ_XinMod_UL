# -*- coding: utf-8 -*-
"""把 Config/Localization.txt 里所有 xin_event_* 行的 english 列（第 6 列）改成中文（取 schinese 列），
使任何语言环境下玩家看到的随机事件文案都是中文。"""
p = r"E:/Steam/steamapps/common/7 Days To Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
lines = open(p, encoding="utf-8").read().splitlines()
out = []
changed = 0
skipped = 0
for ln in lines:
    if not ln.startswith("xin_event_"):
        out.append(ln)
        continue
    cols = ln.split(",")
    if len(cols) != 19:
        skipped += 1
        out.append(ln)
        continue
    zh = cols[17].strip()
    if not zh:
        out.append(ln)
        continue
    if cols[5] != zh:
        cols[5] = zh
        changed += 1
    out.append(",".join(cols))
open(p, "w", encoding="utf-8", newline="").write("\n".join(out) + "\n")
print("CHANGED_ROWS=", changed, "SKIPPED_BADCOLS=", skipped, "TOTAL_LINES=", len(out))
# 复核
cnt_cn = 0; cnt_en = 0
for ln in open(p, encoding="utf-8").read().splitlines():
    if not ln.startswith("xin_event_"): continue
    cols = ln.split(",")
    if len(cols) != 19: continue
    c6 = cols[5]
    if any('\u4e00' <= ch <= '\u9fff' for ch in c6): cnt_cn += 1
    elif c6: cnt_en += 1
print("english列=中文:", cnt_cn, " english列=仍英文:", cnt_en)
# 抽查两行
for key in ("xin_event_stamina_day_name", "xin_event_harvest_day_desc"):
    for ln in open(p, encoding="utf-8").read().splitlines():
        if ln.startswith(key + ","):
            print(key, "->", ln[:160])
            break
