# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.89 -> 2.13.90；README 随机事件段补「与商人任务一致」。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.90 任务委托改为走原版商人任务通道（选址/显示/容器均用原版），"
       "去掉自研选址与容器钉子")
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.89" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.90" />')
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

# README：在已有「到达后在补给箱里取样本；」后面补一句
lines = io.open(RD, "r", encoding="utf-8", newline="").read().split("\n")
hit = None
for i, s in enumerate(lines):
    if s.startswith("- **世界与任务**") and "到达后在补给箱里取样本" in s:
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到含「到达后在补给箱里取样本」的行")
row = lines[hit]
if "与商人任务的选址和显示完全一致" in row:
    print("SKIP: 已含该句")
else:
    anchor = "到达后在补给箱里取样本；"
    if row.count(anchor) != 1:
        sys.exit("ERR 锚点 %d" % row.count(anchor))
    row = row.replace(anchor, anchor + "与商人任务的选址和显示完全一致；", 1)
    lines[hit] = row
    io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))
    print("README: 已补「与商人任务的选址和显示完全一致」（L%d）" % (hit + 1))
