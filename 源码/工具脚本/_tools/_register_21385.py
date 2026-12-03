# -*- coding: utf-8 -*-
"""铁律 1g 登记：ModInfo 2.13.83 -> 2.13.85（两条追加）；README 两处（采集容器 / 整楼预生成）。"""
import io, sys
import xml.etree.ElementTree as ET

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
MI = MOD + r"\ModInfo.xml"
RD = MOD + r"\README.md"

ADD84 = "；v2.13.84 任务 POI 守卫扩展到采集任务（06-013 v1.1.0），修掉 SetupFetchForMP 每秒空引用"
ADD85 = ("；v2.13.85 僵尸预生成升级为整栋楼覆盖（06-012 v1.4.0），"
         "全部楼层与僵尸区提前进入生成队列并保持睡姿")
for a in (ADD84, ADD85):
    if chr(34) in a:
        sys.exit("ERR: 追加文本含 ASCII 双引号")

# ---------------- ModInfo ----------------
raw = io.open(MI, "r", encoding="utf-8", newline="").read()
old = '<Version value="2.13.83" />'
if raw.count(old) != 1:
    sys.exit("ERR Version anchor %d" % raw.count(old))
raw = raw.replace(old, '<Version value="2.13.85" />')

tail = "。适配 7 Days to Die V2.6 + 亡灵遗产 Undead Legacy 2.7。"
if raw.count(tail) != 1:
    sys.exit("ERR tail anchor %d" % raw.count(tail))
raw = raw.replace(tail, ADD84 + ADD85 + tail)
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
    if s.startswith("- **世界与任务**"):
        hit = i
        break
if hit is None:
    sys.exit("ERR: 未找到「世界与任务」行")
row = lines[hit]

# 1) 任务 POI 守卫：适用任务补「采集/搜刮容器」
old1 = "接「恢复电力 / 激活方块」这类任务时"
if row.count(old1) == 1:
    row = row.replace(old1, "接「恢复电力 / 激活方块 / 采集搜刮容器」这类任务时")
    print("README: 任务 POI 守卫适用任务已补「采集搜刮容器」")
elif "采集搜刮容器" in row:
    print("SKIP: 已含 采集搜刮容器")
else:
    sys.exit("ERR: 未找到任务 POI 守卫锚点")

# 2) 预生成僵尸段：补整楼
old2 = "进门才会被唤醒"
if row.count(old2) == 1:
    row = row.replace(old2, "进门才会被唤醒；整栋楼的僵尸会在你接近建筑时全部就位（仍保持睡姿，进入房间才唤醒）")
    print("README: 预生成僵尸段已补「整楼就位」")
elif "整栋楼的僵尸会在你接近建筑时全部就位" in row:
    print("SKIP: 已含整楼说明")
else:
    sys.exit("ERR: 未找到预生成锚点")

lines[hit] = row
io.open(RD, "w", encoding="utf-8", newline="").write("\n".join(lines))

after = io.open(RD, encoding="utf-8").read().split("\n")
print("README L%d 长度 %d" % (hit + 1, len(after[hit])))
for bad in ("AccessTools", "Harmony", "Prefix", "Postfix", "反射", "挂点", "isSpawned", "GetPrefabFromWorldPosInsideWithOffset"):
    if bad in after[hit]:
        print("WARN 非玩家向词汇:", bad)
print("自检完成")
