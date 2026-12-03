# -*- coding: utf-8 -*-
import io, csv
LOC = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"
lines = io.open(LOC, "r", encoding="utf-8", newline="").read().split("\n")
rows = {}
for l in lines:
    if not l or not l.startswith("xinMod_Ench_"):
        continue
    r = list(csv.reader([l]))
    if r and len(r[0]) >= 19:
        rows[r[0][0]] = (r[0][17], r[0][18])
NINETEEN = ["BeastSlayer","GiantSlayer","Dragonslayer","Density","HeavyBlow","PerfectStrike","Durability",
            "Combo","Charge","Berserk","Echo","NightWalker","BloodMoon","Dawn","HellInfusion","RainBaptism",
            "Thorns","FrostSpike","Rebound"]
miss = []
for n in NINETEEN:
    k = "xinMod_Ench_" + n
    if k not in rows or (k + "Desc") not in rows:
        miss.append(n)
print("19 条占位书的本地化键缺失 = %d %s" % (len(miss), miss[:8]))
print("8 本类型改造描述复核：")
for n in ["Guard","Nimble","Lightweight","Immortal","Loot","Scavenger","WildLore","Might"]:
    k = "xinMod_Ench_" + n + "Desc"
    zh = rows.get(k, ("", ""))[0]
    tail = zh[-12:] if zh else "(缺失)"
    print("  %-12s ... %s" % (n, tail))
