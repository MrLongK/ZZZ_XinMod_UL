
import re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
OLDCACHE = W + r"\backups\display_unify_20261112\XmlCache_backup\item_modifiers.xml"
NEWCACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
OLD82 = W + r"\backups\modguard_20261111\item_modifiers.xml.bak_before_modguard"

def order(p):
    t = open(p, encoding="utf-8-sig", errors="replace").read()
    return re.findall(r'<item_modifier\s+name="([^"]+)"', t)

o = order(OLDCACHE); n = order(NEWCACHE)
print("旧缓存 %d | 新缓存 %d" % (len(o), len(n)))
# 找出我们这一模组负责的那一段（取新缓存全部名字在旧缓存中的连续块）
# 用尾部对齐：旧缓存尾部 82 = 我们的件
print("旧缓存尾部 5:", o[-5:])
print("新缓存尾部 5:", n[-5:])
tail_old = o[len(o) - len(order(OLD82)):] if len(order(OLD82)) <= len(o) else o
print("旧缓存尾部 82 是否等于 82 版文件顺序:", tail_old == order(OLD82))
print("旧尾部前 6:", tail_old[:6])
print("新尾部前 6:", n[-len(order(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml")):][:6])
