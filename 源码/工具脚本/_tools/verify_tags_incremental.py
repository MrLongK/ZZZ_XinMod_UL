
import xml.etree.ElementTree as ET, re, io
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\items.xml"
MOD   = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
root = ET.parse(CACHE).getroot()
items = {i.get('name'): i for i in root.iter('item')}
guns = re.findall(r'<csv xpath="/items/item\[@name=\'([^\']+)\'\]/property\[@name=\'Tags\'\]/@value" op="add">doubleTapCapable</csv>', io.open(MOD, encoding='utf-8').read())
print('csv add count:', len(guns))
miss=[g for g in guns if g not in items or items[g].find("property[@name='Tags']") is None]
print('guns WITHOUT a physical Tags node in runtime doc (csv will not apply):', miss)
# also report each gun pipScope presence BEFORE our fix (cache is pre-fix merged)
for g in guns:
    it = items.get(g)
    if it is None: continue
    t = it.find("property[@name='Tags']")
    val = t.get('value') if t is not None else ''
    tagset = {x.strip() for x in val.split(',') if x.strip()}
    print('%-38s pipScope=%s modsTags=%s' % (g, 'pipScope' in tagset, sorted([x for x in tagset if x.startswith('mods')])[:3]))
