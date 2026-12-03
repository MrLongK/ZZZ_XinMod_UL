#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""
配件加成「随品质 + 接入数值表现栏」生成器
=========================================
作者：Xinyu莘禹    落盘：2026-11-08

做什么
------
1) 给 Config\item_modifiers.xml 的每个 <item_modifier> 补 <property name="DisplayType" .../>
   （原来 0 个配件有 DisplayType ⇒ 悬停时数值表现栏整块不显示，加成只存在于描述文本里）
2) 在配件的 effect_group 里、每条 <passive_effect> 之后补一条同源的
   <display_value name="dXxx" value="a,b" tier="1,90"/>
   —— value/tier 直接抄自那条 passive_effect，保证「显示的百分比」与「实际生效值」永远一致，
      且两者都按 itemValue.Quality 线性插值（EffectDisplayValue.GetValue(quality)）。
3) 生成 Config\ui_display.xml（XPath 追加），每个 DisplayType 一段 item_display_info，
   把 display_value 接进物品信息面板上方的数值表现栏（itemstattitle1..7 / itemstat1..7）。

为什么这么写
------------
- 数值表现栏的填充链：XUiC_ItemInfoWindow.GetStatTitle/GetStatValue →
  UIDisplayInfoManager.GetDisplayStatsForTag(itemClass.DisplayType) →
  XUiM_ItemStack.GetStatItemValueTextWithModInfo →
  GetCustomValue → MinEffectGroup.EffectDisplayValues[name].GetValue(itemValue.Quality)
  所以「按品质变化的百分比」的正规通道是 effect_group 里的 <display_value>，不是文本。
- passive_effect 一条都不动 ⇒ 原有品质生效逻辑（tier="1,90" 插值）完全不变。
- 结构性数值不显示：BurstRoundCount、以及 operation="base_set" 的项（如双发扳机的
  RoundsPerMinute base_set 750 是"钉死间隔"，显示成 +750% 会误导）。
- 成对属性合并成一行，避免超过数值栏的 7 行上限：
  KickDegreesVerticalMin/Max → 垂直后座（取 Max 的值）；KickDegreesHorizontalMin/Max → 水平后座；
  WalkSpeed/RunSpeed → 移动速度。

用法
----
    py -3 gen_quality_display.py            # 预览，不落盘
    py -3 gen_quality_display.py --apply    # 真写入（自动留 .bak_<日期>）
"""

import os
import re
import sys
import shutil
import datetime

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
ITEMS = os.path.join(MOD, "Config", "item_modifiers.xml")
UIDISP = os.path.join(MOD, "Config", "ui_display.xml")
STAMP = datetime.datetime.now().strftime("%Y%m%d")

# ---------------------------------------------------------------- 显示映射表
# passive_effect -> (display_value 名, 标题键, display_type, 图标)
# 标题键尽量复用原版 Localization 已有键；缺的自建（见脚本末尾报告）
MAP = {
    "MagazineSize":              ("dMagSize",          "statMagazineSize",       "Percent",  "symbol_magazine"),
    "ReloadSpeedMultiplier":     ("dReloadSpeed",      "statReloadSpeed",        "Percent",  "symbol_reload"),
    "RoundsPerMinute":           ("dRPM",              "statRoundsPerMinute",    "Percent",  "symbol_attack_speed"),
    "WeaponHandling":            ("dHandling",         "statWeaponHandling",     "Percent",  "symbol_hand"),
    "IncrementalSpreadMultiplier": ("dSpreadGrowth",   "statSpreadGrowth",       "Percent",  "symbol_aim"),
    "SpreadMultiplierAiming":    ("dSpreadAiming",     "statSpreadAiming",       "Percent",  "symbol_aim"),
    "SpreadMultiplierHip":       ("dSpreadHip",        "statSpreadHip",          "Percent",  "symbol_target"),
    "SpreadMultiplierRunning":   ("dSpreadRunning",    "statSpreadRunning",      "Percent",  "symbol_running"),
    "SpreadMultiplierWalking":   ("dSpreadWalking",    "statSpreadWalking",      "Percent",  "symbol_walk"),
    "SpreadDegreesVertical":     ("dSpreadDegV",       "statSpreadDegV",         "Percent",  "symbol_aim"),
    "SpreadDegreesHorizontal":   ("dSpreadDegH",       "statSpreadDegH",         "Percent",  "symbol_aim"),
    # 成对后座：只显示 Max 那条（同一配件里 Min/Max 值相同的概率极高）
    "KickDegreesVerticalMin":    None,
    "KickDegreesVerticalMax":    ("dRecoilVert",       "statRecoilVertical",     "Percent",  "symbol_recoil"),
    "KickDegreesHorizontalMin":  None,
    "KickDegreesHorizontalMax":  ("dRecoilHoriz",      "statRecoilHorizontal",   "Percent",  "symbol_recoil"),
    # 成对移速：只显示 RunSpeed 那条
    "WalkSpeed":                 None,
    "RunSpeed":                  ("dMoveSpeed",        "statMoveSpeed",          "Percent",  "symbol_boot"),
    "DegradationMax":            ("dDurability",       "statDurability",         "Percent",  "symbol_durability"),
    "DegradationPerUse":         ("dDegradation",      "statDegradationPerUse",  "Percent",  "symbol_durability"),
    "EntityDamage":              ("dDamage",           "statEntityDamageRanged", "Percent",  "symbol_damage"),
    "MaxRange":                  ("dRange",            "statRange",              "Percent",  "symbol_distance"),
    "DamageFalloffRange":        ("dFalloff",          "statDamageFalloff",      "Percent",  "symbol_distance"),
    "NoiseMultiplier":           ("dNoise",            "statNoiseReduction",     "Percent",  "symbol_sound"),
    "ProjectileVelocity":        ("dVelocity",         "statProjectileVelocity", "Percent",  "symbol_arrow"),
    # 结构性数值：不显示
    "BurstRoundCount":           None,
}

PE_RE = re.compile(r'(<passive_effect\s+name="([^"]+)"([^>]*?)/>)')
MOD_RE = re.compile(r'(<item_modifier\s+name="([^"]+)"[^>]*>)(.*?)(</item_modifier>)', re.S)


def get_attr(tag, attr):
    m = re.search(r'%s="([^"]*)"' % attr, tag)
    return m.group(1) if m else None


def process_modifier(name, body):
    """返回 (新 body, [(disp_name, title_key, dtype, icon), ...], 警告列表)"""
    entries = []
    warns = []

    # 幂等：已经加过 DisplayType 的配件整体跳过，避免重复插入
    if 'name="DisplayType"' in body:
        return body, [], "", ["SKIP " + name]

    def repl(m):
        whole, pe_name, rest = m.group(1), m.group(2), m.group(3)
        spec = MAP.get(pe_name, "UNKNOWN")
        if spec == "UNKNOWN":
            warns.append("未收录属性 %s（%s）" % (pe_name, name))
            return whole
        if spec is None:
            return whole
        op = get_attr(rest, "operation")
        # base_set 是"钉死值"不是加成，显示成百分比会误导
        if op == "base_set":
            return whole
        val = get_attr(rest, "value")
        tier = get_attr(rest, "tier")
        if not val:
            warns.append("属性 %s 无 value（%s）" % (pe_name, name))
            return whole
        dis_name, title_key, dtype, icon = spec
        if tier:
            dv = '<display_value name="%s" value="%s" tier="%s"/>' % (dis_name, val, tier)
        else:
            dv = '<display_value name="%s" value="%s"/>' % (dis_name, val)
        entries.append((dis_name, title_key, dtype, icon))
        return whole + "\n" + dv

    new_body = PE_RE.sub(repl, body)

    # 去掉重复的 display_value（同一配件里同名属性出现两次，例如 IntegralSuppressor 的 MaxRange）
    seen = set()
    dedup = []
    for e in entries:
        if e[0] in seen:
            continue
        seen.add(e[0])
        dedup.append(e)
    # 同名 display_value 节点也去重（保留第一条）
    for dn in list(seen):
        pat = re.compile(r'\n\s*<display_value name="%s"[^>]*/>' % re.escape(dn))
        found = pat.findall(new_body)
        if len(found) > 1:
            # 删掉多余的（保留第一个）
            first = pat.search(new_body)
            head, tail = new_body[:first.end()], new_body[first.end():]
            tail = pat.sub("", tail)
            new_body = head + tail

    # 超过 7 行会超出数值表现栏容量
    if len(dedup) > 7:
        warns.append("%s 有 %d 条显示项，超过数值栏 7 行上限" % (name, len(dedup)))

    # 插 DisplayType：放在 DescriptionKey 那条 property 之后（没有就放在 CustomIcon 之后）
    dtype_name = "modXin" + name.replace("modGunXin", "").replace("modGun", "").replace("mod", "")
    prop = '<property name="DisplayType" value="%s"/>' % dtype_name
    anchor = re.search(r'^[ \t]*<property name="DescriptionKey"[^>]*/>[ \t]*$', new_body, re.M)
    if not anchor:
        anchor = re.search(r'^[ \t]*<property name="CustomIcon"[^>]*/>[ \t]*$', new_body, re.M)
    if anchor:
        new_body = new_body[:anchor.end()] + "\n" + "\t\t\t" + prop + new_body[anchor.end():]
    else:
        warns.append("%s 找不到插 DisplayType 的锚点" % name)

    return new_body, dedup, dtype_name, warns


def main():
    apply = "--apply" in sys.argv
    src = open(ITEMS, "r", encoding="utf-8").read()

    result = []
    table = []      # (dtype_name, mod_name, [entry...])
    all_warns = []
    pos = 0
    for m in MOD_RE.finditer(src):
        result.append(src[pos:m.start()])
        head, name, body, tail = m.group(1), m.group(2), m.group(3), m.group(4)
        new_body, entries, dtype_name, warns = process_modifier(name, body)
        all_warns.extend(warns)
        if entries:
            table.append((dtype_name, name, entries))
        result.append(head + new_body + tail)
        pos = m.end()
    result.append(src[pos:])
    out = "".join(result)

    print("=== 配件处理结果 ===")
    for dtype_name, name, entries in table:
        print("%-28s -> %-26s %d 项: %s" % (name, dtype_name, len(entries),
                                            ", ".join(e[1] for e in entries)))
    print("\n共 %d 个配件接入数值表现栏" % len(table))

    if all_warns:
        print("\n=== 警告 ===")
        for w in sorted(set(all_warns)):
            print(" ! " + w)

    # ---------------------------------------------------------- ui_display.xml
    lines = []
    lines.append("<?xml version='1.0' encoding='UTF-8'?>")
    lines.append("<!-- ZZZ_XinMod_UL · 自研枪械配件数值表现栏（由 gen_quality_display.py 生成，勿手改）")
    lines.append("     机制：配件 effect_group 里的 <display_value> + 本文件 <display_entry> = 数值表现栏增量；")
    lines.append("           display_value 的 value/tier 与原 passive_effect 同源，按 itemValue.Quality 插值。 -->")
    lines.append("<configs>")
    lines.append('<append xpath="/ui_display_info/item_display">')
    for dtype_name, name, entries in table:
        lines.append('  <item_display_info display_type="%s" display_group="groupModRanged">' % dtype_name)
        for dis_name, title_key, dtype, icon in entries:
            lines.append('    <display_entry name="%s" icon="%s" title_key="%s" display_type="%s" display_leading_plus="true"/>'
                         % (dis_name, icon, title_key, dtype))
        lines.append("  </item_display_info>")
    lines.append("</append>")
    lines.append("</configs>")
    uidisplay = "\n".join(lines) + "\n"

    used_titles = sorted({e[1] for _, _, es in table for e in es})
    print("\n=== 用到的标题键（需在 Localization 存在，原版已有则无需新增）===")
    print(", ".join(used_titles))

    if not apply:
        print("\n[预览模式] 未写入。加 --apply 落盘。")
        print("\n--- ui_display.xml 预览（前 14 行）---")
        print("\n".join(lines[:14]))
        return

    # ---------------------------------------------------------------- 落盘
    bak_items = ITEMS + ".bak_display_" + STAMP
    if not os.path.exists(bak_items):
        shutil.copy2(ITEMS, bak_items)
        print("\n备份: " + bak_items)
    with open(ITEMS, "w", encoding="utf-8") as f:
        f.write(out)
    print("写入: " + ITEMS)

    # ---- ui_display.xml：合并写入（保留文件里既有段，例如自研弹药的 xinAmmo*）----
    my_blocks = re.findall(r'  <item_display_info display_type="modXin.*?</item_display_info>\n', uidisplay, re.S)
    if os.path.exists(UIDISP):
        cur = open(UIDISP, "r", encoding="utf-8").read()
        bak_u = UIDISP + ".bak_" + STAMP
        if not os.path.exists(bak_u):
            shutil.copy2(UIDISP, bak_u)
            print("备份: " + bak_u)
        missing = [b for b in my_blocks
                   if re.search(r'display_type="([^"]+)"', b).group(1) not in cur]
        if missing:
            marker = "\n  </append>"
            if marker in cur:
                cur = cur.replace(marker, "\n" + "".join(missing) + marker)
            else:
                cur = cur.rstrip() + "\n" + "".join(missing) + "\n"
            open(UIDISP, "w", encoding="utf-8").write(cur)
            print("合并写入 %d 个新段 -> %s" % (len(missing), UIDISP))
        else:
            print("ui_display.xml 已包含全部配件段，未改动")
    else:
        with open(UIDISP, "w", encoding="utf-8") as f:
            f.write(uidisplay)
        print("写入: " + UIDISP)


if __name__ == "__main__":
    main()
