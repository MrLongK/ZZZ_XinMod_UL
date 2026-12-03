import sys, re, xml.etree.ElementTree as ET

path = sys.argv[1]
tree = ET.parse(path)
root = tree.getroot()
items = root.findall(".//item") if root.tag == "items" else root.findall(".//item")
print("total items:", len(items))
rows = []
for it in items:
    name = it.get("name") or ""
    if not name.startswith("modGunXin") and "xin" not in name.lower():
        continue
    props = {}
    for ch in it:
        if ch.tag == "property":
            props[ch.get("name")] = ch.get("value")
    rows.append((name, it.get("type"), props.get("ModifierTags") or props.get("modifier_tags"),
                 props.get("InstallableTags"), props.get("DisallowedTags"),
                 props.get("ModSlots")))
print("xin-like mods:", len(rows))
for r in rows:
    print(" | ".join(str(x) for x in r))
