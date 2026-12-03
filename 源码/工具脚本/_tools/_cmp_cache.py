
import re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
OLD = W + r"\backups\display_unify_20261112\XmlCache_backup\item_modifiers.xml"
NEW = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
def cnt(p):
    t = open(p, encoding="utf-8-sig", errors="replace").read()
    return t, set(re.findall(r'<item_modifier\s+name="([^"]+)"', t))
for tag, p in (("改前缓存(17:29)", OLD), ("当前缓存(19:02)", NEW)):
    t, n = cnt(p)
    print("%s: item_modifier 数=%d, 文件 %.0f KB" % (tag, len(n), len(t) / 1024.0))
to, no = cnt(OLD)
tn, nn = cnt(NEW)
print("旧缓存有、新缓存没有的:", sorted(no - nn)[:25])
print("旧缓存条数-新缓存条数 =", len(no) - len(nn))
