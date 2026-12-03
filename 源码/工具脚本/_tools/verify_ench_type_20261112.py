# -*- coding: utf-8 -*-
"""改造后独立静态校验（只读）。对 8 本逐条核对 + 条数 + 行号漂移 + Localization 列数 + diff 摘要。"""
import csv, io, difflib, glob
from lxml import etree

MOD  = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
BK   = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\ench_type_20261112"
IM, LOC, UD = MOD + r"\Config\item_modifiers.xml", MOD + r"\Config\Localization.txt", MOD + r"\Config\ui_display.xml"

EXPECT = {
 "xinMod_Ench_Loot": ("tool","noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_Scavenger": ("tool","noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_WildLore": ("tool","noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_Might": ("tool","noMods,ranged,gun,armor,parts,admin,zombieHand"),
 "xinMod_Ench_Immortal": ("armor","noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Lightweight": ("armor","noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Nimble": ("armor","noMods,tool,ranged,gun,parts,admin,zombieHand"),
 "xinMod_Ench_Guard": ("armor","noMods,tool,ranged,gun,parts,admin,zombieHand"),
}
fail = []
root = etree.parse(IM).getroot()
n_mod, n_ench = len(root.xpath("//item_modifier")), len(root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]"))
print("条数: item_modifier=%d (期望63)  xinMod_Ench_=%d (期望28)" % (n_mod, n_ench))
if (n_mod, n_ench) != (63, 28): fail.append("条数漂移")

for name, (inst, blk) in EXPECT.items():
    hits = root.xpath("//item_modifier[@name=$n]", n=name)
    if len(hits) != 1:
        fail.append("%s 命中 %d 条" % (name, len(hits))); continue
    im = hits[0]
    got_i, got_b = im.get("installable_tags"), im.get("blocked_tags")
    ok = (got_i == inst and got_b == blk)
    print("%-22s installable=%-5s blocked=%-46s %s" % (name, got_i, got_b, "OK" if ok else "FAIL"))
    if not ok: fail.append(name)
# 其余 20 本必须仍为 melee
rest = [im.get("name") for im in root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]")
        if im.get("name") not in EXPECT and im.get("installable_tags") != "melee"]
print("其余近战书非 melee 的条目: %s" % (rest or "无"))
if rest: fail.append("近战书被误改")
# 属性完整性
for im in root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]"):
    if im.get("installable_tags") is None or im.get("blocked_tags") is None:
        fail.append("%s 属性缺失" % im.get("name"))
# installable_tags 值全局统计
from collections import Counter
c = Counter(im.get("installable_tags") for im in root.xpath("//item_modifier[starts-with(@name,'xinMod_Ench_')]"))
print("28 本 installable_tags 分布: %s" % dict(c))

# 行号漂移 + 只改了该改的行
old_lines = io.open(glob.glob(BK + r"\item_modifiers.xml")[0], "r", encoding="utf-8", newline="").read().split("\r\n")
new_lines = io.open(IM, "r", encoding="utf-8", newline="").read().split("\r\n")
print("行数 old=%d new=%d（期望 2489/2489，行号零漂移）" % (len(old_lines), len(new_lines)))
changed = [i+1 for i, (a, b) in enumerate(zip(old_lines, new_lines)) if a != b]
print("发生变化的行: %s（期望 8 行且均为目标行）" % changed)
if sorted(changed) != [2277, 2308, 2323, 2338, 2353, 2383, 2398, 2475]: fail.append("XML 改动行集合不符")

# Localization
raw = io.open(LOC, "r", encoding="utf-8", newline="").read()
L = raw.split("\n")
print("Localization: 行=%d CRLF=%d BOM=%s 总字符=%d" % (len(L)-1, raw.count("\r\n"), raw[:3].encode()==b'\xef\xbb\xbf', len(raw)))
sent_lines = sum(1 for l in L if "只能装入近战武器" in l)
print("含『只能装入近战武器』的行 = %d（期望 20）" % sent_lines)
if sent_lines != 20: fail.append("近战句残留")
old_loc_probe = io.open(glob.glob(BK + r"\Localization.txt")[0], "r", encoding="utf-8", newline="").read().split("\n")
def bad19(lines):
    return [i+1 for i, l in enumerate(lines[:-1], 0) if len(next(csv.reader([l]))) != 19]
bad_new, bad_old = bad19(L), bad19(old_loc_probe)
print("列数 != 19 的行: new=%s old=%s（差集 = 本次造成）" % (bad_new, bad_old))
if set(bad_new) - set(bad_old): fail.append("列数破坏")
if set(bad_new) == set(bad_old) and bad_new:
    print("说明: 上述行为改动前既有（空行/格式遗留），非本次引入")
old_loc = io.open(glob.glob(BK + r"\Localization.txt")[0], "r", encoding="utf-8", newline="").read().split("\n")
ch_loc = [i+1 for i, (a, b) in enumerate(zip(old_loc, L)) if a != b]
print("Localization 改动行: %s" % ch_loc)
if sorted(ch_loc) != [3212, 3216, 3218, 3220, 3222, 3226, 3228, 3236]: fail.append("LOC 改动行集合不符")
for ln in (3228, 3236, 3220, 3222):
    row = next(csv.reader([L[ln-1]]))
    print("  行%d %s | sch=%s | tch=%s" % (ln, row[0], row[17], row[18]))

# ui_display.xml 未动 + 可解析
ud = etree.parse(UD).getroot()
old_ud = io.open(glob.glob(BK + r"\ui_display.xml")[0], "rb").read()
print("ui_display.xml 可解析，条目数=%d，与备份逐字节相同=%s" %
      (len(ud.xpath("//item_display_info")), old_ud == io.open(UD, "rb").read()))
if old_ud != io.open(UD, "rb").read(): fail.append("ui_display 被意外修改")

# 引用一致性：DescriptionKey 仍指向 8 个 Desc 键
for name in EXPECT:
    im = root.xpath("//item_modifier[@name=$n]", n=name)[0]
    dk = [p.get("value") for p in im.findall("property") if p.get("name") == "DescriptionKey"]
    if dk != [name + "Desc"]: fail.append("%s DescriptionKey=%s" % (name, dk))
print("DescriptionKey 指向: 8/8 保持原名" if not any('DescriptionKey' in f for f in fail) else "DescriptionKey 异常")
print("RESULT:", "PASS" if not fail else "FAIL " + str(fail))
