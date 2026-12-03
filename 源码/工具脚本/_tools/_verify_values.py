
import re, xml.etree.ElementTree as ET
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
root = ET.fromstring(open(M + r"\item_modifiers.xml", encoding="utf-8-sig").read())
bad, cnt = [], 0
for m in root.iter("item_modifier"):
    props = {p.get("name"): p.get("value") for p in m.findall("property")}
    vals = set()
    rolls = []
    for g in m.findall("effect_group"):
        for pe in g.findall("passive_effect"):
            vals.add(pe.get("value"))
        for r in g.iter("requirement"):
            if r.get("name") == "RandomRoll": rolls.append(r.get("value"))
    for dn, dv in props.items():
        if not re.match(r"^d[A-Z]", dn or ""): continue
        cnt += 1
        if dn == "dProcChance":
            if not rolls or abs(float(dv) * 100 - float(rolls[0])) > 1e-6:
                bad.append((m.get("name"), dn, dv, rolls))
            continue
        if dv not in vals:
            bad.append((m.get("name"), dn, dv, sorted(vals)))
print("d 属性总数:", cnt, "| 值不匹配的:", len(bad))
for b in bad: print("  ", b)
