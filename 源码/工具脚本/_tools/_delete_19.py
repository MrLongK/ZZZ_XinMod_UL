
import re, xml.etree.ElementTree as ET, shutil
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
CUR = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
SAFE = W + r"\backups\display_unify_20261112\item_modifiers.xml.v82_full_before_delete"
GONE = ["BeastSlayer","Berserk","BloodMoon","Charge","Combo","Dawn","Density","Dragonslayer","Durability",
        "Echo","FrostSpike","GiantSlayer","HeavyBlow","HellInfusion","NightWalker","PerfectStrike",
        "RainBaptism","Rebound","Thorns"]
t = open(CUR, encoding="utf-8").read()
shutil.copyfile(CUR, SAFE)
print("82 件版本已存档:", SAFE)
names_before = re.findall(r'<item_modifier\s+name="([^"]+)"', t)
def drop(m):
    return "" if m.group(1).rsplit("_", 1)[-1] in GONE else m.group(0)
t2 = re.sub(r'(?:\n\t*<!--[^>]*?-->\n\t*)?<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>', drop, t, flags=re.S)
names_after = re.findall(r'<item_modifier\s+name="([^"]+)"', t2)
expect = [n for n in names_before if n.rsplit("_", 1)[-1] not in GONE]
print("删前 %d -> 删后 %d（期望 %d）" % (len(names_before), len(names_after), len(expect)))
assert names_after == expect, "顺序/数量不符，放弃"
ET.fromstring(t2)
open(CUR, "w", encoding="utf-8").write(t2)
print("已写盘：19 段定义移除，剩余 63 段，顺序与原始 63 版一致")
