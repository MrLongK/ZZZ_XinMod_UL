# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.86 -> 2.13.87；README 贩卖机段补「一次买完一批不再卡一下」。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = "；v2.13.87 贩卖机批量交付优化（03-004 v1.5.5），一次买满不再逐件写盘导致卡顿"
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.86" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.87" />')

tail = "。适配 7 Days to Die V2.6 + 亡灵遗产 Undead Legacy 2.7。"
if raw.count(tail) != 1:
    sys.exit("ERR tail anchor %d" % raw.count(tail))
raw = raw.replace(tail, ADD + tail)
io.open(MI, "w", encoding="utf-8", newline="").write(raw)
ET.parse(MI)
r = ET.parse(MI).getroot()
d = {c.tag: c.get("value") for c in r}
print("ModInfo: Version=%s  desc_len=%d  ascii_quote_in_desc=%s"
      % (d["Version"], len(d["Description"]), chr(34) in d["Description"]))

# ---------------- README ----------------
lines = io.open(RD, "r", encoding="utf-8", newline="").read().split("\n")
hit = None
for i, s in enumerate(lines):
    if "自动售货机" in s or "贩卖机" in s:
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到贩卖机相关行")
row = lines[hit]
add = "；一次买完一批不会再卡一下"
if "不会再卡一下" in row:
    print("SKIP: 已有该句")
else:
    lines[hit] = row.rstrip() + add
    print("README L%d 已追加：%s" % (hit + 1, add))
    io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))

after = io.open(RD, encoding="utf-8").read().split("\n")
print("L%d 尾部：%s" % (hit + 1, after[hit][-160:]))
