# -*- coding: utf-8 -*-
"""追加 8 个 buff 的 name/desc 本地化 key（16 行）到 Config\\Localization.txt。

判据（lead 要求）：
  · 严格 19 列：Key,File,Type,UsedInMainMenu,NoTranslate,english,Context / Alternate Text,german,spanish,french,
    italian,japanese,koreana,polish,brazilian,russian,turkish,schinese,tchinese
  · File=buffs / Type=Buff（与 buffXinAcidGrowthName 那行同款）
  · 第 6 列英文、第 18 列简体中文，其余列留空
  · 单元格内禁止 ASCII 逗号
"""
import csv, io, os, shutil
import xml.etree.ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
MOD = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL")
LOC = os.path.join(MOD, r"Config\Localization.txt")
BUFFS = os.path.join(MOD, r"Config\buffs.xml")
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\loc_20261113"
os.makedirs(BK, exist_ok=True)

# key_english / english_desc / 中文名 / 中文描述（全部不含 ASCII 逗号）
ROWS = [
 ("xin_debuff_vuln_zombie",    "Undead Vulnerability", "Undead take 25% more damage.",        "亡灵易伤",   "亡灵类目标受到的伤害提高 25%。"),
 ("xin_debuff_poison",         "Poisoned",             "Lose health over time while poisoned.", "中毒",      "中毒期间持续损失生命值。"),
 ("xin_buff_onslaught",        "Onslaught",            "Attack speed plus 25% and damage plus 15%.", "猛攻", "攻击速度提高 25%、伤害提高 15%。"),
 ("xin_buff_stamina_refill",   "Stamina Refill",       "Restore stamina instantly.",          "耐力回充",   "立即恢复耐力。"),
 ("xin_buff_soulharvest",      "Soul Harvest",         "Damage plus 2% for 45 seconds.",      "灵魂收割",   "伤害提高 2%、持续 45 秒。"),
 ("xin_mark_execute",          "Execution Mark",       "Marked target can be executed.",      "处决标记",   "被标记的目标可被处决。"),
 ("xin_debuff_weaken_arms",    "Weakened Arms",        "Attack speed reduced by 50%.",        "手臂虚弱",   "攻击速度降低 50%。"),
 ("xin_debuff_disarm_weak",    "Disarmed",             "Damage reduced by 40%.",              "缴械",       "伤害降低 40%。"),
]

raw = open(LOC, "rb").read()
txt = raw.decode("utf-8")
lines = txt.split("\n")

# 0) 备份
if not os.path.exists(os.path.join(BK, "Localization.txt.before")):
    shutil.copyfile(LOC, os.path.join(BK, "Localization.txt.before"))
    print("备份 ->", os.path.join(BK, "Localization.txt.before"))

# 1) 现有 key 集合 + 列数基线
existing = set()
badcols = 0
for ln in lines:
    if not ln.strip():
        continue
    row = next(csv.reader([ln]))
    if not row:
        continue
    existing.add(row[0])
    if len(row) != 19:
        badcols += 1
print("现有 key 数=%d  现有行数=%d  非19列行数=%d" % (len(existing), len([l for l in lines if l.strip()]), badcols))

# 2) buffs.xml 里这 8 个 buff 的引用核对
root = ET.parse(BUFFS).getroot()
need_keys = set()
for b in root.iter("buff"):
    for attr in ("name_key", "description_key"):
        v = b.get(attr)
        if v in [r[0] for r in ROWS] or v in [r[0] + "_desc" for r in ROWS]:
            need_keys.add(v)
print("buffs.xml 命中引用 =", sorted(need_keys), "（应 16 个）")

# 3) 构造 19 列并追加
def row19(key, eng, sch):
    f = [key, "buffs", "Buff", "", "", eng]
    f += [""] * 11
    f += [sch, ""]
    assert len(f) == 19, len(f)
    cellbad = [x for x in f if "," in x]
    assert not cellbad, cellbad
    return ",".join(f)

add = []
for k, en, end, zh, zhd in ROWS:
    add.append(row19(k, en, zh))
    add.append(row19(k + "_desc", end, zhd))

missing_before = [r for r in add if r.split(",")[0] in existing]
print("追加前已存在的行（应为空）= %d" % len(missing_before))

# 保证文件尾有换行
if lines and lines[-1].strip() == "":
    lines = lines[:-1]
lines += add
lines.append("")
io.open(LOC, "w", encoding="utf-8", newline="").write("\n".join(lines))
print("已追加 %d 行" % len(add))

# 4) 复核
chk_lines = io.open(LOC, encoding="utf-8").read().split("\n")
again = {}
for ln in chk_lines:
    if not ln.strip():
        continue
    row = next(csv.reader([ln]))
    again[row[0]] = len(row)
newkeys = [r.split(",")[0] for r in add]
bad = [(k, again.get(k)) for k in newkeys if again.get(k) != 19]
print("新增 16 行就位=%d  列数异常=%s" % (len([k for k in newkeys if k in again]), bad if bad else "无"))
print("总行数=%d（改前 %d）" % (len([l for l in chk_lines if l.strip()]), len([l for l in lines if l.strip()]) - len(add)))

raw2 = open(LOC, "rb").read()
print("BOM=%s CRLF=%d LF=%d size=%d" % (raw2[:3] == b"\xef\xbb\xbf", raw2.count(b"\r\n"), raw2.count(b"\n"), len(raw2)))
# 单元格内 ASCII 逗号复核：把新增 16 行重新解析，确认第 6/18 列不含逗号（解析成功即无多余逗号）
cellcomma = 0
for ln in chk_lines:
    if not ln.strip():
        continue
    row = next(csv.reader([ln]))
    if len(row) != 19:
        cellcomma += 1
print("解析出非 19 列的行数（=单元格内含逗号或多列）= %d" % cellcomma)
