# -*- coding: utf-8 -*-
"""迁移方案 dry-run：伤害基线归枪、弹药只做差分修正

设计（用户选定：纯 XML / 全量 / 保持现量级）：
  · 枪侧补基线：每把非 EFT 枪 append `EntityDamage base_add D`
      D = 该枪默认弹的「原伤害」（XmlCache 链值优先，被 UL 抹掉则回退 Data 原版值）
  · 弹药侧改差分：每颗非 EFT 普通枪弹的 `base_set E` → `base_add (E - D)`
  · 迁移后总伤害 = G(枪链基线) + D(我们补的) + (E - D) = G + E  ← 与原值完全一致
    其中原值 = 弹 E + 枪 G（当前叠加关系）
排除：EFT 模组物品（ZEFT*/ZEFTX* 定义）、爆炸弹/火箭/激光/炮塔弹（非普通枪弹或机制特殊）
"""
import sys, re, os, collections, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
VAN = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
MODS = r"E:\Steam\steamapps\common\7 Days To Die\Mods"

# ---------- 物品来源（哪些物品由 EFT 模组定义） ----------
eft_items = set()
for d in os.listdir(MODS):
    if not d.upper().startswith("ZEF"):
        continue
    cfg = os.path.join(MODS, d, "Config")
    if not os.path.isdir(cfg):
        continue
    for f in os.listdir(cfg):
        if not f.endswith(".xml"):
            continue
        try:
            root = ET.parse(os.path.join(cfg, f)).getroot()
        except Exception:
            continue
        for el in root.iter("item"):
            n = el.get("name")
            if n:
                eft_items.add(n)
print("EFT 模组定义的物品数:", len(eft_items))

# ---------- 继承链解析（父在前） ----------
xdefs = {it.get("name"): it for it in ET.parse(XC).getroot().iter("item") if it.get("name")}
vdefs = {it.get("name"): it for it in ET.parse(VAN).getroot().iter("item") if it.get("name")}

def prop(defs, name, key, depth=0):
    it = defs.get(name)
    if it is None or depth > 12:
        return None
    for c in it:
        if c.tag == "property" and c.get("name") == key:
            return c.get("value")
    p = None
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            p = c.get("value"); break
    if p:
        return prop(defs, p.split(",")[0].strip(), key, depth + 1)
    return None

def effects(defs, name, depth=0):
    it = defs.get(name)
    if it is None or depth > 12:
        return []
    seq = []
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends":
            seq = effects(defs, c.get("value").split(",")[0].strip(), depth + 1)
            break
    seq += [(pe.get("operation"), pe.get("value"), (pe.get("tags") or ""))
            for pe in it.iter("passive_effect") if pe.get("name") == "EntityDamage"]
    return seq

def base_of(defs, name):
    b, p = 0.0, 1.0
    for op, val, tags in effects(defs, name):
        if tags:
            continue
        try:
            v = float(str(val).split(",")[0])
        except Exception:
            continue
        if op == "base_set": b = v
        elif op == "base_add": b += v
        elif op == "base_subtract": b -= v
        elif op == "perc_set": p = v
        elif op == "perc_add": p += v
        elif op == "perc_subtract": p -= v
    return b * p

# ---------- 口径 → 默认弹 ----------
BASE_MAP = {
    "9mm": "ammo9mmBulletBall", "762": "ammo762mmBulletBall", "10mm": "ulmAmmo10mmRoundST",
    "44": "ammo44MagnumBulletBall", "556": "ulmAmmo556mmRoundST", "792": "ulmAmmo792mmRoundST",
    "12ga": "ammoShotgunShell", "50cal": "ulmAmmo50CalRoundST",
    "arrow": "ammoArrowStone", "bolt": "ammoCrossbowBoltStone",
}
# 默认弹「原伤害」：XmlCache 有值就用，被 UL 抹成 0 则回退 Data 原版
def base_dmg(key):
    n = BASE_MAP[key]
    x = base_of(xdefs, n)
    v = base_of(vdefs, n)
    return x if x > 0 else v, x, v

print("\n== 口径默认弹基准 D（XmlCache / Data） ==")
D = {}
for k in BASE_MAP:
    d, x, v = base_dmg(k)
    D[k] = d
    print("  %-6s %-26s D=%-6s (XmlCache=%s / Data=%s)" % (k, BASE_MAP[k], round(d, 3), round(x, 3), round(v, 3)))

# ---------- 枪 ----------
def weapon_ammo(name):
    mag = prop(xdefs, name, "Magazine_items")
    if not mag:
        return None
    return mag.split(",")[0].strip()

def ammo_key(name):
    n = name.lower()
    if "9mm" in n: return "9mm"
    if "762" in n or "7.62" in n: return "762"
    if "10mm" in n: return "10mm"
    if "44" in n and "mag" in n or n.startswith("ammo44") or "44magnum" in n: return "44"
    if "556" in n or "5.56" in n: return "556"
    if "792" in n or "7.92" in n or "8mm" in n: return "792"
    if "12gauge" in n or "shotgun" in n: return "12ga"
    if "50cal" in n: return "50cal"
    if "arrow" in n: return "arrow"
    if "bolt" in n: return "bolt"
    return None

guns = []
for n in sorted(xdefs):
    if not (n.startswith("gun") or n.startswith("ulmGun")):
        continue
    if n in eft_items:
        continue
    tags = (prop(xdefs, n, "Tags") or "").split(",")
    if "gun" not in tags:
        continue
    a = weapon_ammo(n)
    key = ammo_key(a) if a else None
    G = base_of(xdefs, n)
    guns.append((n, a, key, round(G, 2), round(D.get(key, 0), 2) if key else None))
print("\n非 EFT 枪: %d 把 | 有默认可识别弹: %d | 无可识别弹: %d"
      % (len(guns), sum(1 for g in guns if g[2]), sum(1 for g in guns if not g[2])))
print("样例:")
for g in guns[:10]:
    print("  %-32s mag=%-26s key=%-6s G=%-6s D=%s" % (g[0], (g[1] or "-"), g[2], g[3], g[4]))

# ---------- 弹药（待迁移：自己有绝对伤害的普通枪弹） ----------
SKIP_PAT = re.compile(r"(rocket|laser|junk|Exploding|Frag|HE$|Breaching|Projectile)", re.I)
print("\n== 待迁移弹药明细 ==")
rows = []
for n in sorted(xdefs):
    if not (n.startswith("ammo") or n.startswith("ulmAmmo")):
        continue
    if n in eft_items or "Projectile" in n or SKIP_PAT.search(n):
        continue
    key = ammo_key(n)
    if key is None:
        continue
    E = base_of(xdefs, n)
    if E <= 0:
        continue
    rows.append((n, key, round(E, 2), round(D[key], 2), round(E - D[key], 2),
                 "自研" if n.startswith("ammoXin") else "原版/UL"))
print("待迁移弹 %d 颗（自研 %d / 原版 %d）"
      % (len(rows), sum(1 for r in rows if r[5] == "自研"), sum(1 for r in rows if r[5] != "自研")))
for r in rows[:12]:
    print("  %-30s key=%-5s E=%-6s D=%-6s 偏移=%-6s [%s]" % r)
if len(rows) > 12:
    print("  ... 共", len(rows), "条")
