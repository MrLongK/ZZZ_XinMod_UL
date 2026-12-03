
# -*- coding: utf-8 -*-
from lxml import etree

PATCH = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
RITEMS = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
RBLOCKS = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\blocks.xml"
BAK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\tazas_20261112\items.xml.bak_20261112"
ITEM = "meleeToolRepairT0TazasStoneAxe"

res = []
def chk(name, cond, extra=""):
    res.append(("PASS" if cond else "FAIL", name, extra))

doc = etree.parse(PATCH)
chk("patch XML well-formed (root=%s)" % doc.getroot().tag, doc.getroot().tag == "configs")

rdoc = etree.parse(RITEMS)
hits = rdoc.xpath("/items/item[@name='%s']" % ITEM)
chk("xpath /items/item[@name='Tazas'] hits==1 on runtime merged items.xml", len(hits) == 1, "hits=%d" % len(hits))
chk("runtime item is <item> direct child of <items>", len(hits) == 1 and hits[0].getparent().tag == "items")

def act1_payload(path):
    d = etree.parse(path)
    for el in d.getroot():
        if el.tag == "append" and ITEM in (el.get("xpath") or ""):
            for pc in el.findall("property"):
                if pc.get("class") == "Action1":
                    return pc
    return None

new_a1 = act1_payload(PATCH); old_a1 = act1_payload(BAK)
chk("Action1 block present inside <append xpath=...Tazas...>", new_a1 is not None)

def kv(pc):
    out = {}
    for p in pc.findall("property"):
        out.setdefault(p.get("name"), []).append(p.get("value"))
    return out
n = kv(new_a1); o = kv(old_a1)
chk("Action1 Class == Repair (exactly 1)", n.get("Class") == ["Repair"], str(n.get("Class")))
chk("Action1 Sound_start == repair_block (new key, exactly 1)", n.get("Sound_start") == ["repair_block"], str(n.get("Sound_start")))
chk("Action1 had no Sound_start before the edit", "Sound_start" not in o)
chk("Repair_action_sound kept == nailgun_fire", n.get("Repair_action_sound") == ["nailgun_fire"])
chk("Upgrade_action_sound kept == nailgun_fire", n.get("Upgrade_action_sound") == ["nailgun_fire"])
chk("Repair_amount / Upgrade_hit_offset / Delay untouched",
    (n.get("Repair_amount") == o.get("Repair_amount")) and (n.get("Upgrade_hit_offset") == o.get("Upgrade_hit_offset")) and (n.get("Delay") == o.get("Delay")))
wl_new = n["Allowed_upgrade_items"][0].split(",")
wl_old = o["Allowed_upgrade_items"][0].split(",")
chk("whitelist: no deletion (old ⊆ new)", set(wl_old) <= set(wl_new), "old=%d new=%d" % (len(wl_old), len(wl_new)))
added = [x for x in wl_new if x not in wl_old]
chk("whitelist added set", len(added) == 4, ",".join(added))

bdoc = etree.parse(RBLOCKS)
blocks = bdoc.getroot().findall("block")
names_blocks = set(b.get("name") for b in blocks if b.get("name"))
names_items = set(i.get("name") for i in rdoc.getroot().findall("item") if i.get("name"))
resolvable = names_blocks | names_items
upg = [p.get("value") for p in bdoc.xpath("//property[@class='UpgradeBlock']/property[@name='Item']")]
upg_set = set(upg)
unres = sorted(upg_set - resolvable)
chk("4 added names are resolvable as ItemClass names (block or item)", all(a in resolvable for a in added),
    "unresolvable_added=%s" % [a for a in added if a not in resolvable])
missing_res = sorted(x for x in upg_set if x in resolvable and x not in set(wl_new))
chk("every RESOLVABLE runtime UpgradeBlock.Item is whitelisted", not missing_res, "distinct=%d missing=%s" % (len(upg_set), missing_res))
print("RUNTIME_UNRESOLVABLE_UPGRADE_ITEMS(block-side defect, out of boundary): %s" % unres)

print("\n".join("%s\t%s\t%s" % r for r in res))
print("SUMMARY\t%d PASS / %d FAIL" % (sum(1 for r in res if r[0]=="PASS"), sum(1 for r in res if r[0]=="FAIL")))
