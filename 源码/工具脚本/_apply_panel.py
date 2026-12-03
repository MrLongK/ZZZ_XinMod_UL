# -*- coding: utf-8 -*-
"""#17 自研弹药面板：给 27 个 item 换专属 DisplayType 并补真实 display_value。
   只处理 ZZZ_XinMod_UL/Config/items.xml，按 item name 精确锚定。"""
import re, sys, io
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
src = open(P, encoding='utf-8').read()

# item name -> (新 DisplayType, 需要补进"机制 effect_group"的 display_value 列表)
PLAN = {
 # 6 特化
 "ammoXin9mmSkullpiercer":   ("xinAmmoHead",  ['<display_value name="xinHead" value="1"/>']),
 "ammoXin9mmHeartseeker":    ("xinAmmoTorso", ['<display_value name="xinTorso" value="0.6"/>']),
 "ammoXin9mmTendonShredder": ("xinAmmoLimb",  ['<display_value name="xinLegs" value="0.7"/>',
                                               '<display_value name="xinDismember" value="0.3"/>']),
 "ammoXin762mmSkullpiercer": ("xinAmmoHead",  ['<display_value name="xinHead" value="1"/>']),
 "ammoXin762mmHeartseeker":  ("xinAmmoTorso", ['<display_value name="xinTorso" value="0.6"/>']),
 "ammoXin762mmTendonShredder":("xinAmmoLimb", ['<display_value name="xinLegs" value="0.7"/>',
                                               '<display_value name="xinDismember" value="0.3"/>']),
 # 电击
 "ammoXin9mmShock":  ("xinAmmoShock", ['<display_value name="xinShockDPS" value="6"/>',
                                       '<display_value name="dDuration" value="4"/>',
                                       '<display_value name="xinStun" value="2"/>']),
 "ammoXin10mmShock": ("xinAmmoShock", ['<display_value name="xinShockDPS" value="6"/>',
                                       '<display_value name="dDuration" value="4"/>',
                                       '<display_value name="xinStun" value="2"/>']),
 "ammoXin44Shock":   ("xinAmmoShock", ['<display_value name="xinShockDPS" value="6"/>',
                                       '<display_value name="dDuration" value="4"/>',
                                       '<display_value name="xinStun" value="2"/>']),
 "ammoXin762Shock":  ("xinAmmoShock", ['<display_value name="xinShockDPS" value="6"/>',
                                       '<display_value name="dDuration" value="4"/>',
                                       '<display_value name="xinStun" value="2"/>']),
 "ammoXinBoltShock": ("xinAmmoShock", ['<display_value name="xinShockDPS" value="6"/>',
                                       '<display_value name="dDuration" value="4"/>',
                                       '<display_value name="xinStun" value="2"/>']),
 "ammoXin12GaugeShock": ("xinAmmoShockShell", ['<display_value name="xinShockDPS" value="6"/>',
                                               '<display_value name="dDuration" value="4"/>',
                                               '<display_value name="xinStun" value="2"/>']),
 # 酸蚀
 "ammoXin9mmAcid":  ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXin10mmAcid": ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXin44Acid":   ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXin762Acid":  ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXin762Purifier": ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXinArrowAcid": ("xinAmmoAcid", ['<display_value name="xinPoison" value="0.05"/>']),
 "ammoXin12GaugeAcid": ("xinAmmoAcidShell", ['<display_value name="xinPoison" value="0.05"/>']),
 # 燃烧
 "ammoXin9mmIncendiary": ("xinAmmoFire", ['<display_value name="dDuration" value="16"/>']),
 # 高速
 "ammoXin9mmVelocity": ("xinAmmoVelocity", ['<display_value name="dProjectileVelocity" value="0.4"/>',
                                            '<display_value name="xinRange" value="0.3"/>']),
 # 纯爆炸
 "ammoXin762Tungsten":      ("xinAmmoBlast", ['<display_value name="dExEntityDamage" value="15"/>',
                                              '<display_value name="dExRadius" value="1"/>']),
 "ammoXin9mmSonic":         ("xinAmmoBlast", ['<display_value name="dExEntityDamage" value="10"/>',
                                              '<display_value name="dExRadius" value="4"/>']),
 "ammoXin12GaugeSlugImpulse": ("xinAmmoBlast", ['<display_value name="dExEntityDamage" value="25"/>',
                                                '<display_value name="dExRadius" value="3"/>']),
 # 独头爆燃（燃烧+微爆）
 "ammoXin12GaugeSlugIncendiary": ("xinAmmoSlugFire", ['<display_value name="dDuration" value="16"/>',
                                                      '<display_value name="dExEntityDamage" value="20"/>',
                                                      '<display_value name="dExRadius" value="1"/>']),
 # 末日审判（电+火+爆）
 "ammoXin50CalJudgement": ("xinAmmoJudgement", ['<display_value name="xinShockDPS" value="6"/>',
                                                '<display_value name="dDuration" value="4"/>',
                                                '<display_value name="dExEntityDamage" value="30"/>',
                                                '<display_value name="dExRadius" value="2"/>']),
}
# 龙息弹单独：只换 DisplayType（display_value 已存在 dEntityDamageFire=120/dDuration=14）
DRAGON = "ammoXin12GaugeDragonBreath"

def item_block(text, name):
    m = re.search(r'<item name="%s">' % re.escape(name), text)
    if not m:
        raise SystemExit("找不到 item: " + name)
    start = m.start()
    end = text.index('</item>', start) + len('</item>')
    return start, end

changed_dt, added_dv, skipped_dragon = 0, 0, 0
for name, (dt, dvs) in PLAN.items():
    s, e = item_block(src, name)
    blk0 = src[s:e]
    blk = blk0
    # 1) 换 DisplayType（特化6个原本是 ammoBullet；元素弹多为 ammoBullet；弩 acid 是 ammoArrow）
    new_blk, n = re.subn(r'<property name="DisplayType" value="[^"]*"/>',
                         '<property name="DisplayType" value="%s"/>' % dt, blk, count=1)
    if n != 1:
        raise SystemExit("DisplayType 替换失败(%s)，命中 %d" % (name, n))
    blk = new_blk
    # 2) 在【含 triggered_effect 的那个 effect_group】里、其 </effect_group> 前补 display_value。
    #    特化弹无 triggered effect，补进唯一含 DamageModifier 的 effect_group（最后一个 effect_group）。
    # 找最后一个 effect_group 块
    groups = [mm for mm in re.finditer(r'<effect_group tiered="false">.*?</effect_group>', blk, re.S)]
    if not groups:
        raise SystemExit("无 effect_group: " + name)
    has_trigger = any('triggered_effect' in g.group(0) for g in groups)
    target = None
    if has_trigger:
        for g in reversed(groups):
            if 'triggered_effect' in g.group(0):
                target = g; break
    else:
        target = groups[-1]
    g0 = target.group(0)
    inject = "\n".join("        " + dv for dv in dvs)
    g1 = g0.replace('</effect_group>', inject + "\n      </effect_group>")
    blk = blk[:target.start()] + g1 + blk[target.end():]
    src = src[:s] + blk + src[e:]
    changed_dt += 1; added_dv += len(dvs)

# 龙息弹：仅换 DisplayType -> xinAmmoDragon（已有 dEntityDamageFire/dDuration）
s, e = item_block(src, DRAGON)
blk = src[s:e]
new_blk, n = re.subn(r'(</property>\s*)(<effect_group)',
                     lambda mm: mm.group(1) + '<property name="DisplayType" value="xinAmmoDragon"/>\n      ' + mm.group(2),
                     blk.replace('<property name="TraderStageTemplate" value="ammoTier2"/>',
                                 '<property name="TraderStageTemplate" value="ammoTier2"/>\n      <property name="DisplayType" value="xinAmmoDragon"/>'),
                     count=1)
# 上面 lambda 复杂，直接用简单插入：在 TraderStageTemplate 行后加
new_blk = blk.replace('<property name="TraderStageTemplate" value="ammoTier2"/>',
                      '<property name="TraderStageTemplate" value="ammoTier2"/>\n      <property name="DisplayType" value="xinAmmoDragon"/>', 1)
if new_blk == blk:
    raise SystemExit("龙息 DisplayType 插入失败")
src = src[:s] + new_blk + src[e:]
skipped_dragon = 1

open(P, 'w', encoding='utf-8', newline='').write(src)
print("替换 DisplayType 的元素/特化弹：%d" % changed_dt)
print("补入 display_value 行数：%d" % added_dv)
print("龙息弹仅换 DisplayType：%d" % skipped_dragon)
print("处理 item 总数：%d" % (changed_dt + skipped_dragon))
