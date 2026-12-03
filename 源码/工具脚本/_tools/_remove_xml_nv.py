
import io, xml.etree.ElementTree as ET
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
txt = io.open(MOD, encoding='utf-8').read()
start = txt.find('<effect_group tiered="false" name="Night Vision (开镜驱动，全局生效)">')
if start < 0:
    print('NV group not found (already removed?)')
else:
    end = txt.find('</effect_group>', start) + len('</effect_group>')
    # 连同其后的换行一起删掉
    while end < len(txt) and txt[end] in '\r\n': end += 1
    txt = txt[:start] + txt[end:]
    io.open(MOD, 'w', encoding='utf-8', newline='').write(txt)
    print('removed NV group from XML (插件接管夜视)')
ET.parse(MOD)
print('well-formed ok')
