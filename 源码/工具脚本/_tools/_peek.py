
import json
p = json.load(open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112\plan.json", encoding="utf-8"))
for q in p:
    if q["name"] in ("modGunXinAutoGrip","xinMod_Ench_Execute","modGunXinThermalScope","modGunXinStormMagazine","modGunXinPolymerStock"):
        print(q["name"], "| dt:", q["new_dt"], "| rows:", [(r["key"],r["value"],r["dtype"]) for r in q["rows"]], "| dvs:", q["dvs"])
