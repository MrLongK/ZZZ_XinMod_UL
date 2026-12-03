
import re, csv, collections, xml.etree.ElementTree as ET
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
G = r"E:\Steam\steamapps\common\7 Days To Die"
lines = []
def w(s):
    lines.append(s); print(s)
mtxt = open(M + r"\item_modifiers.xml", encoding="utf-8-sig").read()
root = ET.fromstring(mtxt)
uid = ET.fromstring(open(M + r"\ui_display.xml", encoding="utf-8-sig").read())
mods = list(root.iter("item_modifier"))
tabs = {e.get("display_type"): e for e in uid.iter("item_display_info")}
all_dt = all(any(p.get("name") == "DisplayType" for p in m.findall("property")) for m in mods)
w("1) item_modifier=%d | 全部有 DisplayType=%s | display_value 残留=%d" % (len(mods), all_dt, mtxt.count("<display_value")))
dprops = re.findall(r'<property name="(d[A-Z][A-Za-z0-9]*)" value="', mtxt)
w("2) d 属性=%d 条 | 唯一 d 名=%d 个" % (len(dprops), len(set(dprops))))
refd = set(next(p.get("value") for p in m.findall("property") if p.get("name") == "DisplayType") for m in mods)
w("3) display_type=%d | display_entry=%d | 悬空引用=%s" % (
    len(tabs), sum(1 for e in uid.iter("item_display_info") for x in e.iter("display_entry")),
    sorted(refd - set(tabs))))
used = sorted(set(x.get("title_key") for e in uid.iter("item_display_info") for x in e.iter("display_entry")))
van_keys = set(l.split(",")[0] for l in open(G + r"\Data\Config\Localization.txt", encoding="utf-8-sig").read().split("\n") if l.strip())
loc_keys = set(r[0] for r in csv.reader(open(M + r"\Localization.txt", encoding="utf-8-sig")) if r)
own = [k for k in used if k not in van_keys]
w("5) title_key %d 个：复用原版 %d / 自定义 %d" % (len(used), len(used) - len(own), len(own)))
w("   自定义键：" + ", ".join(own))
w("   本地化缺失：" + str([k for k in own if k not in loc_keys]))
cnt = collections.Counter()
for m in mods:
    dt = next(p.get("value") for p in m.findall("property") if p.get("name") == "DisplayType")
    cnt[len(list(tabs[dt].iter("display_entry")))] += 1
d6 = dict(sorted(cnt.items()))
w("6) 行数分布：" + str(d6))
loc = list(csv.reader(open(M + r"\Localization.txt", encoding="utf-8-sig")))
w("7) Localization 行=%d | 非19列=%d" % (len(loc), sum(1 for r in loc if r and len(r) != 19)))
open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112\final_audit.txt", "w", encoding="utf-8").write("\n".join(lines))
