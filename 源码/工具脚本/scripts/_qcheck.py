import xml.etree.ElementTree as ET, collections, re, sys
p = r"E:/Steam/steamapps/common/7 Days To Die/Mods/ZZZ_XinMod_UL/Config/quests.xml"
root = ET.parse(p).getroot()
ids = [q.get("id") for q in root.iter("quest") if q.get("id","").startswith("xin_contract_")]
print("ROOT=", root.tag, "XIN_COUNT=", len(ids))
themes = collections.Counter(i.rsplit("_t",1)[0].replace("xin_contract_","") for i in ids)
print("PER_THEME=", dict(themes))
tiers = collections.Counter(i.rsplit("_t",1)[1] for i in ids)
print("PER_TIER=", dict(tiers))
bad = [t for t in {o.get("type") for o in root.iter("objective")} if t in ("EntityKill","BlockPlace","BlockUpgrade")]
print("BAD_TYPES=", bad)
print("OBJ_TYPES=", sorted({o.get("type") for o in root.iter("objective")}))
dup = [i for i,c in collections.Counter(ids).items() if c>1]
print("DUP=", dup)
# 抽查两条
sample = [q for q in root.iter("quest") if q.get("id") in ("xin_contract_night_watch_t1","xin_contract_convoy_t6")]
for q in sample:
    print("---", q.get("id"))
    for el in list(q):
        print("   ", el.tag, el.attrib, [c.attrib for c in el])
