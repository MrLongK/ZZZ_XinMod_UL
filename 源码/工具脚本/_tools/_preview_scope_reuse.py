
import io, os, sys
src = io.open(r'D:\我的资料\Agent工作区\七日杀MOD制作工作区\\_tools\\gen_scope_reuse.py', encoding='utf-8').read()
src = src.replace('\nmain()\n', '\npass\n')
ns = {'__name__': 'notmain'}
exec(compile(src, 'gen', 'exec'), ns)
import xml.etree.ElementTree as ET
off, ts = ns['official_elements']()
text = io.open(ns['TARGET'], encoding='utf-8').read()
ours = {m.get('name'): m for m in ET.parse(ns['TARGET']).getroot().iter('item_modifier')}
for name in ['modGunXinTorsoScope','modGunXinLimbScope']:
    d = ns['DELTAS'][name]
    blk = ns['build'](name, ours[name], off[d['src']], d, ts)
    root = ET.fromstring(blk)
    print('='*60); print(name, '<-', d['src'])
    print(' properties:', [p.get('name') for p in root.findall('property')])
    print(' overrides count:', len(root.findall('item_property_overrides')))
    print(' groups:', [(g.get('name'), 'mech' if ns['is_mechanic_group'](g) else 'own') for g in root.findall('effect_group')])
    star = [o for o in root.findall('item_property_overrides') if o.get('name')=='*'][0]
    print(" '*' props:", {p.get('name'): p.get('value') for p in star.findall('property')})
    for t in root.iter('triggered_effect'):
        if (t.get('action') or '').startswith('ULM_StartPipScope'):
            print(' PIP args:', t.attrib)
    print('--- head 22 lines:'); print('\n'.join(blk.split('\n')[:22]))
