# -*- coding: utf-8 -*-
"""离线验证：枪口/枪管共存判定（按反编译真值，非猜测）

判定链（V2.6 反编译）：
  AddPartToItem / CanSwap（XUiM_AssembleItem.cs:118-160 / XUiC_ItemPartStack.cs:83-137）
    ① 武器自身 Tags 命中新件 blocked_tags            -> 拒绝
    ② 武器自身 Tags 与 installable_tags 无交集       -> 拒绝（installable_tags 为空 = 装不上）
    ③ 已装配件与新件 modifier_tags 交集数 >= MaxModsAllowed(默认 1) -> 拒绝
    ④ 武器 Modifications 数组有空槽（= ModSlots 被动值）-> 才能装
  注：blocked_tags 永远对「武器自身 Tags」，与已装件无关；ModifierTags 映射到 ItemClassModifier.ItemTags。
"""
import io, sys, xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")

VANILLA = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\item_modifiers.xml"
MINE = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
CACHE_ITEMS = (r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml")
XCACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"


def tagset(s):
    return set(t for t in (s or "").split(",") if t)


class Mod:
    def __init__(self, el):
        self.name = el.get("name")
        self.inst = tagset(el.get("installable_tags"))
        self.mt = tagset(el.get("modifier_tags"))
        self.bl = tagset(el.get("blocked_tags"))
        self.mm = 1
        for c in el:
            if c.tag == "property" and c.get("name") == "MaxModsAllowed":
                self.mm = int(c.get("value"))
    def __repr__(self):
        return self.name


mods = {}
# 1) 原版（含 UL 的 set：只换子内容，元素属性保留 -> 属性即可视为原版值）
for el in ET.parse(VANILLA).getroot().iter("item_modifier"):
    if el.get("name"):
        mods[el.get("name")] = Mod(el)

# 2) 本模组：append 的新件 + 末尾 set 覆盖属性
mine = ET.parse(MINE).getroot()
for ap in mine.findall("append"):
    for el in ap.iter("item_modifier"):
        if el.get("name"):
            mods[el.get("name")] = Mod(el)
for st in mine.findall("set"):
    xp = st.get("xpath") or ""
    if "/@" in xp and "modifier_tags" in xp:
        nm = xp.split("@name='")[1].split("'")[0]
        if nm in mods:
            mods[nm].mt = tagset((st.text or "").strip())

# 3) 武器 tags（用 XmlCache 最终数据；不存在则退化为原版）
wpath = XCACHE if __import__("os").path.exists(XCACHE) else CACHE_ITEMS
weapons = {}
for it in ET.parse(wpath).getroot().iter("item"):
    n = it.get("name") or ""
    if n.startswith("gun") or n.startswith("ulmGun"):
        t = None
        for c in it:
            if c.tag == "property" and c.get("name") == "Tags":
                t = c.get("value")
        if t:
            weapons[n] = tagset(t)


def can_install(new, wtags, installed):
    if wtags & new.bl:
        return False, "blocked_tags 命中武器 tag %s" % sorted(wtags & new.bl)
    if not (wtags & new.inst):
        return False, "installable_tags 不匹配武器 tags"
    cnt = sum(1 for m in installed if new.mt & m.mt)
    if cnt >= new.mm:
        return False, "同槽已满(%d/%d)" % (cnt, new.mm)
    return True, "ok"


BARREL = ["modGunXinChromeBarrel", "modGunXinMarksmanBarrel", "modGunXinAKChromeBarrel",
          "modGunXinCarbineBarrel", "modGunBarrelExtender", "modShotgunSawedOffBarrel"]
MUZZLE = ["modGunMuzzleBrake", "modGunSoundSuppressorSilencer", "modGunXinCompensator",
          "modGunXinSubsonicSuppressor", "modGunXinConcussiveBrake", "modGunChoke",
          "modGunDuckbill", "modGunXinDragonBreath"]
INTEGRAL = "modGunXinIntegralSuppressor"
FEED = "modGunXinIntegralFeed"

GUNS = ["gunMGT1AK47", "gunRifleT1HuntingRifle", "gunRifleT3SniperRifle",
        "gunShotgunT2PumpShotgun", "gunHandgunT1Pistol"]

print("== 件属性终值（本模组 + 原版/UL 覆盖后）==")
for n in ["modGunMuzzleBrake", "modGunSoundSuppressorSilencer", "modGunChoke", "modGunDuckbill",
          "modGunBarrelExtender", "modShotgunSawedOffBarrel", INTEGRAL]:
    m = mods[n]
    print("  %-34s modifier_tags=%-32s blocked=%s max=%d" % (m.name, ",".join(sorted(m.mt)) or "-", ",".join(sorted(m.bl)), m.mm))

fails = []
print("\n== 场景矩阵 ==")
for g in GUNS:
    if g not in weapons:
        print("  [skip] %s 不在数据中" % g); continue
    wt = weapons[g]
    # 选该枪装得上的枪口/枪管代表
    b = next((mods[x] for x in BARREL if wt & mods[x].inst), None)
    mu = next((mods[x] for x in MUZZLE if wt & mods[x].inst), None)
    row = []
    ok, why = can_install(b, wt, []) if b else (False, "无可用枪管件")
    row.append(("只装枪管(%s)" % (b and b.name or "-"), ok, why))
    ok2, why2 = can_install(mu, wt, []) if mu else (False, "无可用枪口件")
    row.append(("只装枪口(%s)" % (mu and mu.name or "-"), ok2, why2))
    if b and mu:
        ok3, w3 = can_install(mu, wt, [b])   # 先枪管后枪口
        ok4, w4 = can_install(b, wt, [mu])   # 先枪口后枪管
        row.append(("先枪管→后枪口", ok3, w3))
        row.append(("先枪口→后枪管", ok4, w4))
        row.append(("同槽二进(枪管+枪管)", *can_install(b, wt, [b])))
        row.append(("同槽二进(枪口+枪口)", *can_install(mu, wt, [mu])))
    integ = mods[INTEGRAL]
    if wt & integ.inst:
        if b: row.append(("装一体式消音枪管→再装枪管", *can_install(b, wt, [integ])))
        if mu: row.append(("装一体式消音枪管→再装枪口", *can_install(mu, wt, [integ])))
        if b: row.append(("先装枪管→再装一体式", *can_install(integ, wt, [b])))
        if mu: row.append(("先装枪口→再装一体式", *can_install(integ, wt, [mu])))
    print("\n  【%s】" % g)
    for label, ok, why in row:
        print("    %-32s %s  %s" % (label, "允许" if ok else "拒绝", why))

# 专项断言
print("\n== 专项断言 ==")
AK = weapons.get("gunMGT1AK47", set())
checks = []
if AK:
    checks.append(("AK47 装 DoubleStackMag（原 blocked 含 magazine=武器真 tag，会误拒）",
                   can_install(mods["modGunXinDoubleStackMag"], AK, [])))
    checks.append(("AK47 装 IntegralFeed（同上）",
                   can_install(mods[FEED], AK, [])))
    checks.append(("AK47 装 IntegralFeed → 再装 ChromeBarrel（应拒）",
                   can_install(mods["modGunXinChromeBarrel"], AK, [mods[FEED]])))
    checks.append(("AK47 装 IntegralFeed → 再装弹匣件（应拒）",
                   can_install(mods["modGunXinAmmoSaver"], AK, [mods[FEED]])))
    checks.append(("AK47 装 IntegralFeed → 再装枪口件（应允许）",
                   can_install(mods["modGunMuzzleBrake"], AK, [mods[FEED]])))
    checks.append(("AK47 装 ChromeBarrel → 再装原版消音器（应允许）",
                   can_install(mods["modGunSoundSuppressorSilencer"], AK, [mods["modGunXinChromeBarrel"]])))
for label, res in checks:
    ok, why = res
    print("  %-58s %s  %s" % (label, "允许" if ok else "拒绝", why))
    # 期望值由标签里的「应拒/应允许」判定
    exp = ("应拒" in label)
    if (ok is False) != exp:
        fails.append(label)

print("\n结果:", "全部符合预期" if not fails else "存在不符合预期: %s" % fails)
