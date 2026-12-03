# -*- coding: utf-8 -*-
"""应用迁移：伤害基线归枪、自研弹改倍率（--dry 只输出对照表，不落盘）

规则
  D(口径基准) = max(该口径默认弹的 XmlCache 链值, Data 原版值)；两者为 0 时取该口径代表枪的基线 G
  · 自研弹：`EntityDamage base_set E` → `EntityDamage perc_add (E/D - 1)`（E 保留原值，倍率四舍五入到千分位）
  · 缺基线枪：append `EntityDamage base_add D`（G=0 的枪才补）
  · 原版弹中仍自给绝对伤害的（霰弹 3 颗）：同规则改倍率，并给霰弹枪补基线
迁移后：该枪伤害 = 基线 G(+D) × 弹倍率，绝对值随枪变化，弹种强弱排序保留。
"""
import sys, re, os, io, shutil, datetime, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
VAN = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
MODS = r"E:\Steam\steamapps\common\7 Days To Die\Mods"
MINE = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
BAK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups"

xdefs = {it.get("name"): it for it in ET.parse(XC).getroot().iter("item") if it.get("name")}
vdefs = {it.get("name"): it for it in ET.parse(VAN).getroot().iter("item") if it.get("name")}

eft = set()
for d in os.listdir(MODS):
    if not d.upper().startswith("ZEF"): continue
    cfg = os.path.join(MODS, d, "Config")
    if not os.path.isdir(cfg): continue
    for f in os.listdir(cfg):
        if not f.endswith(".xml"): continue
        try:
            for el in ET.parse(os.path.join(cfg, f)).getroot().iter("item"):
                if el.get("name"): eft.add(el.get("name"))
        except Exception: pass

def prop(defs, n, key, depth=0):
    it = defs.get(n)
    if it is None or depth > 12: return None
    for c in it.iter("property"):
        if c.get("name") == key: return c.get("value")
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            return prop(defs, c.get("value").split(",")[0].strip(), key, depth + 1)
    return None

def eff(defs, n, depth=0):
    if n is None or depth > 12 or n not in defs: return []
    seq = []
    p = None
    for c in defs[n]:
        if c.tag == "property" and c.get("name") == "Extends": p = c.get("value")
    if p: seq = eff(defs, p.split(",")[0].strip(), depth + 1)
    seq += [(pe.get("operation"), pe.get("value"), (pe.get("tags") or ""))
            for pe in defs[n].iter("passive_effect") if pe.get("name") == "EntityDamage"]
    return seq

def base_only(defs, n):
    b = 0.0
    for op, val, _ in eff(defs, n):
        try: v = float(str(val).split(",")[0])
        except Exception: continue
        if op == "base_set": b = v
        elif op == "base_add": b += v
        elif op == "base_subtract": b -= v
    return b

BASE_MAP = {"9mm": "ammo9mmBulletBall", "762": "ammo762mmBulletBall", "10mm": "ulmAmmo10mmRoundST",
            "44": "ammo44MagnumBulletBall", "556": "ulmAmmo556mmRoundST", "792": "ulmAmmo792mmRoundST",
            "12ga": "ammoShotgunShell", "50cal": "ulmAmmo50CalRoundST",
            "arrow": "ammoArrowStone", "bolt": "ammoCrossbowBoltStone"}
REF_GUN = {"9mm": "gunHandgunT1Pistol", "762": "gunMGT1AK47", "10mm": "gunHandgunT3SMG5",
           "44": "gunHandgunT2Magnum44", "556": "gunMGT2TacticalAR", "792": "gunRifleT3SniperRifle",
           "12ga": "gunShotgunT2PumpShotgun", "50cal": "ulmGunKineticSniperRifleM82",
           "arrow": None, "bolt": None}

def ammo_key(n):
    nl = n.lower()
    if "9mm" in nl: return "9mm"
    if "762" in nl or "7.62" in nl: return "762"
    if "10mm" in nl: return "10mm"
    if "44" in nl: return "44"
    if "556" in nl or "5.56" in nl: return "556"
    if "792" in nl or "7.92" in nl: return "792"
    if "12gauge" in nl or "shotgun" in nl: return "12ga"
    if "50cal" in nl: return "50cal"
    if "arrow" in nl: return "arrow"
    if "bolt" in nl: return "bolt"
    return None

# ---- 口径基准 D ----
D = {}
for k, ammo in BASE_MAP.items():
    x, v = base_only(xdefs, ammo), base_only(vdefs, ammo)
    d = max(x, v)
    g = REF_GUN[k]
    if d <= 0 and g:
        d = base_only(xdefs, g)
    D[k] = d
print("== 口径基准 D ==")
for k in BASE_MAP:
    print("  %-6s D=%-8s (默认弹 XmlCache=%s / Data=%s / 代表枪=%s G=%s)"
          % (k, round(D[k], 2), round(base_only(xdefs, BASE_MAP[k]), 2), round(base_only(vdefs, BASE_MAP[k]), 2),
             REF_GUN[k], round(base_only(xdefs, REF_GUN[k]), 2) if REF_GUN[k] else "-"))

# ---- 待迁移自研弹 ----
rows = []
for n in sorted(xdefs):
    if not n.startswith("ammoXin"): continue
    k = ammo_key(n)
    if k is None or D.get(k, 0) <= 0:
        rows.append((n, k, base_only(xdefs, n), None, None)); continue
    E = base_only(xdefs, n)
    mult = round(E / D[k] - 1, 3)
    rows.append((n, k, E, D[k], mult))
print("\n== 自研弹迁移对照（E=原绝对伤害，D=口径基准，mult=新倍率） ==")
ok = [r for r in rows if r[4] is not None]
bad = [r for r in rows if r[4] is None]
print("可迁移 %d 颗 / 需人工处理 %d 颗" % (len(ok), len(bad)))
for r in ok:
    print("  %-32s %-5s E=%-6s D=%-6s mult=%-8s -> 代表枪伤害 %s"
          % (r[0], r[1], r[2], r[3], r[4], round(r[3] * (1 + r[4]), 1)))
for r in bad:
    print("  [跳过] %-30s key=%s E=%s（无口径基准）" % (r[0], r[1], r[2]))

# ---- 缺基线枪 ----
need_base = []
for n in sorted(xdefs):
    if not (n.startswith("gun") or n.startswith("ulmGun")) or n in eft: continue
    tags = (prop(xdefs, n, "Tags") or "").split(",")
    if "gun" not in tags: continue
    G = base_only(xdefs, n)
    if G > 0: continue
    mag = prop(xdefs, n, "Magazine_items")
    a = mag.split(",")[0].strip() if mag else None
    k = ammo_key(a) if a else None
    need_base.append((n, a, k, D.get(k, 0)))
print("\n== 缺基线枪（G=0）需补 base_add ==", len(need_base))
for r in need_base:
    print("  %-32s mag=%-26s key=%-5s 补 %s" % (r[0], r[1] or "-", r[2], r[3]))
