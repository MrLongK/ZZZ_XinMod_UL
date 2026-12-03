
import re, csv, collections, xml.etree.ElementTree as ET
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
errs = []
for f in ("item_modifiers.xml", "ui_display.xml"):
    try:
        ET.parse(M + "\\" + f); print("[XML OK]", f)
    except Exception as e:
        errs.append((f, str(e))); print("[XML FAIL]", f, e)

txt = open(M + r"\item_modifiers.xml", encoding="utf-8-sig").read()
root = ET.fromstring(txt)
mods = list(root.iter("item_modifier"))
print("item_modifier 总数:", len(mods))
no_dt = [m.get("name") for m in mods if not any(p.get("name") == "DisplayType" for p in m.findall("property"))]
print("缺 DisplayType:", no_dt)
print("display_value 残留:", txt.count("<display_value"))
dprops = re.findall(r'<property name="(d[A-Z][A-Za-z0-9]*)" value="([^"]*)"/>', txt)
print("d 属性总数:", len(dprops), "| 唯一 d 名:", len(set(d for d, _ in dprops)))

uid = ET.fromstring(open(M + r"\ui_display.xml", encoding="utf-8-sig").read())
tabs = {}
for e in uid.iter("item_display_info"):
    tabs.setdefault(e.get("display_type"), []).append(e)
print("ui_display 类型数:", len(tabs), "| 重复类型:", [k for k, v in tabs.items() if len(v) > 1])
refd = collections.defaultdict(list)
for m in mods:
    dt = next((p.get("value") for p in m.findall("property") if p.get("name") == "DisplayType"), None)
    refd[dt].append(m.get("name"))
print("悬空引用(有 DisplayType 无表):", [k for k in refd if k not in tabs])
print("空表(无 display_entry):", [k for k, v in tabs.items() if not list(v[0].iter("display_entry"))])
badname = [x.get("name") for e in uid.iter("item_display_info") for x in e.iter("display_entry")
           if not x.get("name", "").startswith("#d")]
print("display_entry name 缺 #d 前缀:", badname)
print("display_entry 总数:", sum(1 for e in uid.iter("item_display_info") for x in e.iter("display_entry")))
# 每个 #d 名必须在引用该类型的配件上有同名 property
miss = []
for dt, ms in refd.items():
    if dt not in tabs: continue
    need = {x.get("name")[1:] for x in tabs[dt][0].iter("display_entry")}
    for m in mods:
        if any(p.get("name") == "DisplayType" and p.get("value") == dt for p in m.findall("property")):
            have = {p.get("name") for p in m.findall("property")}
            for n in need - have:
                miss.append((m.get("name"), dt, n))
print("表内条目在配件上找不到同名 d 属性:", miss)

rows = list(csv.reader(open(M + r"\Localization.txt", encoding="utf-8-sig")))
print("Localization 行数:", len(rows), "| 表头列数:", len(rows[0]))
badcol = [(i + 1, len(r), r[0]) for i, r in enumerate(rows) if len(r) != 19]
print("非 19 列行数:", len(badcol), badcol[:5])
errs and print("ERRORS:", errs)