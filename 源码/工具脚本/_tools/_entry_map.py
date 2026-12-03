
import re, json, collections
G = r"E:\Steam\steamapps\common\7 Days To Die"
NEED = ["EntityDamage","BlockDamage","DegradationPerUse","DegradationMax","MagazineSize","RoundsPerMinute",
"ReloadSpeedMultiplier","AttacksPerMinute","WeaponHandling","KickDegreesVerticalMin","KickDegreesHorizontalMax",
"SpreadMultiplierAiming","SpreadMultiplierHip","IncrementalSpreadMultiplier","MaxRange","DamageFalloffRange",
"ProjectileVelocity","NoiseMultiplier","Mobility","WalkSpeed","RunSpeed","PlayerExpGain","TargetArmor",
"PhysicalDamageResist","StaminaLoss","StaminaChangeOT","HealthSteal","LootQuantity","LootDropProb","HarvestCount",
"SpreadDegreesVertical","SpreadMultiplierRunning","SpreadMultiplierWalking"]
out = collections.defaultdict(list)
for tag, path in (("ul", G+r"\Mods\UndeadLegacy\Config\ui_display.xml"), ("va", G+r"\Data\Config\ui_display.xml")):
    txt = open(path, encoding="utf-8-sig", errors="replace").read()
    for m in re.finditer(r"<display_entry(.*?)/>", txt, re.S):
        a = m.group(1)
        nm = re.search(r'name="(.*?)"', a)
        if not nm: continue
        if nm.group(1) in NEED:
            out[nm.group(1)].append((tag, " ".join(a.split())))
with open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_entry_map.txt","w",encoding="utf-8") as f:
    for k in NEED:
        f.write("### " + k + "\n")
        for tag, a in out[k][:4]: f.write(f"  [{tag}] {a}\n")
        if not out[k]: f.write("  (none)\n")
print("done", {k: len(v) for k,v in out.items()})
