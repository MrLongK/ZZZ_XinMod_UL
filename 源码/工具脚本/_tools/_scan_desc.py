
import json, csv, re
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
plan = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112\plan.json", encoding="utf-8"))
rows = {}
for r in csv.reader(open(M + r"\Localization.txt", encoding="utf-8-sig")):
    if r: rows[r[0]] = r
NUM = re.compile(r"[0-9]+[.、]\s|^[0-9]+[.、]|①|②|③|④")
left = []
nocomma = []
for q in plan:
    dk = q["props"].get("DescriptionKey", "")
    r = rows.get(dk)
    if not r: continue
    en, zh = r[5], r[17]
    if NUM.search(en) or NUM.search(zh): left.append((q["name"], zh[:60]))
print("仍有分点编号的描述条数:", len(left))
for x in left[:6]: print("  ", x)
print("描述带 ASCII 逗号条数（含历史遗留非改写项）:")
for q in plan:
    dk = q["props"].get("DescriptionKey", "")
    r = rows.get(dk)
    if r and "," in r[17]: nocomma.append(q["name"])
print("  中文含逗号:", len(nocomma), nocomma[:5])
