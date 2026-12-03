# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.82 -> 2.13.83 + Description 追加；README「世界与任务」行追加玩家向描述。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD = ("；v2.13.83 新增任务 POI 激活目标守卫（06-013），"
       "修掉失效坐标上每秒空引用与激活类任务目标卡死")
if chr(34) in ADD:
    sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.82" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.83" />')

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
print("  tail:", d["Description"][-150:])

# ---------------- README ----------------
lines = io.open(RD, "r", encoding="utf-8", newline="").read().split("\n")
hit = None
for i, s in enumerate(lines):
    if s.startswith("- **世界与任务**"):
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到「世界与任务」行")

if "XinQuestPoiGuard" in lines[hit]:
    print("SKIP: 该行已含 06-013")
else:
    add = ("、**任务 POI 守卫**（`06-013 XinQuestPoiGuard`）：接「恢复电力 / 激活方块」这类任务时，"
           "如果任务地点已经不存在，不会再每秒报错、也不会让任务目标卡死，"
           "会按「没有需要激活的方块」正常放行")
    lines[hit] = lines[hit].rstrip() + add
    print("README[世界与任务] 已追加（L%d 行尾）" % (hit + 1))

io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))

after = io.open(RD, encoding="utf-8").read().split("\n")
print("  L%d 行尾 200 字：%s" % (hit + 1, after[hit][-200:]))
# 玩家向自检：该行不得出现类名/反射/挂点词汇
for bad in ("AccessTools", "Harmony", "Prefix", "Postfix", "反射", "挂点", "MinEventAction"):
    if bad in after[hit]:
        print("WARN: 该行出现非玩家向词汇:", bad)
print("玩家向自检完成")
