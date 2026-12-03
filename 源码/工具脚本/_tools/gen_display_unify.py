
# -*- coding: utf-8 -*-
"""统一自研配件物品窗口显示：配件侧 d 属性 + ui_display 显示表。
plan 模式只出缺口表/对照表；--apply 才改盘。"""
import re, json, os, sys, shutil, datetime, xml.etree.ElementTree as ET

G  = r"E:\Steam\steamapps\common\7 Days To Die"
M  = G + r"\Mods\ZZZ_XinMod_UL\Config"
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112"

# ---- 行规格：顺序即显示顺序；icon/title_key 全部取自已验证存在的名字 ----
# (key, 效果名列表, d名, icon, title_key, 强制dtype, 正向增益)
ROWSPEC = [
 ("EntityDamage",      ["EntityDamage"],                    "dEntityDamage",    "symbol_damage",        "statEntityDamage",        "Percent", True),
 ("BlockDamage",       ["BlockDamage"],                     "dBlockDamage",     "symbol_damage_block",  "statBlockDamage",         "Percent", True),
 ("AttacksPerMinute",  ["AttacksPerMinute"],                "dAttacksPerMinute","symbol_attack_speed",  "statAttacksPerMinute",    "Percent", True),
 ("RoundsPerMinute",   ["RoundsPerMinute"],                 "dRoundsPerMinute", "symbol_attack_speed",  "statRoundsPerMinute",     "Percent", True),
 ("MagazineSize",      ["MagazineSize"],                    "dMagazineSize",    "symbol_ammo_clip",     "statMagazineSize",        None,      True),
 ("ReloadSpeed",       ["ReloadSpeedMultiplier"],           "dReloadSpeed",     "symbol_loading",       "xinStatReloadSpeed",      "Percent", False),
 ("WeaponHandling",    ["WeaponHandling"],                  "dWeaponHandling",  "symbol_handling",      "statWeaponHandling",      "Percent", False),
 ("Recoil",            ["KickDegreesVerticalMin","KickDegreesVerticalMax","KickDegreesHorizontalMin","KickDegreesHorizontalMax"],
                                                            "dRecoil",          "symbol_recoil",        "xinStatRecoil",           "Percent", False),
 ("SpreadAiming",      ["SpreadMultiplierAiming"],          "dSpreadAiming",    "symbol_aim",           "xinStatSpreadAiming",     "Percent", False),
 ("SpreadHip",         ["SpreadMultiplierHip"],             "dSpreadHip",       "symbol_aim",           "xinStatSpreadHip",        "Percent", False),
 ("SpreadBurst",       ["IncrementalSpreadMultiplier"],     "dSpreadBurst",     "symbol_aim",           "xinStatSpreadBurst",      "Percent", False),
 ("SpreadMove",        ["SpreadMultiplierRunning"],         "dSpreadMove",      "symbol_aim",           "xinStatSpreadMove",       "Percent", False),
 ("SpreadWalk",        ["SpreadMultiplierWalking"],         "dSpreadWalk",      "symbol_aim",           "xinStatSpreadWalk",       "Percent", False),
 ("SpreadDegrees",     ["SpreadDegreesVertical","SpreadDegreesHorizontal"], "dSpreadDegrees","symbol_aim","xinStatSpreadDegrees",  "Percent", False),
 ("MaxRange",          ["MaxRange"],                        "dMaxRange",        "symbol_aim",           "statMaxRange",            "Percent", True),
 ("DamageFalloffRange",["DamageFalloffRange"],              "dFalloffRange",    "symbol_aim",           "statDamageFalloffRange",  "Percent", True),
 ("ProjectileVelocity",["ProjectileVelocity"],              "dProjectileVelocity","symbol_velocity",    "statProjectileVelocity",  "Percent", True),
 ("Noise",             ["NoiseMultiplier"],                 "dNoise",           "symbol_noise",         "statNoiseReduction",      "Percent", False),
 ("DegradationPerUse", ["DegradationPerUse"],               "dDegradationPerUse","symbol_durability",   "statDegradationPerUse",   "Percent", False),
 ("DegradationMax",    ["DegradationMax"],                  "dDegradationMax",  "symbol_durability",    "statDegradationMax",      "Percent", True),
 ("MoveSpeed",         ["WalkSpeed","RunSpeed"],            "dMoveSpeed",       "ui_game_symbol_run",   "xinStatMoveSpeed",        "Percent", True),
 ("WalkSpeed",         ["WalkSpeed"],                       "dWalkSpeed",       "ui_game_symbol_run",   "xinStatWalkSpeed",        "Percent", True),
 ("RunSpeed",          ["RunSpeed"],                        "dRunSpeed",        "ui_game_symbol_run",   "statRunSpeed",            "Percent", True),
 ("Mobility",          ["Mobility"],                        "dMobility",        "ui_game_symbol_pack_mule","statMobility",         "Percent", True),
 ("StaminaLoss",       ["StaminaLoss"],                     "dStaminaLoss",     "symbol_stamina",       "statStaminaLoss",         "Percent", False),
 ("StaminaChangeOT",   ["StaminaChangeOT"],                 "dStaminaChangeOT", "symbol_stamina",       "statStaminaChangeOT",     "Percent", True),
 ("PlayerExpGain",     ["PlayerExpGain"],                   "dPlayerExpGain",   "symbol_star",          "statPlayerExpGain",       "Percent", True),
 ("TargetArmor",       ["TargetArmor"],                     "dTargetArmor",     "symbol_shield",        "statTargetArmor",         "Percent", False),
 ("PhysicalDamageResist",["PhysicalDamageResist"],          "dPhysicalDamageResist","symbol_shield",    "statPhysicalDamageResist", "Percent", True),
 ("HealthSteal",       ["HealthSteal"],                     "dHealthSteal",     "symbol_health",        "xinStatHealthSteal",      "Percent", True),
 ("LootQuantity",      ["LootQuantity"],                    "dLootQuantity",    "symbol_box",           "xinStatLootQuantity",     "Percent", True),
 ("LootDropProb",      ["LootDropProb"],                    "dLootDropProb",    "symbol_box",           "xinStatLootDropProb",     "Percent", True),
 ("HarvestCount",      ["HarvestCount"],                    "dHarvestCount",    "symbol_gather_resources","xinStatHarvestCount",   "Percent", True),
]
PROC_CHANCE_ROW = ("ProcChance", "dProcChance", "ui_game_symbol_check", "xinStatProcChance", "Percent", True)
MERGED = {k: eafs for k, eafs, *_ in ROWSPEC if len(eafs) > 1}
# 参与合并的效果名 -> 合并键（优先合并，失败则单列）
MERGE_KEYS = {e: k for k, eafs, *_ in ROWSPEC if len(eafs) > 1 for e in eafs}
EFFECT_TO_SPEC = {}
for _s in ROWSPEC:                      # 合并组在单列组之前 -> 首次写入即优先
    for _e in _s[1]:
        EFFECT_TO_SPEC.setdefault(_e, _s)

SKIP_EFF = {"BurstRoundCount"}   # base_set 机械值，按事实库不得做成百分比
MAX_ROWS = 7

def fmt_pct_num(v):
    s = ("%.4f" % v).rstrip("0").rstrip(".")
    return s if s else "0"

def max_from_value(vals, dtype):
    last = vals[-1]
    if dtype == "Integer":
        return fmt_pct_num(abs(last))
    return fmt_pct_num(abs(last) * 100)

def parse_mods(path):
    txt = open(path, encoding="utf-8-sig").read()
    blocks = []
    for m in re.finditer(r"<item_modifier\b[^>]*>.*?</item_modifier>", txt, re.S):
        blocks.append((m.start(), m.end(), m.group(0)))
    return txt, blocks

def block_info(b):
    name = re.search(r'<item_modifier name="([^"]+)"', b).group(1)
    props = dict(re.findall(r'<property name="([^"]+)" value="([^"]*)"/>', b))
    dvs = re.findall(r'<display_value ([^>]*)/>', b)
    effs = []
    for em in re.finditer(r'<passive_effect ([^>]*)/>', b):
        attrs = dict(re.findall(r'(\w+)="([^"]*)"', em.group(1)))
        effs.append(attrs)
    rolls = re.findall(r'<requirement name="RandomRoll"[^>]*value="(\d+)"/>', b)
    return name, props, dvs, effs, rolls

def value_list(v):
    return [float(x) for x in v.split(",") if x.strip() != ""]

def build_rows(effs, rolls):
    rows, seen = [], {}
    kickN = ["KickDegreesVerticalMin", "KickDegreesVerticalMax", "KickDegreesHorizontalMin", "KickDegreesHorizontalMax"]
    kv = {e.get("name"): e.get("value") for e in effs if e.get("name") in kickN}
    split_kick = bool(kv) and (kv.get(kickN[0]) != kv.get(kickN[2]))
    for e in effs:
        nm, op, val = e.get("name"), e.get("operation"), e.get("value")
        if nm in SKIP_EFF or op == "base_set":
            continue
        spec = EFFECT_TO_SPEC.get(nm)
        if spec is None:
            continue
        key = spec[0]
        if key == "Recoil" and split_kick:
            if nm in kickN[:2]:
                k2, dd, tt = "RecoilVert", "dRecoilVert", "xinStatRecoilVert"
            else:
                k2, dd, tt = "RecoilHoriz", "dRecoilHoriz", "xinStatRecoilHoriz"
            if k2 in seen:
                continue
            seen[k2] = len(rows)
            rows.append({"key": k2, "d": dd, "icon": spec[3], "title": tt, "dtype": "Percent",
                         "value": val, "plus": spec[6], "order": ROWSPEC.index(spec)})
            continue
        if key in seen:
            if rows[seen[key]]["value"] == val:
                continue
            rows.append({"key": nm, "d": "d" + nm, "icon": spec[3], "title": spec[4],
                         "dtype": "Percent", "value": val, "plus": spec[6],
                         "order": ROWSPEC.index(spec)})
            continue
        dtype = spec[5]
        if dtype is None:
            dtype = "Integer" if op == "base_add" else "Percent"
        seen[key] = len(rows)
        rows.append({"key": key, "d": spec[2], "icon": spec[3], "title": spec[4],
                     "dtype": dtype, "value": val, "plus": spec[6], "order": ROWSPEC.index(spec)})
    if not rows and rolls:
        rows.append({"key": "ProcChance", "d": PROC_CHANCE_ROW[1], "icon": PROC_CHANCE_ROW[2],
                     "title": PROC_CHANCE_ROW[3], "dtype": "Percent",
                     "value": "%.3f" % (float(rolls[0]) / 100.0), "plus": True, "order": 900})
    rows.sort(key=lambda r: r["order"])
    return rows[:MAX_ROWS]

SIG = None
def new_display_type(name, old):
    if old:
        return re.sub(r"^modXin", "xinMod", old)
    m = re.match(r"xinMod_Ench_(.+)$", name)
    return "xinEnch" + m.group(1) if m else "xinMod" + name.replace("modGunXin", "").replace("mod", "")

txt, blocks = parse_mods(M + r"\item_modifiers.xml")
assert len(blocks) == 63, len(blocks)
plan = []
for s, e, b in blocks:
    name, props, dvs, effs, rolls = block_info(b)
    rows = build_rows(effs, rolls)
    old = props.get("DisplayType")
    plan.append({"name": name, "old_dt": old, "new_dt": new_display_type(name, old),
                 "rows": rows, "dvs": dvs, "props": props,
                 "span": [s, e]})

DEF_MAJOR = {}
sig = lambda q: tuple((r["key"], r["dtype"]) for r in q["rows"])
for p in plan:
    DEF_MAJOR.setdefault(p["new_dt"], {}).setdefault(sig(p), []).append(p)
for t, groups in DEF_MAJOR.items():
    if len(groups) < 2:
        continue
    major = max(groups, key=lambda g: len(groups[g]))
    for g, qs in groups.items():
        if g == major:
            continue
        for q in qs:
            suf = re.sub(r"^(xinMod_Ench_|modGunXin|modGun|mod)", "", q["name"])
            q["new_dt"] = ("xinEnch" + suf) if t.startswith("xinEnch") else (t + suf)
types = {}
for p in plan:
    types.setdefault(p["new_dt"], []).append(p)
coll = {t: [q["name"] for q in qs] for t, qs in types.items() if len(qs) > 1}
print("modifiers:", len(plan), "| 显示类型:", len(types))
print("每个类型被多个配件共用:", coll)
print("无任何属性行的配件:", [p["name"] for p in plan if not p["rows"]])
print("行数分布:", {len(p["rows"]): sum(1 for q in plan if len(q["rows"]) == len(p["rows"])) for p in plan})
json.dump(plan, open(BK + r"\plan.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

# 缺口表
gaps = []
for p in plan:
    name, rows, dvs = p["name"], p["rows"], p["dvs"]
    if not p["old_dt"]:
        st = "B 半" if dvs else "A 旧"
    elif p["old_dt"] in ("xinEnchDmg","xinEnchAtkSpeed","xinEnchBlockDmg","xinEnchMobility","xinEnchStamCost","xinEnchStamRegen","xinEnchXpGain","xinEnchDur","xinEnchTargetArmor","xinEnchPdr","xinEnchHealthSteal","xinEnchLootQty","xinEnchLootProb","xinEnchHarvest"):
        st = "C 全（表在但 name 缺 #）"
    else:
        st = "A 旧（有 DisplayType 无表）" if not dvs else "A 旧 + display_value"
    gaps.append((name, st, p["old_dt"] or "-", p["new_dt"], len(rows),
                 ",".join(r["d"] for r in rows) or "-"))
with open(BK + r"\gap_table.md", "w", encoding="utf-8") as f:
    f.write("| # | 配件(item_modifier) | 当前状态 | 旧 DisplayType | 新 DisplayType | 需 d 属性 | 行数 |\n")
    f.write("|---|---|---|---|---|---|---|\n")
    for i, g in enumerate(gaps, 1):
        f.write("| %d | %s | %s | %s | %s | %s | %d |\n" % (i, g[0], g[1], g[2], g[3], g[5], g[4]))

# 四列对照表：配件 -> 被动效果 -> d 属性 -> display_entry
with open(BK + r"\four_col_table.md", "w", encoding="utf-8") as f:
    f.write("| 配件 | 被动效果(name/op/value) | d 属性 | display_entry |\n|---|---|---|---|\n")
    for p in plan:
        for r in p["rows"]:
            f.write("| %s | %s | %s=%s | %s → #%s max=%s icon=%s title=%s %s |\n" %
                    (p["name"], r["key"], r["d"], r["value"], p["new_dt"], r["d"],
                     max_from_value(value_list(r["value"]), r["dtype"]), r["icon"], r["title"], r["dtype"]))
print("plan ok ->", BK)

# ---------- apply 阶段 ----------
NEW_KEYS = [
 ("xinStatReloadSpeed",    "Reload Speed",         "装填速度",       "裝填速度"),
 ("xinStatRecoil",         "Recoil",               "后坐力",         "後坐力"),
 ("xinStatSpreadAiming",   "Aim Spread",           "开镜散布",       "開鏡散布"),
 ("xinStatSpreadHip",      "Hip-fire Spread",      "腰射散布",       "腰射散布"),
 ("xinStatSpreadBurst",    "Sustained-fire Spread", "连射扩散",      "連射擴散"),
 ("xinStatSpreadMove",     "Moving Spread",         "移动散布",       "移動散布"),
 ("xinStatSpreadWalk",     "Walking Spread",        "行走散布",       "行走散布"),
 ("xinStatSpreadDegrees",  "Base Spread",           "基础散布角",     "基礎散布角"),
 ("xinStatMoveSpeed",      "Movement Speed",        "移动速度",       "移動速度"),
 ("xinStatProcChance",     "Trigger Chance",        "命中触发概率",   "命中觸發機率"),
]

def rewrite_block(b, p):
    lines = [ln for ln in b.split("\n") if "<display_value" not in ln]
    dt_re = re.compile(r'^\s*<property name="DisplayType" value="[^"]*"/>$')
    ind = "\t\t"
    hit = None
    for i, ln in enumerate(lines):
        if dt_re.match(ln):
            hit = i; break
    if hit is not None:
        ind = re.match(r"^(\s*)", lines[hit]).group(1)
        lines[hit] = '%s<property name="DisplayType" value="%s"/>' % (ind, p["new_dt"])
    else:
        lastp = max(i for i, ln in enumerate(lines) if ln.strip().startswith("<property "))
        ind = re.match(r"^(\s*)", lines[lastp]).group(1)
        lines.insert(lastp + 1, '%s<property name="DisplayType" value="%s"/>' % (ind, p["new_dt"]))
    dlines, seen = [], set()
    for r in p["rows"]:
        if r["d"] in seen:
            continue
        seen.add(r["d"])
        dlines.append('%s<property name="%s" value="%s"/>' % (ind, r["d"], r["value"]))
    ins = next((i for i, ln in enumerate(lines) if "<effect_group" in ln), None)
    if ins is None:
        ins = len(lines) - 1
    for ln in reversed(dlines):
        lines.insert(ins, ln)
    return "\n".join(lines)

def entry_line(r):
    m = max_from_value(value_list(r["value"]), r["dtype"])
    neg = any(x < 0 for x in value_list(r["value"]))
    extra = 'negative_preferred="true"' if neg else 'display_leading_plus="true"'
    return ('\t\t\t<display_entry name="#%s" max="%s" icon="%s" title_key="%s" %s display_type="%s"/>'
            % (r["d"], m, r["icon"], r["title"], extra, r["dtype"]))

def build_ui_display(types):
    out = ['<?xml version="1.0" encoding="UTF-8"?>', "<configs>", "",
           "\t<!-- ===== 自研配件统一数值栏（配件侧 d 属性 + item_display_info） ===== -->",
           "\t<!-- 机制：display_entry name=\"#dXxx\" 由 UL 的 XUiC_ULM_ItemInfoWindow 解析为物品自身",
           "\t     property dXxx（ULM_Items.GetProperty），带逗号的值按品质 1..90 线性插值，",
           "\t     与 passive_effect 的 value/tier=\"1,90\" 同源 -> 显示值与实效一致。",
           "\t     ⚠ 仅 UL 生效：纯原版没有 # 前缀解析，这些行会读到 0。 -->",
           '\t<append xpath="/ui_display_info/item_display">']
    for t in sorted(types):
        rows = types[t][0]["rows"]
        out.append('\t\t<item_display_info display_type="%s" display_group="modAttire">' % t)
        for r in rows:
            out.append(entry_line(r))
        out.append("\t\t</item_display_info>")
    out += ["\t</append>", "</configs>", ""]
    return "\n".join(out)

def apply_all():
    raw = open(BK + r"\item_modifiers.xml", "rb").read()
    bom = raw.startswith(b"\xef\xbb\xbf")
    src = raw.decode("utf-8-sig")
    parts, pos = [], 0
    for p, (s, e, b) in zip(plan, blocks):
        parts.append(src[pos:s]); parts.append(rewrite_block(b, p)); pos = e
    parts.append(src[pos:])
    newtxt = "".join(parts)
    data = newtxt.encode("utf-8")
    open(M + r"\item_modifiers.xml", "wb").write((b"\xef\xbb\xbf" if bom else b"") + data)
    types = {}
    for q in plan:
        types.setdefault(q["new_dt"], []).append(q)
    open(M + r"\ui_display.xml", "w", encoding="utf-8").write(build_ui_display(types) + "\n")
    # Localization：只补本文件缺的键
    locpath = M + r"\Localization.txt"
    raw2 = open(locpath, "rb").read()
    bom2 = raw2.startswith(b"\xef\xbb\xbf")
    loc = raw2.decode("utf-8-sig")
    have = set(ln.split(",")[0] for ln in loc.split("\n") if ln.strip())
    newrows = []
    for k, en, cn, tw in NEW_KEYS:
        if k in have:
            continue
        newrows.append("%s,ui_display,Item stat,,,%s,%s%s,%s" % (k, en, "," * 11, cn, tw))
    if newrows:
        if not loc.endswith("\n"):
            loc += "\n"
        loc += "\n".join(newrows) + "\n"
        open(locpath, "wb").write((b"\xef\xbb\xbf" if bom2 else b"") + loc.encode("utf-8"))
    return len(newrows), len(types)

if "--apply" in sys.argv:
    nk, nt = apply_all()
    print("已写入：item_modifiers.xml / ui_display.xml / Localization.txt")
    print("新增本地化键行:", nk, "| display_type 数:", nt)