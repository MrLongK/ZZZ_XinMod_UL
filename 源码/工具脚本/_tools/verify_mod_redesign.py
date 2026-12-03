# -*- coding: utf-8 -*-
"""验证：枪管/枪口三场景 + 弹匣容量首位 + 配件等级(HasQuality) + 装弹速度保留

模拟引擎逻辑（ItemClassModifier.GetModsForItem，反编译 ICM.cs:36）：
  可选 = installable_tags 与武器 tags 有交集
        && blocked_tags 与武器 tags 无交集
        && 已装配件的 modifier_tags 集合里不含本件 modifier_tags
槽数 = ModSlots 被动值（ItemValue.cs:351）
"""
import io
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
ITEMS = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
ULITEMS = r"E:\Steam\steamapps\common\7 Days To Die\Mods\UndeadLegacy\Config\items.xml"

MUZZLE_IDS = ["modGunXinCompensator", "modGunXinConcussiveBrake",
              "modGunXinSubsonicSuppressor", "modGunDragonBreath"]
BARREL_IDS = ["modGunXinHollowPointChamber", "modGunXinHeavySlugBarrel", "modGunXinExecutionerTrigger",
              "modGunXinBreachBarrel", "modGunXinMarksmanBarrel", "modGunXinChromeBarrel",
              "modGunXinCarbineBarrel", "modGunXinAKChromeBarrel", "modGunXinHeatSinkBarrel",
              "modGunXinRifledSlugBarrel"]
MAG_IDS = ["modGunXinShotgunDrum", "modGunXinAmmoSaver", "modGunXinStormMagazine",
           "modGunXinBeltFeeder", "modGunXinQuickDrawKit", "modGunXinDoubleStackMag",
           "modGunXinIntegralFeed"]

t = etree.parse(MOD)
mods = {}
for m in t.xpath("//item_modifier[@type='attachment']"):
    n = m.get("name")
    mods[n] = {
        "inst": set(filter(None, (m.get("installable_tags") or "").split(","))),
        "mt": set(filter(None, (m.get("modifier_tags") or "").split(","))),
        "bl": set(filter(None, (m.get("blocked_tags") or "").split(","))),
        "node": m,
    }


def weapon_tags(name):
    it = etree.parse(ITEMS).xpath("//item[@name='%s']" % name)
    if not it:
        return None, None
    tags = it[0].xpath("property[@name='Tags']")
    if not tags:
        return None, None
    return set(filter(None, tags[0].get("value").split(","))), it[0]


def modslots_orig(item, quality):
    """按原版口径 value=1,1,1,2,2,3 / tier=1..6"""
    vals = item.xpath("effect_group/passive_effect[@name='ModSlots']")
    if not vals:
        return 0
    v = vals[0].get("value")
    tier = vals[0].get("tier")
    if not tier:
        return int(float(v))
    seg = [float(x) for x in v.split(",")]
    pts = [int(float(x)) for x in tier.split(",")]
    for i, p in enumerate(pts):
        if quality <= p:
            return int(seg[min(i, len(seg) - 1)])
    return int(seg[-1])


def can_install(modname, wtags, installed_mtags):
    md = mods[modname]
    if not (md["inst"] & wtags):
        return False, "installable_tags 与武器 tags 无交集"
    if md["bl"] & wtags:
        return False, "blocked_tags 命中武器 tags: %s" % (md["bl"] & wtags)
    if md["mt"] & installed_mtags:
        return False, "与已装件的 modifier_tags 冲突: %s" % (md["mt"] & installed_mtags)
    return True, "OK"


print("=" * 70)
print("V1/V2 分类核查")
for n in MUZZLE_IDS:
    print("  枪口件 %-28s modifier_tags=%s" % (n, ",".join(sorted(mods[n]["mt"]))))
for n in BARREL_IDS:
    print("  枪管件 %-28s modifier_tags=%s" % (n, ",".join(sorted(mods[n]["mt"]))))

print("=" * 70)
print("V3 三场景装配模拟（原版口径 ModSlots）")
for wname in ["gunRifleT3SniperRifle", "gunMGT1AK47", "gunRifleT1HuntingRifle"]:
    wtags, item = weapon_tags(wname)
    if wtags is None:
        print("  %s: 未在 items.xml 找到" % wname)
        continue
    for q in (6,):
        slots = modslots_orig(item, q)
        barrel = "modGunXinHollowPointChamber"
        muzzle = "modGunXinCompensator"
        ok_b, r_b = can_install(barrel, wtags, set())
        ok_m, r_m = can_install(muzzle, wtags, set())
        # 装枪管后，枪口是否仍可选
        ok_m2, r_m2 = can_install(muzzle, wtags, mods[barrel]["mt"])
        ok_b2, r_b2 = can_install(barrel, wtags, mods[muzzle]["mt"])
        print("  %s (品质%d → %d 槽)" % (wname, q, slots))
        print("     只装枪管: %s (%s) | 只装枪口: %s (%s)" % (ok_b, r_b, ok_m, r_m))
        print("     装枪管后再看枪口: %s (%s)" % (ok_m2, r_m2))
        print("     装枪口后再看枪管: %s (%s)" % (ok_b2, r_b2))
        both = ok_m2 and ok_b2
        print("     并存结论: 选择器层面=%s；槽位层面=%s（%d槽）" % (
            both, "可并存" if slots >= 2 else "不足，提示槽位已满", slots))

print("=" * 70)
print("V3b 品质分档 → 槽数 → 枪管+枪口能否并存（引擎 ModSlots 规则）")
for wname in ["gunRifleT3SniperRifle", "gunMGT1AK47", "gunRifleT1HuntingRifle", "gunShotgunT2PumpShotgun"]:
    wtags, item = weapon_tags(wname)
    if wtags is None:
        print("  %s: 未找到" % wname)
        continue
    table = []
    for q in (1, 2, 3, 4, 5, 6):
        s = modslots_orig(item, q)
        table.append("Q%d=%d槽" % (q, s))
    print("  %-26s %s" % (wname, "  ".join(table)))

print("=" * 70)
print("V2b 双占件（同时占用枪管+枪口）")
for n in ["modGunXinIntegralSuppressor", "modGunXinIntegralFeed"]:
    print("  %-28s modifier_tags=%s blocked=%s" % (
        n, ",".join(sorted(mods[n]["mt"])), ",".join(sorted(mods[n]["bl"]))))

print("=" * 70)
print("V4 弹匣类首个被动效果必须是 MagazineSize(正)")
for n in MAG_IDS:
    m = mods[n]["node"]
    first = None
    for g in m.xpath("effect_group"):
        for p in g.xpath("passive_effect"):
            first = p
            break
        if first is not None:
            break
    if first is None:
        print("  %-28s 无 passive_effect" % n)
        continue
    nm = first.get("name"); op = first.get("operation"); val = first.get("value")
    v0 = float(val.split(",")[0])
    good = (nm == "MagazineSize" and v0 > 0)
    print("  %-28s 首个=%s[%s]=%s → %s" % (n, nm, op, val, "PASS" if good else "FAIL"))

print("=" * 70)
print("V5 配件等级：每件是否有「非 tiered」的数值组（HasQuality 前提）")
bad = []
for n in sorted(mods):
    node = mods[n]["node"]
    has_tiered_numeric = False
    for g in node.xpath("effect_group"):
        if g.xpath("passive_effect") and not g.xpath("triggered_effect") and g.get("tiered") != "false":
            has_tiered_numeric = True
    if not has_tiered_numeric:
        bad.append(n)
print("  等级生效件数 = %d / %d" % (len(mods) - len(bad), len(mods)))
if bad:
    print("  未生效（无被动效果或以触发组为主）:", bad)

print("=" * 70)
print("V6 装弹速度（ReloadSpeedMultiplier）是否仍存在")
for n in sorted(mods):
    node = mods[n]["node"]
    pe = node.xpath(".//passive_effect[@name='ReloadSpeedMultiplier']")
    if pe:
        print("  %-28s reload=%s" % (n, ",".join(x.get("value") for x in pe)))
