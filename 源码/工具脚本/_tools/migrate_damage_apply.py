# -*- coding: utf-8 -*-
"""落地：伤害基线归枪 + 自研弹改倍率（--dry 预览，不带参数则落盘）

改动清单
  A. 本模组 items.xml 内 55 颗自研弹：`EntityDamage base_set E` → `perc_add (E/G-1)`
  B. 本模组 items.xml 末尾追加：缺基线枪（G=0）补 `EntityDamage base_add D`
  C. 本模组 items.xml 末尾追加：原版霰弹 3 颗（Shell/Slug/BreachingSlug）的同口径迁移
  D. 跳过：炮塔弹（炮塔不读弹药 effect）、火箭/激光/爆炸弹（机制特殊）、EFT 物品

G = 口径代表枪的基线（XmlCache 实测，含 Extends 链）；结果 = G × (1+倍率) = 原弹设计伤害 E
"""
import sys, re, os, io, shutil, datetime, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

XC = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
MODS = r"E:\Steam\steamapps\common\7 Days To Die\Mods"
MINE = os.path.join(MODS, r"ZZZ_XinMod_UL\Config\items.xml")
BAK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups"

xdefs = {it.get("name"): it for it in ET.parse(XC).getroot().iter("item") if it.get("name")}
eft = set()
for d in os.listdir(MODS):
    if not d.upper().startswith("ZEF"): continue
    cfg = os.path.join(MODS, d, "Config")
    if not os.path.isdir(cfg): continue
    for f in os.listdir(cfg):
        if f.endswith(".xml"):
            try:
                for el in ET.parse(os.path.join(cfg, f)).getroot().iter("item"):
                    if el.get("name"): eft.add(el.get("name"))
            except Exception: pass

def prop(n, key, depth=0):
    it = xdefs.get(n)
    if it is None or depth > 12: return None
    for c in it.iter("property"):
        if c.get("name") == key: return c.get("value")
    p = None
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends": p = c.get("value")
    return prop(p.split(",")[0].strip(), key, depth + 1) if p else None

def base_only(n, depth=0):
    it = xdefs.get(n)
    if it is None or depth > 12: return 0.0
    b = 0.0
    p = None
    for c in it:
        if c.tag == "property" and c.get("name") == "Extends": p = c.get("value")
    if p: b = base_only(p.split(",")[0].strip(), depth + 1)
    for pe in it.iter("passive_effect"):
        if pe.get("name") != "EntityDamage": continue
        try: v = float(str(pe.get("value")).split(",")[0])
        except Exception: continue
        op = pe.get("operation")
        if op == "base_set": b = v
        elif op == "base_add": b += v
        elif op == "base_subtract": b -= v
    return b

# 口径：代表枪 + 基准弹（用于识别缺基线枪需要补多少）
CAL = {
    "9mm":  ("gunHandgunT1Pistol", 32.0),
    "762":  ("gunMGT1AK47", 47.0),
    "10mm": ("gunHandgunT3SMG5", 30.0),
    "44":   ("gunHandgunT2Magnum44", 70.0),
    "556":  ("gunMGT2TacticalAR", 108.0),
    "792":  ("gunRifleT3SniperRifle", 310.0),
    "12ga": ("gunShotgunT2PumpShotgun", 18.0),
    "50cal":("ulmGunKineticSniperRifleM82", 340.0),
    "arrow":("gunBowT1WoodenBow", 80.0),
    "bolt": ("gunBowT1IronCrossbow", 50.0),
}
G = {k: (base_only(v[0]) if v[0] in xdefs else 0.0) for k, v in CAL.items()}
D = {k: v[1] for k, v in CAL.items()}          # 该口径「默认弹」当前伤害（补基线用）
print("== 口径代表枪基线 G 与默认弹伤害 D ==")
for k in CAL:
    print("  %-6s %-30s G=%-8s D=%-6s" % (k, CAL[k][0], round(G[k], 2), D[k]))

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

SKIP = ("JunkTurret",)   # 炮塔弹：炮塔不读弹药 effect_group（SPEC 事实 143）

raw = io.open(MINE, encoding="utf-8-sig").read()
lines = raw.split("\n")
out, cur_item, changes, skipped = [], None, [], []
need_base_guns = {}

# 逐行改写自研弹的 EntityDamage
pat_item = re.compile(r'<item\s+name="([^"]+)"')
pat_dmg = re.compile(r'<passive_effect name="EntityDamage" operation="base_set" value="([^"]+)"')
for ln in lines:
    m = pat_item.search(ln)
    if m: cur_item = m.group(1)
    if cur_item and cur_item.startswith("ammoXin") and not any(s in cur_item for s in SKIP):
        k = ammo_key(cur_item)
        md = pat_dmg.search(ln)
        if md and k and (G.get(k, 0) > 0 or D.get(k, 0) > 0):
            E = float(md.group(1))
            base = G[k] if G[k] > 0 else D.get(k, 0)
            if base <= 0:
                skipped.append((cur_item, "无基线"))
                out.append(ln); continue
            mult = round((G[k] + E) / base - 1, 3)
            ln = ln.replace(md.group(0),
                            '<passive_effect name="EntityDamage" operation="perc_add" value="%s"' % mult)
            changes.append((cur_item, k, E, G[k], mult, round((G[k] if G[k] > 0 else D.get(k, 0)) * (1 + mult), 1)))
    out.append(ln)

print("\n== 跳过 %d 颗: %s" % (len(skipped), [x[0] for x in skipped]))
print("\n== 自研弹改写 %d 颗（E=原值, G=代表枪基线, 倍率, 迁移后代表枪伤害） ==" % len(changes))
for c in changes:
    print("  %-32s %-5s E=%-5s G=%-6s 倍率=%-8s -> %s" % (c[0], c[1], c[2], c[3], c[4], c[5]))

# 缺基线枪（G=0）
for n in sorted(xdefs):
    if not (n.startswith("gun") or n.startswith("gunBow")) or n in eft: continue
    tags = (prop(n, "Tags") or "").split(",")
    if "gun" not in tags: continue
    if base_only(n) > 0: continue
    mag = prop(n, "Magazine_items")
    a = mag.split(",")[0].strip() if mag else None
    k = ammo_key(a) if a else None
    if k: need_base_guns[n] = (a, k, D[k])

print("\n== 需补基线的枪（G=0） %d 把 ==" % len(need_base_guns))
for n, v in need_base_guns.items():
    print("  %-32s mag=%-24s key=%-5s 补 base_add %s" % (n, v[0] or "-", v[1], v[2]))

if "--dry" in sys.argv:
    print("\n[dry] 未落盘。")
    sys.exit(0)

# ---- 生成追加段 ----
blocks = ["", "<!-- ============ 伤害基线归枪：缺基线枪补基线 + 原版霰弹同口径迁移（2026-11-08） ============ -->",
          "<!-- 机制：伤害基线由枪提供（EntityDamage 被动值），弹药只给相对倍率（perc_add）；",
          "     自研弹的 base_set 已在本文件内改为 perc_add（原值/代表枪基线 - 1）。 -->"]
for n, v in need_base_guns.items():
    blocks.append('\t<append xpath="/items/item[@name=\'%s\']">\n'
                  '\t\t<effect_group tiered="false" name="XinGunBaseDamage">\n'
                  '\t\t\t<passive_effect name="EntityDamage" operation="base_add" value="%s"/>\n'
                  '\t\t</effect_group>\n'
                  '\t</append>' % (n, v[2]))

# (物品名, 原 value 原文字符串, 原伤害, 基准)
SHOTGUN_MIG = [("ammoShotgunShell", "18", 18.0, 18.0), ("ammoShotgunSlug", "100", 100.0, 18.0),
               ("ammoShotgunBreachingSlug", "90", 90.0, 18.0)]
for name, rawval, E, base in SHOTGUN_MIG:
    mult = round(E / base - 1, 3)
    blocks.append('\t<set xpath="/items/item[@name=\'%s\']//passive_effect[@name=\'EntityDamage\' and @operation=\'base_set\']/@operation">perc_add</set>\n'
                  '\t<set xpath="/items/item[@name=\'%s\']//passive_effect[@name=\'EntityDamage\' and @operation=\'perc_add\' and @value=\'%s\']/@value">%s</set>'
                  % (name, name, rawval, mult))
blocks.append("")

new_raw = "\n".join(out)
assert new_raw.rstrip().endswith("</configs>"), "末尾不是 </configs>"
idx = new_raw.rstrip().rfind("</configs>")
new_raw = new_raw[:idx] + "\n".join(blocks) + "\n" + new_raw[idx:]

ET.fromstring(new_raw.encode("utf-8"))   # 合法性校验
ts = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
bak = os.path.join(BAK, "items.xml.bak_%s_dmgun" % ts)
shutil.copy2(MINE, bak)
io.open(MINE, "w", encoding="utf-8", newline="").write(new_raw)
print("\n[ok] 备份 ->", bak)
print("[ok] 自研弹改写 %d 颗 | 补基线枪 %d 把 | 霰弹迁移 %d 颗" % (len(changes), len(need_base_guns), len(SHOTGUN_MIG)))
