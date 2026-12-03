# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.85 -> 2.13.86；README 商人那段的 2 天改 30 天 + 自动放宽说明。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.86 商人任务冷却延长至 30 天并加防空回退（06-004 v1.2.0），"
       "任务重置后不再反复给同一批地点")
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.85" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.86" />')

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
    if s.startswith("- **世界与任务**") and "商人任务冷却器" in s:
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到含「商人任务冷却器」的行")

row = lines[hit]
old1 = "默认半径 150m / 2 天"
if row.count(old1) == 1:
    row = row.replace(old1, "默认半径 150m / 30 天")
    print("README: 商人冷却 2 天 -> 30 天")
else:
    print("WARN: 未找到「默认半径 150m / 2 天」，现值为：")
    j = row.find("商人任务冷却器")
    print("   ", row[j:j + 120])

old2 = "`QuestCooldown.cfg` 可调）"
if row.count(old2) >= 1:
    row = row.replace(old2, "`QuestCooldown.cfg` 可调；同一个地点 30 天内不会再派单，任务太少时自动放宽）", 1)
    print("README: 已补「同一个地点 30 天内不会再派单（任务太少时自动放宽）」")
elif "任务太少时自动放宽" in row:
    print("SKIP: 已含自动放宽说明")
else:
    print("WARN: 未找到可追加位置")

lines[hit] = row
io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))

after = io.open(RD, encoding="utf-8").read().split("\n")
j = after[hit].find("商人任务冷却器")
print("README L%d 商人段：%s" % (hit + 1, after[hit][j:j + 200]))
