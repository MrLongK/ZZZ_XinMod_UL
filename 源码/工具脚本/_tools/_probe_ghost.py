
import io, os, xml.etree.ElementTree as ET
CACHE = os.path.join(os.environ['APPDATA'], r"7DaysToDie\UndeadLegacy\XmlCache\items.xml")
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
root = ET.parse(CACHE).getroot()
for name in ['ulmGunKineticAssaultRifleAKM12','gunMGT1AK47','ulmGunKineticAssaultRifleM4','ulmGunKineticSMGMP5']:
    for it in root.iter('item'):
        if it.get('name') == name:
            tags = [p.get('value') for p in it.findall('property') if p.get('name')=='Tags']
            print(name, '->', (tags[0] if tags else 'NO TAGS')[:220])
            break
print('--- 我们瞄具里的 StockSights 关闭触发：')
txt = io.open(MOD, encoding='utf-8').read()
import re
for m in re.finditer(r'StockSights', txt):
    pass
print('StockSights 出现次数:', txt.count('StockSights'))
print('--- PipScope 挂载块数（每件镜）:')
for m in re.finditer(r'<item_modifier name="(modGunXin\w+)"', txt):
    pass
cur = {}
for mm in re.finditer(r'item_modifier name="(modGunXin\w+)"', txt):
    pass
print('ULM_AddPrefabToHeldItem 总数:', txt.count('ULM_AddPrefabToHeldItem'))
