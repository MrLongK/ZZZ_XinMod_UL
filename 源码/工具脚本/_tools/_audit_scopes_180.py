
import xml.etree.ElementTree as ET
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
CFG = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
cfg = {}
for line in open(CFG, encoding='utf-8'):
    line = line.strip()
    if line and not line.startswith('#') and '=' in line:
        k, v = line.split('=', 1)
        cfg[k.strip()] = v.strip()
root = ET.parse(MOD).getroot()
items = {x.get('name'): x for x in root.iter('item_modifier')}
rows = [('modGunXinSkullScope', 'Skull'), ('modGunXinTorsoScope', 'Torso'),
        ('modGunXinThermalScope', 'Thermal'), ('modGunXinLimbScope', 'Limb')]
for name, tag in rows:
    m = items[name]
    star = m.findall("item_property_overrides[@name='*']")[0]
    pr = dict((p.get('name'), p.get('value')) for p in star.findall('property'))
    nv = any((t.get('effect_name') or '') == 'NightVision' for t in m.iter('triggered_effect'))
    mask = tag in ('Skull', 'Torso', 'Thermal')
    rad = cfg.get(tag + '_CircleRadiusPct', 'n/a')
    mil = cfg.get(tag + '_MilDeg', 'n/a')
    print(name, '| zoom_out=', pr.get('Zoom_max_out'), 'zoom_in=', pr.get('Zoom_max_in'),
          '| NV=', ('Y' if nv else 'N'), '| overlay=', ('Y' if mask else 'N'), '| radius=', rad, '| milDeg=', mil)
