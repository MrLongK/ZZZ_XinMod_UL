
# -*- coding: utf-8 -*-
import hashlib, sys
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"

TR = {
"Sharp": "直接提高近戰傷害、不看目標任何屬性。近戰傷害 +10%（品質1）→ +45%（品質90）。只能裝入近戰武器。",
"GiantSlayer": "近戰傷害 +2%（品質1）→ +8%（品質90）。僅對輻射喪屍生效。命中必定使目標易傷 20 秒——期間對其造成的每次傷害額外追加「目標最大生命 35%」。只能裝入近戰武器。",
"ArmorPierce": "只削低目標護甲、不附帶額外傷害或任何負面狀態。目標護甲 -5%（品質1）→ -20%（品質90）。只能裝入近戰武器。",
"Execute": "命中必定給目標打上處決標記 20 秒。標記期間若目標生命低於 35%、下一次命中額外追加「目標最大生命 25%」並消耗標記。本身不加近戰傷害。只能裝入近戰武器。",
"FireAspect": "命中必定點燃目標：每秒 5~10 點持續傷害（隨品質）、持續 8 秒。同時近戰傷害 +3%（品質1）→ +18%（品質90）。只能裝入近戰武器。",
"FrostAspect": "命中必定凍緩目標、持續 8 秒（大幅降低其移動速度）。本身不加傷害。只能裝入近戰武器。",
"PoisonBlade": "命中必定使目標中毒：每秒 5~10 點持續傷害（隨品質）、持續 8 秒。本身不加傷害。只能裝入近戰武器。",
"Bleed": "命中必定使目標流血、持續 8 秒（持續掉血）。本身不加傷害。只能裝入近戰武器。",
"Lightning": "命中必定使目標感電、持續 8 秒（每秒約 6 點電擊傷害）。本身不加傷害。只能裝入近戰武器。",
"BloodDrinker": "按造成傷害的比例回血。吸血 +5%（品質1）→ +15%（品質90）。只能裝入近戰武器。",
"ManaDrinker": "提高揮砍時的體力回復速度。體力回復 +5%（品質1）→ +15%（品質90）。只能裝入近戰武器。",
"Knockback": "命中必定把目標擊倒、持續 20 秒。本身不加傷害。只能裝入近戰武器。",
"Stun": "命中必定震懾目標、持續 20 秒。本身不加傷害。只能裝入近戰武器。",
"Cripple": "命中必定致殘目標：其攻擊速度 -50%、持續 20 秒。本身不加傷害。只能裝入近戰武器。",
"Disarm": "命中必定削弱目標：其造成的傷害 -40%、持續 20 秒。本身不加傷害。只能裝入近戰武器。",
"Loot": "提高搜刮容器的戰利品數量。戰利品數量 +10%（品質1）→ +30%（品質90）。只能裝入工具。",
"Durability": "減緩耐久損耗。耐久損耗 -15%（品質1）→ -45%（品質90）。只能裝入近戰武器。",
"XPRepair": "提高獲得的經驗。經驗獲取 +5%（品質1）→ +10%（品質90）。只能裝入近戰武器。",
"Scavenger": "提高擊殺後的掉落機率。掉落機率 +10%（品質1）→ +30%（品質90）。只能裝入工具。",
"Immortal": "大幅減緩耐久損耗。耐久損耗 -25%（品質1）→ -50%（品質90）。只能裝入防具。",
"Lightweight": "降低揮砍體力消耗。體力消耗 -15%（品質1）→ -45%（品質90）。只能裝入防具。",
"Swift": "提高移動速度。移動速度 +5%（品質1）→ +15%（品質90）。只能裝入近戰武器。",
"Nimble": "提高攻擊速度。攻擊速度 +5%（品質1）→ +15%（品質90）。只能裝入防具。",
"Onslaught": "近戰傷害 +3%（品質1）→ +9%（品質90）。擊殺時必定獲得「猛攻」增益 20 秒：攻擊速度 +25%、傷害 +15%。只能裝入近戰武器。",
"SoulHarvest": "近戰傷害 +3%（品質1）→ +12%（品質90）。擊殺時必定獲得「靈魂收割」增益 45 秒：傷害 +2%（同名增益覆蓋、不疊加）。只能裝入近戰武器。",
"NightWalker": "僅在夜間生效的近戰傷害加成。夜晚近戰傷害 +5%（品質1）→ +15%（品質90）。只能裝入近戰武器。",
"Thorns": "物理減傷 +5%（品質1）→ +15%（品質90）。被擊中時必定讓攻擊者流血 8 秒。只能裝入近戰武器。",
"FrostSpike": "物理減傷 +5%（品質1）→ +15%（品質90）。被擊中時必定凍緩攻擊者 8 秒。只能裝入近戰武器。",
"Rebound": "物理減傷 +5%（品質1）→ +15%（品質90）。被擊中時必定擊倒攻擊者 20 秒。只能裝入近戰武器。",
"Guard": "降低受到的物理傷害。物理減傷 +15%（品質1）→ +30%（品質90）。只能裝入防具。",
}
DEP = ["UndeadSlayer","BeastSlayer","Dragonslayer","Density","HeavyBlow","PerfectStrike","WildLore","Might",
       "Combo","Charge","Berserk","Echo","ExecutionerBreath","BloodMoon","Dawn","HellInfusion","RainBaptism"]
DEP_TR = "（已廢棄，無法獲取）"

for k, v in TR.items():
    if "," in v or '"' in v:
        print("BAD", k, v); sys.exit(1)

raw = open(P, "rb").read()
lines = raw.decode("utf-8").split("\n")
if lines[-1] == "": lines = lines[:-1]
assert len(lines) == 3523, len(lines)

changed = []
for i, ln in enumerate(lines):
    cols = ln.split(",")
    if len(cols) != 19: continue
    key = cols[0]
    if not (key.startswith("xinMod_Ench_") and key.endswith("Desc")): continue
    inner = key[len("xinMod_Ench_"):-len("Desc")]
    new_tr = DEP_TR if inner in DEP else TR[inner]
    if "," in new_tr or '"' in new_tr:
        print("BAD TR", key); sys.exit(1)
    old = cols[18]
    cols[18] = new_tr
    lines[i] = ",".join(cols)
    if old != new_tr:
        changed.append((i+1, key, old, new_tr))

out = "\n".join(lines) + "\n"
assert out.count("\n") == 3523
for i, ln in enumerate(lines, 1):
    if ln.count(",") != 18 and i not in (2866, 3173, 3483):
        print("COL FAIL", i); sys.exit(1)
open(P, "wb").write(out.encode("utf-8"))
new = open(P, "rb").read()
print("bytes", len(new), "md5", hashlib.md5(new).hexdigest(), "lines", new.decode("utf-8").count("\n"))
print("changed rows", len(changed))
for ln, key, o, n in changed:
    print(f"L{ln} {key}\n  old19: {o}\n  new19: {n}")
