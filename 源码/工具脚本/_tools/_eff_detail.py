
import json, collections, re
d = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_display_inventory.json", encoding="utf-8"))
mods = d["modifiers"]
tier_c = collections.Counter(); op_c = collections.Counter(); valcomma = 0; tot=0
per = []
for m in mods:
    effs = m["effects"]
    row = {"name": m["name"], "dt": m["display_type"], "n_eff": len(effs),
           "dv": len(m["display_values"]), "tiers": [], "dprops": m["has_d_props"]}
    seen = collections.Counter()
    for e in effs:
        tot += 1
        t = e.get("tier", "-"); tier_c[t] += 1
        op_c[e.get("operation","?")] += 1
        if "," in (e.get("value") or ""): valcomma += 1
        row["tiers"].append((e.get("name"), e.get("operation"), e.get("value"), t))
    per.append(row)
print("effect op counts:", dict(op_c))
print("tier values:", dict(tier_c))
print("effects with comma value:", valcomma, "/", tot)
print("\nmodifiers with 0 display_value and >0 effects:", sum(1 for m in mods if m["display_values"]==[] ))
for r in per:
    print(r["name"], "| dt=", r["dt"], "| eff=", r["n_eff"], "| dv=", r["dv"])
    for t in r["tiers"]: print("     ", t)
