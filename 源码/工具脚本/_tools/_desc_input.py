
import json, csv, re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
plan = json.load(open(W + r"\backups\display_unify_20261112\plan.json", encoding="utf-8"))
rows = {}
with open(M + r"\Localization.txt", encoding="utf-8-sig") as f:
    rd = csv.reader(f); next(rd)
    for r in rd:
        if r: rows[r[0]] = r
NUM = re.compile(r"(1[.、]|2[.、]|①|②|③)")
items = []
for q in plan:
    dk = q["props"].get("DescriptionKey", "")
    cur = rows.get(dk)
    if not cur: continue
    en = cur[5] if len(cur) > 5 else ""
    cn = cur[17] if len(cur) > 17 else ""
    if not (NUM.search(en) or NUM.search(cn)): continue
    items.append({"item": q["name"], "desc_key": dk, "english_now": en, "schinese_now": cn,
                  "attribute_bar": [{"d": r["d"], "title_key": r["title"], "value": r["value"]} for r in q["rows"]]})
json.dump(items, open(W + r"\backups\display_unify_20261112\desc_input.json","w",encoding="utf-8"), ensure_ascii=False, indent=1)
print("items with numbering:", len(items))
