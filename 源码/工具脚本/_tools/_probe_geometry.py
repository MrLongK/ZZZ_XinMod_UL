
import xml.etree.ElementTree as ET, os
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
off = {m.get('name'): m for m in ET.parse(CACHE).getroot().iter('item_modifier')}
for n in ['modGunScopeSmall','modGunScopeMedium','modGunScopeLarge','modGunReflexSight']:
    m = off[n]
    print('='*50, n)
    for eg in m.findall('effect_group'):
        for t in eg.iter('triggered_effect'):
            act = t.get('action') or ''
            if 'ULM_AddPrefabToHeldItem' in act or 'SetTransformActive' in act or 'AttachPrefabToHeldItem' in act:
                reqs = [(r.get('name'), r.get('tags')) for r in t.findall('requirement')]
                greq = [(r.get('name'), r.get('tags')) for r in eg.findall('requirement')]
                print('  eg=%r groupreq=%s act=%s parent=%s transform=%s req=%s' % (
                    eg.get('name'), greq, act.split(',')[0], t.get('parent') or t.get('parent_transform'), t.get('transform_path') or t.get('transform'), reqs))
    print('  PIP group present:', any((g.get('name') or '')=='Picture in Picture Scopes' for g in m.findall('effect_group')))
