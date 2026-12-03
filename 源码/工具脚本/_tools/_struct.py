
import json, csv, collections, re
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
txt = open(M + r"\item_modifiers.xml", encoding="utf-8").read()
print("append blocks:", txt.count("<append xpath"))
print("set blocks:", txt.count("<set xpath"))
print("removeattr:", txt.count("removeattribute"))
d = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_display_inventory.json", encoding="utf-8"))
books = [m for m in d["modifiers"] if "Ench" in m["name"] or m["name"].startswith("xinMod_Ench")]
print("book-like modifiers:", len(books))
with open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_books.txt","w",encoding="utf-8") as f:
    for m in books:
        f.write(f'{m["name"]} | DT={m["display_type"]} | eff={[(e.get("name"),e.get("operation"),e.get("value")) for e in m["effects"]]}\n')
