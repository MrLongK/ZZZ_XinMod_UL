
# -*- coding: utf-8 -*-
r"""瞄具 × 枪械 全适配矩阵（离线静态核对）。

核对维度（每一把枪 × 每一件瞄具）：
  A 可装性：installable_tags 命中 + blocked_tags 不含
  B 专属镜位：该枪在瞄具的 item_property_overrides 里是否有专属 ScopeCameraOffset（否则落 '*' 的 0,0,0）
  C PIP 几何：该枪是否带 pipScope；命中时 PipScope 预置体靠哪种方式到位
              （UL 自家枪 = 枪模自带 PipScope 节点；原版枪 = 靠 modsXxx 标签挂 ULM_AddPrefabToHeldItem）
  D 预期表现：PIP 画中画（圆形+圈外模糊+圈内放大）/ 原版遮罩式放大（会有黑框）/ 无放大（红点 1x）
"""
import io, os, re, sys, csv
import xml.etree.ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
VAN_ITEMS = os.path.join(GAME, r"Data\Config\items.xml")
UL_ITEMS = os.path.join(GAME, r"Mods\UndeadLegacy\Config\items.xml")
OUR_MODIFIERS = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml")
CACHE_MD = os.path.join(os.environ['APPDATA'], r"7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml")
OUT_DIR = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\docs\瞄具系统"
OUT_MD = os.path.join(OUT_DIR, "2026-11-09_瞄具全适配矩阵.md")
OUT_CSV = os.path.join(OUT_DIR, "2026-11-09_瞄具全适配矩阵.csv")

SLOT = ('smallTopAttachments', 'mediumTopAttachments', 'largeTopAttachments')
OUR_NAMES = ('modGunXinSkullScope', 'modGunXinTorsoScope', 'modGunXinThermalScope', 'modGunXinLimbScope')
OFF_NAMES = ('modGunScopeSmall', 'modGunScopeMedium', 'modGunScopeLarge', 'modGunReflexSight')

def tags_of(elem):
    for p in elem.findall('property'):
        if p.get('name') == 'Tags' and p.get('value'):
            return {x.strip() for x in p.get('value').split(',') if x.strip()}
    return set()

def base_doc():
    """原版 + UL 覆盖后的元素集合（用于沿 Extends 求最终 Tags）。"""
    doc = {}
    for it in ET.parse(VAN_ITEMS).getroot().iter('item'):
        n = it.get('name')
        if n: doc[n] = it
    ul = ET.parse(UL_ITEMS).getroot()
    for it in ul.iter('item'):
        n = it.get('name')
        if n: doc[n] = it
    for e in ul.iter('set'):
        xp = e.get('xpath') or ''
        m = re.search(r"item\[@name='([^']+)'\]", xp)
        if m and xp.strip().startswith('/items/item'):
            doc[m.group(1)] = e
    return doc

def props_of(elem):
    return {p.get('name'): (p.get('value') or '') for p in elem.findall('property')}

def resolve_tags(doc, name, _stack=None):
    """沿 Extends 链求最终 Tags（param1 排除 Tags 时不继承父值）。"""
    _stack = _stack or set()
    if name in _stack or name not in doc:
        return set()
    _stack.add(name)
    elem = doc[name]
    props = props_of(elem)
    if 'Tags' in props and props['Tags']:
        return {x.strip() for x in props['Tags'].split(',') if x.strip()}
    parent = props.get('Extends')
    if not parent:
        return set()
    skip = [x.strip() for x in (elem.get('param1') or '').split(',')] if elem.tag == 'set' else []
    if 'Tags' in skip:
        return set()
    # <property name="Extends" param1="..."/> 形式
    for p in elem.findall('property'):
        if p.get('name') == 'Extends':
            skip = [x.strip() for x in (p.get('param1') or '').split(',')]
            if 'Tags' in skip:
                return set()
    return resolve_tags(doc, parent, _stack)

def base_gun_tags():
    doc = base_doc()
    return {n: resolve_tags(doc, n) for n in doc}

def scope_info(elem):
    d = dict(
        installable={x.strip() for x in (elem.get('installable_tags') or '').split(',') if x.strip()},
        blocked={x.strip() for x in (elem.get('blocked_tags') or '').split(',') if x.strip()},
        overrides={o.get('name') for o in elem.findall('item_property_overrides')},
        offset_guns={o.get('name') for o in elem.findall('item_property_overrides')
                     if any(p.get('name') == 'ScopeCameraOffset' for p in o.findall('property'))},
        has_pip=any((g.get('name') or '') == 'Picture in Picture Scopes' for g in elem.findall('effect_group')),
        geom_tags=set(), has_overlay=False, zoom=None)
    for eg in elem.findall('effect_group'):
        for t in eg.iter('triggered_effect'):
            if 'ULM_AddPrefabToHeldItem' in (t.get('action') or ''):
                for r in t.findall('requirement'):
                    if r.get('name') == 'HoldingItemHasTags':
                        d['geom_tags'] |= {x.strip() for x in (r.get('tags') or '').split(',') if x.strip()}
    for o in elem.findall('item_property_overrides'):
        if o.get('name') == '*':
            props = {p.get('name'): p.get('value') for p in o.findall('property')}
            d['has_overlay'] = 'Zoom_overlay' in props
            if 'Zoom_max_out' in props: d['zoom'] = props['Zoom_max_out']
    return d

def main():
    tags = base_gun_tags()
    our = {m.get('name'): scope_info(m) for m in ET.parse(OUR_MODIFIERS).getroot().iter('item_modifier')}
    our = {k: our[k] for k in OUR_NAMES}
    cache = {m.get('name'): scope_info(m) for m in ET.parse(CACHE_MD).getroot().iter('item_modifier')}
    off = {k: cache[k] for k in OFF_NAMES}

    guns = sorted([n for n, t in tags.items()
                   if (n.startswith('gun') or n.startswith('ulmGun')) and (t & set(SLOT) or 'pipScope' in t)])
    rows = []
    for g in guns:
        t = tags[g]
        rec = {'gun': g, 'slots': ','.join(sorted(t & set(SLOT))), 'pipScope': 'pipScope' in t,
               'ulm': g.startswith('ulmGun'), 'tags': t}
        for name, si in our.items():
            if not (si['installable'] & t) or (si['blocked'] & t):
                rec[name] = '不可装'
                continue
            if not si['has_pip']:
                base = '无PIP(红点1x)'
            elif not rec['pipScope']:
                base = '原版遮罩式(无PIP)'
            elif rec['ulm'] or (si['geom_tags'] & t):
                base = 'PIP正常'
            else:
                base = 'PIP缺几何'
            rec[name] = base + (' | 专属偏移' if g in si['offset_guns'] else ' | 落*偏移')
        rows.append(rec)

    mismatch = []
    for g in guns:
        t = tags[g]
        for a, b in (('modGunScopeLarge', 'modGunXinSkullScope'), ('modGunScopeMedium', 'modGunXinTorsoScope'),
                     ('modGunScopeLarge', 'modGunXinThermalScope'), ('modGunReflexSight', 'modGunXinLimbScope')):
            if g in off[a]['overrides'] and g not in our[b]['overrides']:
                mismatch.append((b, g, '无 override 条目'))
            if g in off[a]['offset_guns'] and g not in our[b]['offset_guns']:
                mismatch.append((b, g, '无 ScopeCameraOffset'))

    cols = list(OUR_NAMES)
    lines = ['# 瞄具 × 枪械 全适配矩阵（2026-11-09 静态核对）', '',
             '口径：枪标签基线 = 原版 items.xml + UL items.xml 覆盖，即「不再整条重写 Tags」之后的值；',
             '瞄具机制 = 逐字复用官方瞄具（生成器 _tools/gen_scope_reuse.py）。', '',
             '判定口径：',
             '- PIP正常：圆形 + 圈外模糊 + 圈内放大的画中画链路齐备',
             '- PIP缺几何：有 pipScope 标签但拿不到 PipScope 预置体（FindDeepChild 失败 → 不进 PIP）',
             '- 原版遮罩式(无PIP)：退回 ItemActionULM_Zoom.OnScreenOverlay 的黑框贴图分支',
             '- 无PIP(红点1x)：开放式红点，官方设计就是不放大、不遮罩',
             '- 不可装：槽位或互斥标签不允许', '',
             '共 %d 把枪、%d 件自研瞄具。' % (len(guns), len(cols)), '',
             '| 枪械 | 槽位 | pipScope | ' + ' | '.join(cols) + ' |',
             '|---|---|---|---|' + '---|' * len(cols)]
    for r in rows:
        lines.append('| %s | %s | %s | %s |' % (r['gun'], r['slots'] or '-', 'Y' if r['pipScope'] else 'N',
                                                ' | '.join(r[c] for c in cols)))

    lines += ['', '## 与官方瞄具的逐枪一致性', '',
              '官方 ↔ 自研 的 override / ScopeCameraOffset 缺口条数：**%d**' % len(mismatch)]
    for m in mismatch[:30]:
        lines.append('- %s ← %s ：%s' % (m[0], m[1], m[2]))
    if not mismatch:
        lines.append('- 无缺口：4 件自研瞄具的逐枪镜位表与官方逐一相同。')

    stats = {}
    for c in cols:
        s = {'PIP正常': 0, 'PIP缺几何': 0, '原版遮罩式(无PIP)': 0, '无PIP(红点1x)': 0, '不可装': 0}
        for r in rows:
            for k in s:
                if r[c].startswith(k): s[k] += 1
        stats[c] = s
    lines += ['', '## 统计', '', '| 瞄具 | 可装 | PIP正常 | PIP缺几何 | 遮罩式 | 红点无PIP |', '|---|---|---|---|---|---|']
    for c in cols:
        s = stats[c]
        ok = s['PIP正常'] + s['PIP缺几何'] + s['原版遮罩式(无PIP)'] + s['无PIP(红点1x)']
        lines.append('| %s | %d | %d | %d | %d | %d |' % (c, ok, s['PIP正常'], s['PIP缺几何'], s['原版遮罩式(无PIP)'], s['无PIP(红点1x)']))
    os.makedirs(OUT_DIR, exist_ok=True)
    io.open(OUT_MD, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    with io.open(OUT_CSV, 'w', encoding='utf-8', newline='') as f:
        w = csv.DictWriter(f, fieldnames=['gun', 'slots', 'pipScope'] + cols)
        w.writeheader()
        for r in rows: w.writerow({k: str(r[k]) for k in w.fieldnames})
    print('guns:', len(guns), '| mismatch vs official:', len(mismatch))
    for c in cols:
        print('%-24s %s' % (c, stats[c]))
    gaps = [(r['gun'] , c) for r in rows for c in cols if r[c].startswith('PIP缺几何')]
    print('PIP缺几何 rows:', gaps)

main()
