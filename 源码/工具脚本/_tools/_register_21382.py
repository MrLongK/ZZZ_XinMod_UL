# -*- coding: utf-8 -*-
"""收尾登记：ModInfo 2.13.81 -> 2.13.82 + Description 追加；README 两处玩家向补句。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.82 新增任务 POI 预生成 sleeper（06-012）；"
       "网络挂签收敛为领地内 7 类物品箱，背包不再显示挂签按钮")

if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.81" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.82" />')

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
print("  tail:", d["Description"][-120:])

# ---------------- README ----------------
lines = io.open(RD, "r", encoding="utf-8", newline="").read().split("\n")

# 1) 「世界与任务」行：加预生成僵尸
hit = None
for i, s in enumerate(lines):
    if s.startswith("- **世界与任务**"):
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到「世界与任务」行")
if "XinSleeperPreload" in lines[hit]:
    print("SKIP README 任务行已存在")
else:
    add = "、**任务 POI 预生成僵尸**（`06-012 XinSleeperPreload`）：接清除/群聚任务那刻就把 POI 里的卧倒僵尸提前摆好位置（仍是睡姿），不用等你走到每个屋子门口才逐个冒出来；进门才会被唤醒"
    lines[hit] = lines[hit].rstrip() + add
    print("README[世界与任务] 已追加")

# 2) 「建造与存储」行：仓库网络补一句按钮收敛
hit2 = None
for i, s in enumerate(lines):
    if s.startswith("- **建造与存储**") and "智能仓库网络" in s:
        hit2 = i
        break
if hit2 is None:
    sys.exit("ERR: 未找到「建造与存储」行")
if "背包不再显示" in lines[hit2]:
    print("SKIP README 存储行已存在")
else:
    old_frag = "智能仓库网络（一箱一签、一键倾倒、全库搜索）"
    if lines[hit2].count(old_frag) != 1:
        sys.exit("ERR: 存储行锚点 %d" % lines[hit2].count(old_frag))
    lines[hit2] = lines[hit2].replace(
        old_frag,
        old_frag + "（挂签按钮只在自己领地内的纸箱、铁箱、钢箱、钛箱及对应大型箱子上出现，背包里不再显示）")
    print("README[建造与存储] 已补句")

io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))

# 复核
after = io.open(RD, encoding="utf-8").read().split("\n")
for i in (hit, hit2):
    print("  L%d: %s" % (i + 1, after[i][:220]))
