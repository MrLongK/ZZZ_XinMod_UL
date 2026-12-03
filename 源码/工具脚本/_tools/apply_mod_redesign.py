# -*- coding: utf-8 -*-
"""
配件改造：枪管/枪口拆分 + 弹匣容量首位 + 配件等级(tier 化)
用法： python apply_mod_redesign.py [--dry]

设计依据（实证）：
- 互斥只看 modifier_tags（ItemClassModifier.GetModsForItem 里 !HasAnyTags(installedModTypes)），
  blocked_tags 是查「武器自身 Tags」（DisallowedTags.Test_AnySet(tags)）⇒ 拆分类别只需让 modifier_tags 不同。
- 槽数 = ModSlots 被动值（ItemValue.cs:351），与 tag 数量无关 ⇒ 同装需武器 >=2 槽（引擎规则，不在本脚本改）。
- 配件品质：ItemValue.cs:335-344，HasQuality 为真则 roll 品质；HasQuality = Effects.IsOwnerTiered()
  ⇒ 去掉数值组的 tiered="false" 即获得品质，tier 插值生效。
"""
import io, re, sys
from lxml import etree

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
DRY = "--dry" in sys.argv

# ---- 需求1：枪管 / 枪口分类 ----
MUZZLE = {  # 纯枪口件：modifier_tags 改为 muzzleAttachment
    "modGunXinCompensator",          # 补偿器
    "modGunXinConcussiveBrake",      # 震荡制退器
    "modGunXinSubsonicSuppressor",   # 亚音速抑制器
    "modGunDragonBreath",            # 枪口助推器（霰弹槽）
}
DUAL = {  # 同时占用枪管 + 枪口
    "modGunXinIntegralSuppressor",   # 一体式消音枪管（枪管与枪口一体）
}
# 注：modGunXinIntegralFeed（一体供弹管）是「枪管 + 弹匣」双 tag，不属于枪口，故不进 MUZZLE/DUAL

# ---- 需求4：弹匣类（第一个数值效果必须是 MagazineSize 增加） ----
MAG = {
    "modGunXinShotgunDrum", "modGunXinAmmoSaver", "modGunXinStormMagazine",
    "modGunXinBeltFeeder", "modGunXinQuickDrawKit", "modGunXinDoubleStackMag",
    "modGunXinIntegralFeed",
}

# ---- 需求5：等级化时保持固定值的 operation（不参与插值） ----
FIXED_OPS = {"base_set"}


def fmt(x):
    """紧凑数值格式（去尾零）"""
    s = ("%.2f" % x).rstrip("0").rstrip(".")
    return s if s not in ("-0", "") else "0"


def low_of(val):
    """下限 = 现有值 × 0.7（上限沿用现值，不改变当前满级强度）"""
    v = float(val)
    low = round(v * 0.7, 2)
    return fmt(low)


tree = etree.parse(P)
report = []


def fix_tags(m):
    name = m.get("name")
    mt = m.get("modifier_tags") or ""
    bl = m.get("blocked_tags") or ""
    if name in MUZZLE:
        m.set("modifier_tags", "muzzleAttachment")
        bl = re.sub(r"barrelAttachment", "muzzleAttachment", bl)
        m.set("blocked_tags", bl)
        report.append("T1 muzzle   %s  modifier=%s blocked=%s" % (name, m.get("modifier_tags"), bl))
    elif name in DUAL:
        if "muzzleAttachment" not in mt:
            mt = mt + ",muzzleAttachment"
            m.set("modifier_tags", mt)
        if "muzzleAttachment" not in bl:
            bl = bl + ",muzzleAttachment"
            m.set("blocked_tags", bl)
        report.append("T1 dual     %s  modifier=%s blocked=%s" % (name, m.get("modifier_tags"), bl))


def fix_mag_first(m):
    """把 MagazineSize(正增益) 提升为第一个被动效果"""
    name = m.get("name")
    if name not in MAG:
        return
    groups = m.xpath("effect_group")
    # 找到现有 MagazineSize 正增益所在位置
    target = None
    for gi, g in enumerate(groups):
        for pi, p in enumerate(g.xpath("passive_effect")):
            if p.get("name") == "MagazineSize":
                try:
                    v = float(p.get("value"))
                except Exception:
                    continue
                target = (gi, pi, p, v)
                break
        if target:
            break

    # 没有容量效果 → 按现有弹匣件的量级补一条（AmmoSaver/QuickDrawKit 用 min 档 +20%/+10%）
    if target is None:
        add = {"modGunXinAmmoSaver": "0.2", "modGunXinQuickDrawKit": "0.1"}.get(name)
        if add is None:
            report.append("T4 SKIP(no MagazineSize) %s" % name)
            return
        g = groups[0]
        newp = etree.SubElement(g, "passive_effect")
        newp.set("name", "MagazineSize")
        newp.set("operation", "perc_add")
        newp.set("value", add)
        g.insert(0, newp)
        report.append("T4 %-26s 新增 MagazineSize perc_add=%s（置首）" % (name, add))
        return

    gi, pi, p, v = target
    if v <= 0:
        # 负增益违背「第一个效果必须是增加容量」→ 改为正向最小档 +10%
        p.set("operation", "perc_add")
        p.set("value", "0.1")
        report.append("T4 %-26s MagazineSize %s → +10%%（原为负，改为正向）" % (name, fmt(v)))
    # 统一挪到「第一个数值组的第一位」—— 不论它原来在第几组
    if gi != 0 or pi != 0:
        p.getparent().remove(p)
        groups[0].insert(0, p)
        report.append("T4 %-26s MagazineSize 移到 group0 首位（原 group%d#%d）" % (name, gi, pi))
    elif v > 0:
        report.append("T4 %-26s MagazineSize 已在首位 (%s)" % (name, fmt(v)))


def fix_tier(m):
    """需求5：数值组去 tiered="false" 并给 passive_effect 加下限/tier"""
    name = m.get("name")
    cnt = 0
    for g in m.xpath("effect_group"):
        pes = g.xpath("passive_effect")
        if not pes:
            continue
        trig = g.xpath("triggered_effect")
        if trig:
            continue  # 触发组保持原样
        if g.get("tiered") == "false":
            del g.attrib["tiered"]
        for p in pes:
            if p.get("operation") in FIXED_OPS:
                continue
            val = p.get("value")
            if val is None or "," in val:
                continue
            try:
                float(val)
            except Exception:
                continue
            p.set("value", "%s,%s" % (low_of(val), fmt(float(val))))
            p.set("tier", "1,6")
            cnt += 1
    if cnt:
        report.append("T5 tiered   %-26s 插值化 %d 条效果" % (name, cnt))


for m in tree.xpath("//item_modifier[@type='attachment']"):
    mt = m.get("modifier_tags") or ""
    if not any(k in mt for k in ("barrelAttachment", "sideAttachment", "scope", "trigger",
                                 "grips", "stocks", "magazine", "accuracy", "specialDamage", "nightVision")):
        continue
    fix_tags(m)
    fix_mag_first(m)
    fix_tier(m)

print("\n".join(report))
print("---- 共", len(report), "条变更 ----")
if DRY:
    print("[DRY RUN] 未写盘")
else:
    back = P + ".bak_scope_redesign"
    with io.open(back, "wb") as f:
        f.write(io.open(P, "rb").read())
    tree.write(P, encoding="UTF-8", xml_declaration=True)
    print("已写盘；备份:", back)
