
import io, os, re, xml.etree.ElementTree as ET
CACHE = os.path.join(os.environ['APPDATA'], r"7DaysToDie\UndeadLegacy\XmlCache\items.xml")
MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"

# 1) 枪标签基线（原版+UL，含 Extends 继承）
VAN = r"E:\Steam\steamapps\common\7 Days To Die\Data\Config\items.xml"
ULI = r"E:\Steam\steamapps\common\7 Days To Die\Mods\UndeadLegacy\Config\items.xml"
def tags_of(e):
    for p in e.findall('property'):
        if p.get('name') == 'Tags' and p.get('value'):
            return {x.strip() for x in p.get('value').split(',') if x.strip()}
    return set()
doc = {}
for it in ET.parse(VAN).getroot().iter('item'):
    if it.get('name'): doc[it.get('name')] = it
ul = ET.parse(ULI).getroot()
for it in ul.iter('item'):
    if it.get('name'): doc[it.get('name')] = it
for e in ul.iter('set'):
    xp = e.get('xpath') or ''
    m = re.search(r"item\[@name='([^']+)'\]", xp)
    if m and xp.strip().startswith('/items/item'): doc[m.group(1)] = e
def resolve(n, seen=None):
    seen = seen or set()
    if n in seen or n not in doc: return set()
    seen.add(n); e = doc[n]
    t = tags_of(e)
    if t: return t
    props = {p.get('name'): (p.get('value') or '') for p in e.findall('property')}
    par = props.get('Extends')
    if not par: return set()
    skip = [x.strip() for x in props.items().__iter__().__next__()] if False else []
    for p in e.findall('property'):
        if p.get('name') == 'Extends':
            skip = [x.strip() for x in (p.get('param1') or '').split(',')]
    if 'Tags' in skip: return set()
    return resolve(par, seen)
tags = {n: resolve(n) for n in doc}

print('AKM12 完整 tags:', sorted(tags.get('ulmGunKineticAssaultRifleAKM12', [])))

# 2) 每件镜的挂载块 requirement 与命中计数
root = ET.parse(MOD).getroot()
for m in root.iter('item_modifier'):
    n = m.get('name') or ''
    if n not in ('modGunXinSkullScope','modGunXinTorsoScope','modGunXinThermalScope'): continue
    blocks = []
    for eg in m.findall('effect_group'):
        greq = [r.get('tags') for r in eg.findall('requirement') if r.get('name') == 'HoldingItemHasTags']
        for t in eg.iter('triggered_effect'):
            if 'ULM_AddPrefabToHeldItem' in (t.get('action') or ''):
                reqs = [r.get('tags') for r in t.findall('requirement') if r.get('name') == 'HoldingItemHasTags']
                blocks.append((greq, reqs, t.get('parent') or ''))
    print('==', n, 'blocks:', len(blocks))
    for b in blocks: print('   group_req=%s te_req=%s parent=%s' % b)

# 3) 对每把带 pipScope 的枪，统计命中几块（>1 = 重复预置体）
pipguns = [g for g, t in tags.items() if 'pipScope' in t and (g.startswith('gun') or g.startswith('ulmGun'))]
for m in root.iter('item_modifier'):
    n = m.get('name') or ''
    if n not in ('modGunXinSkullScope','modGunXinTorsoScope','modGunXinThermalScope'): continue
    hits = {}
    for eg in m.findall('effect_group'):
        for t in eg.iter('triggered_effect'):
            if 'ULM_AddPrefabToHeldItem' not in (t.get('action') or ''): continue
            reqs = {r.get('tags') for r in t.findall('requirement') if r.get('name') == 'HoldingItemHasTags'}
            greqs = {r.get('tags') for r in eg.findall('requirement') if r.get('name') == 'HoldingItemHasTags'}
            if not reqs and not greqs: continue
            for g in pipguns:
                gt = tags[g]
                ok = all(r in gt for r in reqs) and all(r in gt for r in greqs)
                if ok: hits.setdefault(g, 0); hits[g] += 1
    multi = {g: c for g, c in hits.items() if c > 1}
    print('==', n, '命中的枪:', len(hits), ' 命中>1 的枪:', multi)
