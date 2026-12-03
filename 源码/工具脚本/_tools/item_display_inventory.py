
import xml.etree.ElementTree as ET, csv, json, os, re, collections

G  = r"E:\Steam\steamapps\common\7 Days To Die"
M  = G + r"\Mods\ZZZ_XinMod_UL\Config"

def load(path):
    return ET.parse(path).getroot()

mod = load(M + r"\item_modifiers.xml")
uid = load(M + r"\ui_display.xml")
van = load(G + r"\Data\Config\ui_display.xml")
ul  = load(G + r"\Mods\UndeadLegacy\Config\ui_display.xml")

def infos(root, base):
    out = {}
    for e in root.iter("item_display_info"):
        t = e.get("display_type")
        if not t: continue
        out.setdefault(t, []).append({
            "src": base, "group": e.get("display_group"),
            "entries": [dict(d.attrib) for d in e.iter("display_entry")]})
    return out

tabs = {}
for tag, root, base in (("vanilla", van, "van"), ("ul", ul, "ul"), ("mod", uid, "mod")):
    for k, v in infos(root, base).items():
        for it in v:
            it["origin"] = tag
            tabs.setdefault(k, []).append(it)

modifiers = []
for e in mod.iter("item_modifier"):
    props = {p.get("name"): p.get("value") for p in e.findall("property")}
    effs, dvs = [], []
    for gi, g in enumerate(e.findall("effect_group")):
        for pe in g.findall("passive_effect"):
            d = dict(pe.attrib); d["_group"] = gi; effs.append(d)
        for dv in g.iter("display_value"):
            d = dict(dv.attrib); d["_group"] = gi; dvs.append(d)
    modifiers.append({"name": e.get("name"), "attrs": dict(e.attrib), "props": props,
                      "effects": effs, "display_values": dvs,
                      "has_d_props": sorted([k for k in props if re.match(r"^d[A-Z]", k or "")]),
                      "display_type": props.get("DisplayType")})

# localization
loc = {}
with open(M + r"\Localization.txt", encoding="utf-8-sig") as f:
    rd = csv.reader(f)
    hdr = next(rd)
    for row in rd:
        if not row: continue
        loc[row[0]] = row[5] if len(row) > 5 else ""
print("LOC header cols:", len(hdr), "| rows:", len(loc))

missing_dt = [m["name"] for m in modifiers if not m["display_type"]]
ref = collections.Counter(m["display_type"] for m in modifiers if m["display_type"])
dangling = {t: c for t, c in ref.items() if t not in tabs}
print("modifiers:", len(modifiers), "| with DisplayType:", len(modifiers)-len(missing_dt), "| missing:", len(missing_dt))
print("missing DisplayType:", missing_dt)
print("\nreferenced types w/o any table (dangling):")
for t, c in sorted(dangling.items()): print("  ", t, "->", c, "mods")
print("\nreferenced types WITH table:")
for t, c in sorted(ref.items()):
    if t in tabs:
        origins = sorted({i["origin"] for i in tabs[t]})
        names = sorted({x.get("name","") for i in tabs[t] for x in i["entries"]})
        print("  ", t, "->", c, "mods | tables:", origins, "| entries:", names[:8])
print("\ntotal display_value:", sum(len(m["display_values"]) for m in modifiers))
print("modifiers with d-props:", len([m for m in modifiers if m["has_d_props"]]))
json.dump({"modifiers": modifiers, "tables": tabs, "loc_keys": len(loc)},
          open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_display_inventory.json","w",encoding="utf-8"),
          ensure_ascii=False, indent=1)
