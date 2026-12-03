
import io, xml.etree.ElementTree as ET
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
txt = io.open(MOD, encoding='utf-8').read()

nv = ('\t\t<effect_group tiered="false" name="Night Vision (开镜驱动，全局生效)">\n'
      '\t\t\t<triggered_effect trigger="onSelfAimingGunStart" action="ModifyScreenEffect" effect_name="NightVision" intensity="1" fade="0"/>\n'
      '\t\t\t<triggered_effect trigger="onSelfAimingGunStop" action="ModifyScreenEffect" effect_name="NightVision" intensity="0" fade="0"/>\n'
      '\t\t\t<triggered_effect trigger="onSelfEquipStop" action="ModifyScreenEffect" effect_name="NightVision" intensity="0" fade="0"/>\n'
      '\t\t</effect_group>\n')

# 找到 ThermalScope 元素内第一个 item_property_overrides 之前插入
start = txt.find('<item_modifier name="modGunXinThermalScope"')
assert start > 0
anchor = txt.find('<item_property_overrides name="*">', start)
assert anchor > 0
if 'Night Vision (开镜驱动' not in txt:
    txt = txt[:anchor] + nv + '\t\t' + txt[anchor:]
    io.open(MOD, 'w', encoding='utf-8', newline='').write(txt)
    print("NV group inserted into modGunXinThermalScope")
else:
    print("already present")
ET.parse(MOD)
print("well-formed ok")
