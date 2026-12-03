# -*- coding: utf-8 -*-
p = r"E:/Steam/steamapps/common/7 Days To Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
s = open(p, encoding="utf-8").read()
old_en = "Intro: trader buy price +10% and sell price +10% - you sell higher and also buy higher."
new_en = "Intro: traders sell to you 10% cheaper and buy your goods 10% higher (both directions improved)."
n_en = s.count(old_en)
old_zh = "【简介】商人收购价 +10%（出手更划算）而商店售价同样 +10%（买入更贵）"
new_zh = "【简介】商人买价 \u221210%（买入更便宜）、收购价 +10%（出手更值钱）"
n_zh = s.count(old_zh)
old_tw = "【簡介】商人收購價 +10%（出手更划算）而商店售價同樣 +10%（買入更貴）"
new_tw = "【簡介】商人買價 \u221210%（買入更便宜）、收購價 +10%（出手更值錢）"
n_tw = s.count(old_tw)
print("counts", n_en, n_zh, n_tw)
if n_en == 1 and n_zh == 1:
    s = s.replace(old_en, new_en).replace(old_zh, new_zh)
    if n_tw == 1:
        s = s.replace(old_tw, new_tw)
    open(p, "w", encoding="utf-8", newline="").write(s)
    print("PATCHED")
else:
    print("SKIP_NO_EXACT_MATCH")
# 复核
s2 = open(p, encoding="utf-8").read()
line = [l for l in s2.splitlines() if l.startswith("xin_event_barter_day_desc")][0]
print("NEWLINE=", line[:200])
print("COL_COUNT=", len(line.split(",")))
