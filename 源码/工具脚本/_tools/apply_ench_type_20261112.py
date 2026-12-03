# -*- coding: utf-8 -*-
"""附魔书适用类型改造（2026-11-12 任务书）定点替换脚本。
只改 installable_tags / blocked_tags 两个属性值 与 Localization 载体句；不增删行、不动结构。
单源读入 -> 断言命中 -> lxml 结构校验 -> 写盘 -> 回报 diff 摘要。"""
import csv, io, sys
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
IM  = MOD + r"\Config\item_modifiers.xml"
LOC = MOD + r"\Config\Localization.txt"
REPORT = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\ench_type_20261112\_apply_report.txt"

OLD_MELEE = 'installable_tags="melee"'
OLD_BLOCK = 'blocked_tags="noMods,tool,ranged,gun,armor,parts,admin,zombieHand"'
# (行号, name, 新 installable, 新 blocked)
XML_ROWS = [
    (2277, "xinMod_Ench_Loot",         "tool",  "noMods,ranged,gun,armor,parts,admin,zombieHand"),
    (2308, "xinMod_Ench_Scavenger",    "tool",  "noMods,ranged,gun,armor,parts,admin,zombieHand"),
    (2323, "xinMod_Ench_WildLore",     "tool",  "noMods,ranged,gun,armor,parts,admin,zombieHand"),
    (2338, "xinMod_Ench_Immortal",     "armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
    (2353, "xinMod_Ench_Lightweight",  "armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
    (2383, "xinMod_Ench_Might",        "tool",  "noMods,ranged,gun,armor,parts,admin,zombieHand"),
    (2398, "xinMod_Ench_Nimble",       "armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
    (2475, "xinMod_Ench_Guard",        "armor", "noMods,tool,ranged,gun,parts,admin,zombieHand"),
]
# (行号, key, 新载体句)
LOC_ROWS = [
    (3212, "xinMod_Ench_LootDesc",       "只能装入工具。"),
    (3216, "xinMod_Ench_ScavengerDesc",  "只能装入工具。"),
    (3218, "xinMod_Ench_WildLoreDesc",   "只能装入工具。"),
    (3220, "xinMod_Ench_ImmortalDesc",   "只能装入防具。"),
    (3222, "xinMod_Ench_LightweightDesc","只能装入防具。"),
    (3226, "xinMod_Ench_MightDesc",      "只能装入工具。"),
    (3228, "xinMod_Ench_NimbleDesc",     "只能装入防具。"),
    (3236, "xinMod_Ench_GuardDesc",      "只能装入防具。"),
]
OLD_SENT = "只能装入近战武器。"
OLD_NIMBLE = "提高持械移动速度"

rep = []
def log(s):
    print(s); rep.append(s)

# ---------- item_modifiers.xml ----------
with io.open(IM, "r", encoding="utf-8", newline="") as f:
    im_raw = f.read()
if "\r\n" not in im_raw:
    sys.exit("ABORT: item_modifiers.xml 不是 CRLF")
im_lines = im_raw.split("\r\n")
if len(im_lines) != 2489:
    sys.exit("ABORT: 行数 %d != 2489" % len(im_lines))

hits = 0
for ln, name, new_inst, new_block in XML_ROWS:
    line = im_lines[ln - 1]
    if 'name="%s"' % name not in line:
        sys.exit("ABORT: 行 %d 不含 name=%s" % (ln, name))
    if line.count(OLD_MELEE) != 1:
        sys.exit("ABORT: 行 %d installable_tags=melee 命中 %d 次" % (ln, line.count(OLD_MELEE)))
    if line.count(OLD_BLOCK) != 1:
        sys.exit("ABORT: 行 %d 旧 blocked_tags 命中 %d 次" % (ln, line.count(OLD_BLOCK)))
    im_lines[ln - 1] = line.replace(OLD_MELEE, 'installable_tags="%s"' % new_inst).replace(
        OLD_BLOCK, 'blocked_tags="%s"' % new_block)
    hits += 1
    log("XML 行%d %s -> installable=%s blocked=%s" % (ln, name, new_inst, new_block))

im_new = "\r\n".join(im_lines)
try:
    root = etree.fromstring(im_new.encode("utf-8"))
    n_mod = len(root.xpath("//item_modifier"))
    n_ench = len(root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]"))
except Exception as e:
    sys.exit("ABORT: 改后 XML 结构校验失败 %r" % e)
if (n_mod, n_ench) != (63, 28):
    sys.exit("ABORT: 条数漂移 %d/%d" % (n_mod, n_ench))
log("XML 结构校验通过：item_modifier=%d xinMod_Ench_=%d 行数=%d" % (n_mod, n_ench, len(im_lines)))

# ---------- Localization.txt ----------
with io.open(LOC, "r", encoding="utf-8", newline="") as f:
    loc_raw = f.read()
loc_lines = loc_raw.split("\n")
if len(loc_lines) != 3463 or loc_lines[-1] != "":
    sys.exit("ABORT: Localization 分段 %d（应 3462 行 + 末尾空串）" % len(loc_lines))

loc_hits = 0
for ln, key, new_sent in LOC_ROWS:
    line = loc_lines[ln - 1]
    if not line.startswith(key + ","):
        sys.exit("ABORT: 行 %d 不以 %s 开头" % (ln, key))
    if len(next(csv.reader([line]))) != 19:
        sys.exit("ABORT: 行 %d 列数 != 19" % ln)
    c_sent, c_nim = line.count(OLD_SENT), line.count(OLD_NIMBLE)
    if c_sent != 2:
        sys.exit("ABORT: 行 %d 载体句命中 %d 次（应为简中+繁中=2）" % (ln, c_sent))
    if key == "xinMod_Ench_NimbleDesc" and c_nim != 2:
        sys.exit("ABORT: 行 %d 持械句命中 %d 次" % (ln, c_nim))
    new_line = line.replace(OLD_SENT, new_sent)
    if key == "xinMod_Ench_NimbleDesc":
        new_line = new_line.replace(OLD_NIMBLE, "提高移动速度")
    if len(next(csv.reader([new_line]))) != 19:
        sys.exit("ABORT: 行 %d 改后列数 != 19" % ln)
    loc_lines[ln - 1] = new_line
    loc_hits += 1
    log("LOC 行%d %s -> %s" % (ln, key, new_sent))

loc_new = "\n".join(loc_lines)
left_lines = sum(1 for l in loc_lines if OLD_SENT in l)
left_occ = loc_new.count(OLD_SENT)
if left_lines != 20:
    sys.exit("ABORT: 剩余含载体句的行 = %d（应为 20）" % left_lines)
log("LOC 校验通过：剩余近战句 行数=%d 出现次数=%d（原始 28 行 / 55 次，改前记录）总行数=%d"
    % (left_lines, left_occ, len(loc_lines)))

# ---------- 写盘 ----------
with io.open(IM, "w", encoding="utf-8", newline="") as f:
    f.write(im_new)
with io.open(LOC, "w", encoding="utf-8", newline="") as f:
    f.write(loc_new)
log("已写盘：XML %d 处 / LOC %d 行" % (hits, loc_hits))

with io.open(REPORT, "w", encoding="utf-8") as f:
    f.write("\n".join(rep) + "\n")
