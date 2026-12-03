# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.88 -> 2.13.89；README 随机事件段补一句。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.89 任务委托补地图标记与容器生成（随机事件系统），到点即可搜到补给箱")
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.88" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.89" />')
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

# README：在「随机事件系统」后的括号里不方便插入，改为在「世界与任务」行里随机事件系统那段之后补一句
lines = io.open(RD, "r", encoding="utf-8", newline="").read().split("\n")
hit = None
for i, s in enumerate(lines):
    if s.startswith("- **世界与任务**") and "随机事件系统" in s:
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到含「随机事件系统」的行")

row = lines[hit]
anchor = "夜袭等；"
add = "委托会在地图上标出地点、到达后在补给箱里取样本；"
if "到达后在补给箱里取样本" in row:
    print("SKIP: 已含该句")
else:
    if row.count(anchor) != 1:
        sys.exit("ERR 锚点命中 %d" % row.count(anchor))
    row = row.replace(anchor, anchor + add, 1)
    lines[hit] = row
    io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))
    print("README: 已补一句（L%d）" % (hit + 1))

after = io.open(RD, encoding="utf-8").read().split("\n")
j = after[hit].find("随机事件系统")
print("  ", after[hit][j:j + 150])
