# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.87 -> 2.13.88；README 新增「性能与工具」行（备份）。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.88 存档备份改为模组内周期备份并单独备份庇护所区块（07-001 v1.2.0），保留最近 10 次")
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.87" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.88" />')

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
if any(l.startswith("- **性能与工具**") for l in lines):
    print("SKIP: 已存在「性能与工具」行")
    sys.exit(0)

newline = ("- **性能与工具**：**存档自动备份**（`07-001 AutoBackup`）：每 30 分钟自动备份一次（仅游戏内），"
           "退出时再备份一次，每个存档保留最近 10 次；另外把土地征用块（领地石）范围内的区块文件单独备份一份，"
           "改 mod 把庇护所区块弄坏时可以单独还原（`7_AutoBackup.cfg` 可调间隔与份数）")

# 插在「生存辅助」行之后（找不到就插在「血月激励与宠物护卫」之前）
anchor = None
for i, l in enumerate(lines):
    if l.startswith("- **生存辅助**"):
        anchor = i
    elif l.startswith("- **血月激励与宠物护卫**") and anchor is None:
        anchor = i - 1
if anchor is None:
    sys.exit("ERR: 未找到插入锚点")

lines.insert(anchor + 1, newline)
io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))
print("README: 已插入「性能与工具」行（第 %d 行）" % (anchor + 2))

after = io.open(RD, encoding="utf-8").read().split("\n")
print("  ->", after[anchor + 1][:150])
