# -*- coding: utf-8 -*-
import xml.etree.ElementTree as ET
base = r"E:/Steam/steamapps/common/7 Days To Die/Mods/ZZZ_XinMod_UL/Config"
for name in ("buffs.xml", "quests.xml"):
    try:
        root = ET.parse(base + "\\" + name).getroot()
        print(name, "PARSE_OK root=", root.tag, "children=", len(list(root)))
    except Exception as e:
        print(name, "PARSE_FAIL", e)
# buff 新增 10 项核对
root = ET.parse(base + "\\buffs.xml").getroot()
names = [b.get("name") for b in root.iter("buff")]
newb = [n for n in names if n in ("buffXinEventHarvestDay","buffXinEventLootDay","buffXinEventOreDay","buffXinEventScavengerDay","buffXinEventBarterDay","buffXinEventExpDay","buffXinEventStaminaDay","buffXinEventBloodHunt","buffXinEventStealthDay","buffXinEventNightPack")]
print("NEW_BUFFS=", len(newb), newb)
# passive_effect 逐条
for b in root.iter("buff"):
    if b.get("name") in newb:
        pe = [(p.get("name"), p.get("operation"), p.get("value")) for p in b.findall("./effect_group/passive_effect")]
        dv = b.findtext("display_value")
        print(f"  {b.get('name'):30s} dv={dv} pe={pe}")
# Localization 列数核对（新增 30 行）
p = base + "\\Localization.txt"
bad = 0
lines = open(p, encoding="utf-8").read().splitlines()
for l in lines:
    if l.startswith("xin_event_") and any(k in l for k in ("harvest_day","loot_day","ore_day","scavenger_day","barter_day","exp_day","stamina_day","blood_hunt","stealth_day","night_pack")):
        if len(l.split(",")) != 19:
            bad += 1
print("LOC_BAD_COLCOUNT=", bad)
