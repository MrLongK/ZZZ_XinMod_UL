
import re, xml.etree.ElementTree as ET, shutil
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
CUR = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
GONE = ["BeastSlayer","Berserk","BloodMoon","Charge","Combo","Dawn","Density","Dragonslayer","Durability",
        "Echo","FrostSpike","GiantSlayer","HeavyBlow","HellInfusion","NightWalker","PerfectStrike",
        "RainBaptism","Rebound","Thorns"]
t = open(CUR, encoding="utf-8").read()
before = re.findall(r'<item_modifier\s+name="([^"]+)"', t)

changed = 0
def fix(m):
    global changed
    blk = m.group(0)
    name = m.group(1)
    if name.rsplit("_", 1)[-1] not in GONE:
        return blk
    new = re.sub(r'\n\t*<property name="TraderStageTemplate" value="[^"]*"/>', "", blk)
    if new != blk:
        changed += 1
    return new
t2 = re.sub(r'<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>', fix, t, flags=re.S)
ET.fromstring(t2)                      # 结构校验
after = re.findall(r'<item_modifier\s+name="([^"]+)"', t2)
assert before == after, "顺序被改动，放弃写盘"
print("改了 %d 个块；块数 %d；顺序未变 %s" % (changed, len(after), before == after))
shutil.copyfile(CUR, W + r"\backups\display_unify_20261112\item_modifiers.xml.v82_before_tradestage_strip")
open(CUR, "w", encoding="utf-8").write(t2)
print("已写回（仅移除这 19 本的 TraderStageTemplate，缓存故意不清）")
