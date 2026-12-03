
import io
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
txt = io.open(TARGET, encoding='utf-8').read()

# 1) 删掉误插到 SkullScope 之前的那段夜视说明
start = txt.find('\t\t<!-- 夜视触发（2026-11-09）：必须由「开镜」驱动')
assert start > 0, 'outer block not found'
end = txt.find('-->', start) + 3
block = txt[start:end]
txt = txt[:start] + txt[end:].lstrip('\n')

# 2) 修正 #9 夜视瞄准镜旧注释里那句已过期的话
old_line = '该 requirement 在枪上恒假，故此处不带 IsEquipped —— 触发时机由枪配件的 onSelfItemActivate/Deactivate 天然限定在持枪状态。 -->'
new_line = ('该 requirement 在枪上恒假，故此处不带 IsEquipped。\n'
            '\t\t     触发时机（2026-11-09 修正）：不再挂 onSelfItemActivate（那要玩家手动按 F 切激活态），\n'
            '\t\t     改为与开镜状态绑定 —— 见下方「夜视触发」注释。 -->')
assert old_line in txt
txt = txt.replace(old_line, new_line, 1)

# 3) 把夜视说明插到 ThermalScope 的机制注释之前
anchor_scope = '#9 夜视瞄准镜'
scope_pos = txt.find(anchor_scope)
assert scope_pos > 0
marker = '\t<!-- 2026-11-09 · 机制部分'
marker_pos = txt.find(marker, scope_pos)
assert marker_pos > 0
out_block = ('\t\t<!-- 夜视触发（2026-11-09）：必须由「开镜」驱动，不能靠手动激活。\n'
             '\t\t     原版 modArmorNightVision 挂 onSelfItemActivate —— 该事件只在玩家对配件 ItemValue 手动 toggle 时发出\n'
             '\t\t     （可激活物品池 UIRadialSystem:421981-422002；配件 Activated 默认 0）⇒ 装镜后必须先按 F 才亮。\n'
             '\t\t     本件改挂 onSelfAimingGunStart/Stop：EntityPlayerLocal.SetMoveState 在瞄准状态切换处\n'
             '\t\t     FireEvent(onSelfAimingGunStart/Stop)（反编译 :135138-135148），经 Inventory.FireEvent（:152878-152888）\n'
             '\t\t     → ItemValue.FireEvent 转发到全部 Modifications（:163740-163753），故枪上的本配件收得到。\n'
             '\t\t     效果本体仍是原版 ModifyScreenEffect effect_name="NightVision"\n'
             '\t\t     （→ WorldEnvironment.SetNightVision → nightVisionBrightness，:514645-514647 / :318992）。 -->\n')
txt = txt[:marker_pos] + out_block + txt[marker_pos:]
io.open(TARGET, 'w', encoding='utf-8', newline='').write(txt)
import xml.etree.ElementTree as ET
ET.parse(TARGET)
print('moved block (%d chars) to Thermal; comment fixed' % len(block))
