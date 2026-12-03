# -*- coding: utf-8 -*-
"""ModInfo.xml 2.13.79 -> 2.13.80 + Description 追加本功能一句话；README 功能清单加一行（按行处理，避免破坏表格）。"""
import io, os, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
mi = os.path.join(MOD, "ModInfo.xml")
rd = os.path.join(MOD, "README.md")

ADD = ("；v2.13.80 商人悬停长按自动出售（商人交易界面长按热键 A 满 0.4 秒进入悬停模式，"
       "鼠标划到背包或腰带里哪个可卖格就整堆卖掉哪一格、松手立即退出；短按不足 0.4 秒保持原版行为不变；"
       "玩家锁定或收藏的槽、穿戴中与手持的装备、商人货架商品一律不卖；节奏与阈值见 3_trader_hoversell.cfg）")

if '"' in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------- ModInfo ----------
raw = io.open(mi, "r", encoding="utf-8", newline="").read()
old_ver = '<Version value="2.13.79" />'
if raw.count(old_ver) != 1:
    sys.exit("ERR: Version 行未唯一命中 %d" % raw.count(old_ver))
raw = raw.replace(old_ver, '<Version value="2.13.80" />')

anchor = "约 +58%）。适配 7 Days to Die V2.6"
if raw.count(anchor) != 1:
    sys.exit("ERR: Description 锚点未唯一命中 %d" % raw.count(anchor))
raw = raw.replace(anchor, "约 +58%" + ADD + "。适配 7 Days to Die V2.6")
io.open(mi, "w", encoding="utf-8", newline="").write(raw)
ET.parse(mi)
print("OK ModInfo.xml 解析通过 / Version=2.13.80 / Description 已追加")

# ---------- README ----------
lines = io.open(rd, "r", encoding="utf-8", newline="").read().split("\n")

# 1) 功能概览：商人与经济那一行
hit = None
for i, s in enumerate(lines):
    if s.startswith("- **商人与经济**") and "一键出售" in s:
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到「商人与经济」功能行")
if "悬停长按自动出售" in lines[hit]:
    print("SKIP README 功能行已存在")
else:
    lines[hit] = lines[hit].rstrip() + "、**悬停长按自动出售**（商人界面长按 `A` 满 0.4 秒进入悬停模式，鼠标划到背包或腰带里哪一格就把那一格整堆卖掉，松手立即退出；短按仍是原版行为；锁定或收藏的槽、穿戴中与手持的装备、商人货架商品都不卖）"
    print("OK README 功能概览已加")

# 2) 常用热键表：在该表最后一个 | 行之后插一行
h = None
for i, s in enumerate(lines):
    if s.strip() == "## 常用热键":
        h = i
        break
if h is None:
    sys.exit("ERR: 未找到「## 常用热键」")
last = None
for i in range(h + 1, len(lines)):
    s = lines[i].strip()
    if s.startswith("|"):
        last = i
    elif last is not None:
        break
if last is None:
    sys.exit("ERR: 热键表为空")
if any("悬停长按自动出售" in s for s in lines[h:last + 1]):
    print("SKIP README 热键表已存在")
else:
    lines.insert(last + 1, "| 商人悬停长按自动出售（长按进入悬停模式，划到哪格整堆卖哪格） | 长按 `A`（0.4s） | `3_trader_hoversell.cfg` 的「热键」/「长按秒数」/「出售间隔秒」 |")
    print("OK README 热键表已加行")

io.open(rd, "w", encoding="utf-8", newline="").write("\n".join(lines))
