# -*- coding: utf-8 -*-
"""迁移方案 v2：只算 base（不含 perc），正确取 Magazine_items，口径基线取该口径枪的中位数

输出对照表：每颗自研弹的「原伤害 E」「口径基线 D」「迁移后倍率」「迁移后各代表枪伤害」
"""
import sys, re, os, statistics, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
VAN = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
MODS = r"E:\Steam\steamapps\common\7 Days To Die\Mods"

xdefs = {it.get("name"): it for it in ET.parse(XC).getroot().iter("item") if it.get("name")}
vdefs = {it.get("name"): it for it in ET.parse(VAN).getroot().iter("item") if it.get("name")}

eft = set()
for d in os.listdir(MODS):
    if not d.upper().startswith("ZEF"):
        continue
    cfg = os.path.join(MODS, d, "Config")
    if not os.path.isdir(cfg):
        continue
    for f in os.listdir(cfg):
        if f.endswith(".xml"):
            try:
                for el in ET.parse(os.path.join(cfg, f)).getroot().iter("item"):
                    if el.get("name"): eft.add(el.get("name"))
            except Exception:
                pass

def prop(defs, name, key, depth=0):
    it = defs.get(name)
    if it is None or depth > 12: return None
    for c in it.iter("property"):
        if c.get("name") == key: return c.get("value")
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            return prop(defs, c.get("value").split(",")[0].strip(), key, depth + 1)
    return None

def parent(name, defs):
    it = defs.get(name)
    if it is None: return None
    v = None
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            v = c.get("value")
    return v.split(",")[0].strip() if v else None

def eff(defs, name, depth=0):
    if name is None or depth > 12 or name not in defs: return []
    seq = []
    p = parent(name, defs)
    if p: seq = eff(defs, p, depth + 1)
    seq += [(pe.get("operation"), pe.get("value"), (pe.get("tags") or ""))
            for pe in defs[name].iter("passive_effect") if pe.get("name") == "EntityDamage"]
    return seq

def base_only(defs, name):
    """只算 base_set/base_add/base_subtract（ignore perc），tags 限定项也计入（标签只影响是否匹配）"""
    b = 0.0
    for op, val, tags in eff(defs, name):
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

# 口径 → 该口径非 EFT 枪的 G 中位数
print("== 枪基线（只算 base，不乘品质 perc）与非 EFT 枪分布 ==")
by_key = collections_default = {}
by_key = {}
gun_info = {}
for n in sorted(xdefs):
    if not (n.startswith("gun") or n.startswith("ulmGun")) or n in eft: continue
    tags = (prop(xdefs, n, "Tags") or "").split(",")
    if "gun" not in tags: continue
    mag = prop(xdefs, n, "Magazine_items")
    a = mag.split(",")[0].strip() if mag else None
    k = ammo_key(a) if a else None
    G = base_only(xdefs, n)
    gun_info[n] = (a, k, G)
    if k: by_key.setdefault(k, []).append(G)
for k in sorted(by_key):
    vals = by_key[k]
    print("  %-6s 枪数=%-3d G: min=%-6s 中位=%-6s max=%-6s" % (k, len(vals), min(vals), statistics.median(vals), max(vals)))
print("  无识别弹的枪:", [n for n, v in gun_info.items() if not v[1]][:8], "共",
      sum(1 for v in gun_info.values() if not v[1]))

MED = {k: statistics.median(v) for k, v in by_key.items()}
print("\n== 口径基线 D（中位数） ==", {k: round(v, 1) for k, v in MED.items()})

print("\n== 自研弹迁移对照（倍率 = E / D - 1） ==")
rows = []
for n in sorted(xdefs):
    if not n.startswith("ammoXin"): continue
    k = ammo_key(n)
    if k is None or k not in MED: continue
    E = base_only(xdefs, n)
    d = MED[k]
    mult = (E / d - 1) if d > 0 else 0
    rows.append((n, k, round(E, 1), round(d, 1), round(mult * 100, 1)))
print("可迁移自研弹:", len(rows), "/ 58")
for r in rows[:20]:
    print("  %-32s %-5s E=%-6s D=%-6s 倍率=%s%%" % (r[0], r[1], r[2], r[3], r[4]))
print("  ..." if len(rows) > 20 else "")
missing = [n for n in sorted(xdefs) if n.startswith("ammoXin") and (ammo_key(n) not in MED)]
print("\n未能归类口径的自研弹:", missing)
