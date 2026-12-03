
import json, csv, re
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
d = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_display_inventory.json", encoding="utf-8"))
rows = {}
with open(M + r"\Localization.txt", encoding="utf-8-sig") as f:
    rd = csv.reader(f); next(rd)
    for r in rd:
        if r: rows[r[0]] = r
num = re.compile(r"\s*(1[.、]|2[.、]|①)")
out = []
for m in d["modifiers"]:
    n = m["name"]
    key = m["props"].get("DescriptionKey", "")
    name_cn = rows.get(n, [""]*19)
    desc_en = rows.get(key, [""]*19)
    en = name_cn[5] if len(name_cn)>5 else ""
    cn = name_cn[17] if len(name_cn)>17 else ""
    dcn = desc_en[17] if len(desc_en)>17 else ""
    den = desc_en[5] if len(desc_en)>5 else ""
    out.append((n, en, cn, key, bool(num.search(den) or num.search(dcn)), len(den), len(dcn)))
print("missing name rows:", [o[0] for o in out if not o[2]])
print("missing desc rows:", [o[0] for o in out if not o[6]])
print("with numbered list:", sum(1 for o in out if o[4]), "/", len(out))
print("no schinese desc:", [o[0] for o in out if not o[6]])
for o in out:
    print(" | ".join([o[0], o[2], "NUM" if o[4] else "-", str(o[5]), str(o[6])]))
