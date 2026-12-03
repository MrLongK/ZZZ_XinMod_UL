# -*- coding: utf-8 -*-
"""给 19 条占位书加 CreativeMode=None（创造菜单不显示），只加属性行，不动条目集合与顺序。"""
import io, re, sys
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
NINETEEN = ["BeastSlayer","GiantSlayer","Dragonslayer","Density","HeavyBlow","PerfectStrike","Durability",
            "Combo","Charge","Berserk","Echo","NightWalker","BloodMoon","Dawn","HellInfusion","RainBaptism",
            "Thorns","FrostSpike","Rebound"]
names = ["xinMod_Ench_" + n for n in NINETEEN]

raw = io.open(MOD, "r", encoding="utf-8", newline="").read()
lines = raw.split("\r\n")

order_before = [re.search(r'name="([^"]+)"', l).group(1) for l in lines if "<item_modifier " in l]
if len(order_before) != 82:
    sys.exit("ABORT: 条目数 %d != 82" % len(order_before))

added = 0
out = []
i = 0
while i < len(lines):
    line = lines[i]
    out.append(line)
    m = re.search(r'<item_modifier name="([^"]+)"', line) if "<item_modifier " in line else None
    if m and m.group(1) in names:
        # 第一条 property 之前插入
        j = i + 1
        already = False
        while j < len(lines) and "</item_modifier>" not in lines[j]:
            if 'name="CreativeMode"' in lines[j]:
                already = True
                break
            j += 1
        if not already:
            out.append('\t\t<property name="CreativeMode" value="None"/>')
            added += 1
    i += 1

new_raw = "\r\n".join(out)
root = etree.fromstring(new_raw.encode("utf-8"))
order_after = [e.get("name") for e in root.xpath("//item_modifier")]
if order_after != order_before:
    sys.exit("ABORT: 条目顺序被改变")
if len(order_after) != 82:
    sys.exit("ABORT: 条数变化 %d" % len(order_after))
n_hide = sum(1 for e in root.xpath("//item_modifier[@name]") if e.get("name") in names
             and any(p.get("name") == "CreativeMode" for p in e.findall("property")))
print("插入 CreativeMode 的行数 = %d ; 19 条中已带 CreativeMode 的 = %d" % (added, n_hide))
if n_hide != 19:
    sys.exit("ABORT: 只有 %d 条被标记" % n_hide)
io.open(MOD, "w", encoding="utf-8", newline="").write(new_raw)
print("已写盘，文件行数 %d -> %d" % (len(lines), len(out)))
