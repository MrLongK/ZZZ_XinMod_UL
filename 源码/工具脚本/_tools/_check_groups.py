
import io, xml.etree.ElementTree as ET
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
root = ET.parse(TARGET).getroot()
for m in root.iter('item_modifier'):
    n = m.get('name') or ''
    if n in ('modGunXinSkullScope','modGunXinTorsoScope','modGunXinThermalScope','modGunXinLimbScope'):
        groups = m.findall('effect_group')
        own = [g for g in groups if not any(('ULM_' in (t.get('action') or '')) or 'SetTransformActive' in (t.get('action') or '') or 'AttachPrefabToHeldItem' in (t.get('action') or '') for t in g.iter('triggered_effect'))]
        print('%-24s overrides=%3d groups=%2d own_groups=%2d passives=%2d nightvision=%s' % (
            n, len(m.findall('item_property_overrides')), len(groups), len(own),
            len(list(m.iter('passive_effect'))),
            any('NightVision' in (t.get('action') or '') or (t.get('effect_name') or '') == 'NightVision' for t in m.iter('triggered_effect'))))
