
import xml.etree.ElementTree as ET
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
root = ET.parse(MOD).getroot()
for m in root.iter('item_modifier'):
    n = m.get('name') or ''
    if n not in ('modGunXinSkullScope','modGunXinTorsoScope','modGunXinThermalScope','modGunXinLimbScope'): continue
    print('==' , n, '| groups:', [g.get('name') for g in m.findall('effect_group')])
    for t in m.iter('triggered_effect'):
        print('   trig:', t.get('trigger'), '->', (t.get('action') or '').split(',')[0], '| parent=', t.get('parent') or t.get('parent_transform'), '| path=', t.get('transform_path') or '')
    star = [o for o in m.findall('item_property_overrides') if o.get('name')=='*'][0]
    print('   * props:', {p.get('name'): p.get('value') for p in star.findall('property')})
    print('   overrides count:', len(m.findall('item_property_overrides')))
