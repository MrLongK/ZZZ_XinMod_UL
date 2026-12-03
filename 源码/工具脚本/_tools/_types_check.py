
import json, csv, collections
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
plan = json.load(open(W + r"\backups\display_unify_20261112\plan.json", encoding="utf-8"))
types = collections.defaultdict(list)
for q in plan: types[q["new_dt"]].append(q)
print("types:", len(types))
for t, qs in types.items():
    if len(qs) > 1: print("  shared:", t, [q["name"] for q in qs])
print("row counts:", collections.Counter(len(q["rows"]) for q in plan))
print("7-row mods:", [q["name"] for q in plan if len(q["rows"]) == 7])
print("new d names:", sorted({r["d"] for q in plan for r in q["rows"]}))
print("title keys used:", sorted({r["title"] for q in plan for r in q["rows"]}))
# 现有本地化键
rows = {}
with open(M + r"\Localization.txt", encoding="utf-8-sig") as f:
    rd = csv.reader(f); next(rd)
    for r in rd:
        if r: rows[r[0]] = r
need = sorted({r["title"] for q in plan for r in q["rows"]})
print("missing title keys in Localization:", [k for k in need if k not in rows])
json.dump({k: rows.get(k) for k in need}, open(W + r"\backups\_titlekeys.json","w",encoding="utf-8"), ensure_ascii=False, indent=1)
