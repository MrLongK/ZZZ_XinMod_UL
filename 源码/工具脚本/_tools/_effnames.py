
import json, collections
d = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_display_inventory.json", encoding="utf-8"))
c = collections.Counter(); v = collections.defaultdict(set)
for m in d["modifiers"]:
    for e in m["effects"]:
        c[e.get("name")] += 1; v[e.get("name")].add((e.get("operation"), e.get("value")))
print("distinct effect names:", len(c))
for k, n in c.most_common():
    print(f"{k}\t{n}\t{sorted(v[k])[:3]}")
