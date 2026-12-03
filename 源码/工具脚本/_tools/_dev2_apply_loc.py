
# -*- coding: utf-8 -*-
import hashlib, sys
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
DEP_ZH = "（已废弃，无法获取）"
DEP_EN = "Deprecated — cannot be obtained."

T = {
"Sharp": ("Raw weapon damage bonus with no target condition. Melee damage +10% at quality 1 up to +45% at quality 90. Melee weapons only.",
          "直接提高近战伤害、不看目标任何属性。近战伤害 +10%（品质1）→ +45%（品质90）。只能装入近战武器。"),
"GiantSlayer": ("Adds melee damage and marks the target. Melee damage +2% at quality 1 up to +8% at quality 90. Applies only to radiated zombies. Every hit applies a 20 second vulnerability - for its duration each hit deals extra damage equal to 35% of the target max health. Melee weapons only.",
          "近战伤害 +2%（品质1）→ +8%（品质90）。仅对辐射丧尸生效。命中必定使目标易伤 20 秒——期间对其造成的每次伤害额外追加「目标最大生命 35%」。只能装入近战武器。"),
"ArmorPierce": ("Lowers target armor only - no extra damage and no debuff. Target armor -5% at quality 1 down to -20% at quality 90. Melee weapons only.",
          "只削低目标护甲、不附带额外伤害或任何负面状态。目标护甲 -5%（品质1）→ -20%（品质90）。只能装入近战武器。"),
"Execute": ("Every hit marks the target for 20 seconds. While marked a hit on a target below 35% health adds extra damage equal to 25% of its max health and consumes the mark. No flat melee damage bonus. Melee weapons only.",
          "命中必定给目标打上处决标记 20 秒。标记期间若目标生命低于 35%、下一次命中额外追加「目标最大生命 25%」并消耗标记。本身不加近战伤害。只能装入近战武器。"),
"FireAspect": ("Every hit ignites the target: 5 to 10 health per second scaling with quality for 8 seconds. Also adds melee damage +3% at quality 1 up to +18% at quality 90. Melee weapons only.",
          "命中必定点燃目标：每秒 5~10 点持续伤害（随品质）、持续 8 秒。同时近战伤害 +3%（品质1）→ +18%（品质90）。只能装入近战武器。"),
"FrostAspect": ("Every hit chills the target for 8 seconds with heavily reduced movement speed. No damage bonus. Melee weapons only.",
          "命中必定冻缓目标、持续 8 秒（大幅降低其移动速度）。本身不加伤害。只能装入近战武器。"),
"PoisonBlade": ("Every hit poisons the target: 5 to 10 health per second scaling with quality for 8 seconds. No damage bonus. Melee weapons only.",
          "命中必定使目标中毒：每秒 5~10 点持续伤害（随品质）、持续 8 秒。本身不加伤害。只能装入近战武器。"),
"Bleed": ("Every hit makes the target bleed for 8 seconds - damage over time. No damage bonus. Melee weapons only.",
          "命中必定使目标流血、持续 8 秒（持续掉血）。本身不加伤害。只能装入近战武器。"),
"Lightning": ("Every hit shocks the target for 8 seconds: about 6 health per second as electrical damage. No damage bonus. Melee weapons only.",
          "命中必定使目标感电、持续 8 秒（每秒约 6 点电击伤害）。本身不加伤害。只能装入近战武器。"),
"BloodDrinker": ("Heals you for a share of the damage dealt. Health steal +5% at quality 1 up to +15% at quality 90. Melee weapons only.",
          "按造成伤害的比例回血。吸血 +5%（品质1）→ +15%（品质90）。只能装入近战武器。"),
"ManaDrinker": ("Faster stamina regeneration while swinging. Stamina regen +5% at quality 1 up to +15% at quality 90. Melee weapons only.",
          "提高挥砍时的体力回复速度。体力回复 +5%（品质1）→ +15%（品质90）。只能装入近战武器。"),
"Knockback": ("Every hit knocks the target down for 20 seconds. No damage bonus. Melee weapons only.",
          "命中必定把目标击倒、持续 20 秒。本身不加伤害。只能装入近战武器。"),
"Stun": ("Every hit stuns the target for 20 seconds. No damage bonus. Melee weapons only.",
          "命中必定震慑目标、持续 20 秒。本身不加伤害。只能装入近战武器。"),
"Cripple": ("Every hit cripples the target: its attack speed -50% for 20 seconds. No damage bonus. Melee weapons only.",
          "命中必定致残目标：其攻击速度 -50%、持续 20 秒。本身不加伤害。只能装入近战武器。"),
"Disarm": ("Every hit weakens the target: its damage dealt -40% for 20 seconds. No damage bonus. Melee weapons only.",
          "命中必定削弱目标：其造成的伤害 -40%、持续 20 秒。本身不加伤害。只能装入近战武器。"),
"Loot": ("More loot from containers. Loot quantity +10% at quality 1 up to +30% at quality 90. Tools only.",
          "提高搜刮容器的战利品数量。战利品数量 +10%（品质1）→ +30%（品质90）。只能装入工具。"),
"Durability": ("Slows durability loss. Durability loss -15% at quality 1 down to -45% at quality 90. Melee weapons only.",
          "减缓耐久损耗。耐久损耗 -15%（品质1）→ -45%（品质90）。只能装入近战武器。"),
"XPRepair": ("More experience gained. XP gain +5% at quality 1 up to +10% at quality 90. Melee weapons only.",
          "提高获得的经验。经验获取 +5%（品质1）→ +10%（品质90）。只能装入近战武器。"),
"Scavenger": ("Higher drop chance from kills. Loot drop chance +10% at quality 1 up to +30% at quality 90. Tools only.",
          "提高击杀后的掉落概率。掉落概率 +10%（品质1）→ +30%（品质90）。只能装入工具。"),
"Immortal": ("Greatly slows durability loss. Durability loss -25% at quality 1 down to -50% at quality 90. Armor only.",
          "大幅减缓耐久损耗。耐久损耗 -25%（品质1）→ -50%（品质90）。只能装入防具。"),
"Lightweight": ("Less stamina per swing. Stamina cost -15% at quality 1 down to -45% at quality 90. Armor only.",
          "降低挥砍体力消耗。体力消耗 -15%（品质1）→ -45%（品质90）。只能装入防具。"),
"Swift": ("Increases movement speed. Movement speed +5% at quality 1 up to +15% at quality 90. Melee weapons only.",
          "提高移动速度。移动速度 +5%（品质1）→ +15%（品质90）。只能装入近战武器。"),
"Nimble": ("Increases attack speed. Attacks per minute +5% at quality 1 up to +15% at quality 90. Armor only.",
          "提高攻击速度。攻击速度 +5%（品质1）→ +15%（品质90）。只能装入防具。"),
"Onslaught": ("Melee damage +3% at quality 1 up to +9% at quality 90. On a kill you always gain Onslaught for 20 seconds: attack speed +25% and damage +15%. Melee weapons only.",
          "近战伤害 +3%（品质1）→ +9%（品质90）。击杀时必定获得「猛攻」增益 20 秒：攻击速度 +25%、伤害 +15%。只能装入近战武器。"),
"SoulHarvest": ("Melee damage +3% at quality 1 up to +12% at quality 90. On a kill you always gain Soul Harvest for 45 seconds: damage +2% (refreshes and does not stack). Melee weapons only.",
          "近战伤害 +3%（品质1）→ +12%（品质90）。击杀时必定获得「灵魂收割」增益 45 秒：伤害 +2%（同名增益覆盖、不叠加）。只能装入近战武器。"),
"NightWalker": ("Melee damage bonus that only works at night. Night-time melee damage +5% at quality 1 up to +15% at quality 90. Melee weapons only.",
          "仅在夜间生效的近战伤害加成。夜晚近战伤害 +5%（品质1）→ +15%（品质90）。只能装入近战武器。"),
"Thorns": ("Physical damage resistance +5% at quality 1 up to +15% at quality 90. When you are hit the attacker always starts bleeding for 8 seconds. Melee weapons only.",
          "物理减伤 +5%（品质1）→ +15%（品质90）。被击中时必定让攻击者流血 8 秒。只能装入近战武器。"),
"FrostSpike": ("Physical damage resistance +5% at quality 1 up to +15% at quality 90. When you are hit the attacker is chilled for 8 seconds. Melee weapons only.",
          "物理减伤 +5%（品质1）→ +15%（品质90）。被击中时必定冻缓攻击者 8 秒。只能装入近战武器。"),
"Rebound": ("Physical damage resistance +5% at quality 1 up to +15% at quality 90. When you are hit the attacker is knocked down for 20 seconds. Melee weapons only.",
          "物理减伤 +5%（品质1）→ +15%（品质90）。被击中时必定击倒攻击者 20 秒。只能装入近战武器。"),
"Guard": ("Less physical damage taken. Physical damage resistance +15% at quality 1 up to +30% at quality 90. Armor only.",
          "降低受到的物理伤害。物理减伤 +15%（品质1）→ +30%（品质90）。只能装入防具。"),
}
DEP = ["UndeadSlayer","BeastSlayer","Dragonslayer","Density","HeavyBlow","PerfectStrike","WildLore","Might",
       "Combo","Charge","Berserk","Echo","ExecutionerBreath","BloodMoon","Dawn","HellInfusion","RainBaptism"]

def bad(s):
    for ch in [",", '"', "\\t"]:
        if ch in s:
            return ch
    return None

for k, (en, zh) in T.items():
    for s in (en, zh):
        b = bad(s)
        if b:
            print("BAD CHAR", repr(b), "in", k, s); sys.exit(1)

raw = open(P, "rb").read()
txt = raw.decode("utf-8")
lines = txt.split("\n")
if lines and lines[-1] == "":
    lines = lines[:-1]
assert len(lines) == 3523, len(lines)
orig_lines = list(lines)

report = []
seen = 0
for i, ln in enumerate(lines):
    cols = ln.split(",")
    if len(cols) != 19:
        continue
    key = cols[0]
    if not (key.startswith("xinMod_Ench_") and key.endswith("Desc")):
        continue
    inner = key[len("xinMod_Ench_"):-len("Desc")]
    seen += 1
    if inner in DEP:
        en, zh = DEP_EN, DEP_ZH
    elif inner in T:
        en, zh = T[inner]
    else:
        print("UNKNOWN KEY", key); sys.exit(1)
    old_en, old_zh = cols[5], cols[17]
    cols[5], cols[17] = en, zh
    lines[i] = ",".join(cols)
    report.append((i + 1, key, old_en, old_zh, en, zh))
if seen != 47:
    print("SEEN", seen); sys.exit(1)

out = "\n".join(lines) + "\n"
assert out.count("\n") == 3523
# 全文件列数校验：与原版一致的「引号包裹含逗号」例外行集合必须完全相同（本改动不得新增/减少例外）
bad_before = [i for i, ln in enumerate(orig_lines, 1) if ln.count(",") != 18]
bad_after  = [i for i, ln in enumerate(lines, 1) if ln.count(",") != 18]
if bad_before != bad_after:
    print("COLCHK FAIL diff", set(bad_after) ^ set(bad_before)); sys.exit(1)
print("quote-comma exception lines (unchanged):", bad_before)
for i, ln in enumerate(lines, 1):
    if i not in bad_after and ln.count(",") != 18:
        pass
open(P, "wb").write(out.encode("utf-8"))
new = open(P, "rb").read()
print("OLD md5 f60be3cff87f4827f64cc20ab187e53b bytes", len(raw))
print("NEW md5", hashlib.md5(new).hexdigest(), "bytes", len(new), "lines", new.decode("utf-8").count("\n"))
print("changed rows", len(report))
for row in report:
    ln, key, oe, oz, ne, nz = row
    print(f"--- L{ln} {key}")
    print(f"  old_en: {oe}")
    print(f"  new_en: {ne}")
    print(f"  old_zh: {oz}")
    print(f"  new_zh: {nz}")
