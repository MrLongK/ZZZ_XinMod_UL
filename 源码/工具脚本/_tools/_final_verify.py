
import io, hashlib, difflib, xml.etree.ElementTree as ET
GAME = r"E:\Steam\steamapps\common\7 Days To Die"
cur_m = GAME + r"\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
bak_m = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\item_modifiers.xml.bak_20261109_scope"
cur_i = GAME + r"\Mods\ZZZ_XinMod_UL\Config\items.xml"
bak_i = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\items.xml.bak_20261109_scope"

def per_item(p):
    root = ET.parse(p).getroot()
    return {m.get('name'): hashlib.md5(ET.tostring(m, encoding='utf-8')).hexdigest() for m in root.iter('item_modifier')}
a, b = per_item(bak_m), per_item(cur_m)
print('modifiers before/after:', len(a), len(b), '| names equal:', sorted(a) == sorted(b))
changed = [k for k in a if a[k] != b[k]]
print('changed modifiers:', changed)

ia, ib = io.open(bak_i, encoding='utf-8').read().split('\n'), io.open(cur_i, encoding='utf-8').read().split('\n')
sm = difflib.SequenceMatcher(None, ia, ib)
add = rem = 0
for tag, i1, i2, j1, j2 in sm.get_opcodes():
    if tag in ('replace', 'delete'): rem += (i2 - i1)
    if tag in ('replace', 'insert'): add += (j2 - j1)
print('items.xml changed lines: +%d / -%d' % (add, rem))
print('remaining setattribute-Tags:', sum(1 for l in ib if "property[@name='Tags']" in l and 'setattribute' in l))
print('csv add lines:', sum(1 for l in ib if 'op="add">doubleTapCapable' in l))
