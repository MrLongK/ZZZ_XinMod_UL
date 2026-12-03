
# -*- coding: utf-8 -*-
r"""让 4 件自研瞄具「逐字复用」官方瞄具的机制部分。

口径：
  * 机制（effect_group 里带 triggered_effect 的组 + 全部 item_property_overrides）**只从官方元素原样拷贝**，
    不从零手写 —— 官方数据源 = UL 合并后的运行时配置 XmlCache\item_modifiers.xml（SPEC 事实库 2440）。
  * 本件自有部分只保留：<property>（名称/图标/经济值/DisplayType）、纯 passive 数值组、滤镜/特效组。
  * 唯一允许的差异（DELTAS）：* 里的 Zoom_max_out / Zoom_max_in、ULM_StartPipScope 的 zoom；
    以及红点（LimbScope）额外补 CrosshairOnAim=true。

用法：
  python gen_scope_reuse.py --apply    # 重写目标文件
  python gen_scope_reuse.py --check    # 只比对，不写（漂移检测）
"""
import io, os, re, sys, time
import xml.etree.ElementTree as ET

CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"

# glass_in = 满倍时镜片玻璃的 zoom_in_metallic_roughness（原版 "0,1" 近镜面 → 反光压暗画面；
# 2026-11-09 用户选择「只调镜片」方案，降光泽度到 0.25 让圆圈内更通透。属声明的差异项。）
DELTAS = {
    'modGunXinSkullScope':   dict(src='modGunScopeLarge',  zoom_out='14', zoom_in='7',  pip_zoom='4,8', crosshair=True, glass_in='0,0.25', no_pip=True),
    'modGunXinTorsoScope':   dict(src='modGunScopeMedium', zoom_out='18', zoom_in='18', pip_zoom='3,3', crosshair=True, glass_in='0,0.25', no_pip=True),
    'modGunXinThermalScope': dict(src='modGunScopeLarge',  zoom_out='14', zoom_in='14', pip_zoom='4,4', crosshair=True, glass_in='0,0.25', no_pip=True),
    'modGunXinLimbScope':    dict(src='modGunReflexSight', zoom_out='55', zoom_in='55', pip_zoom=None,  crosshair=True, glass_in=None),
}

MECH_ACTIONS = ('ULM_', 'SetTransformActive', 'AttachPrefabToHeldItem')
MARKER = '_tools/gen_scope_reuse.py'

def is_mechanic_group(eg):
    for t in eg.iter('triggered_effect'):
        act = t.get('action') or ''
        if any(k in act for k in MECH_ACTIONS):
            return True
    return False

def esc(v):
    return (v.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;').replace('"', '&quot;'))

def ser(node, depth):
    ind = '\t' * depth
    attrs = ''.join(' %s="%s"' % (k, esc(v)) for k, v in node.attrib.items())
    if len(node) == 0 and not (node.text or '').strip():
        return ['%s<%s%s/>' % (ind, node.tag, attrs)]
    out = ['%s<%s%s>' % (ind, node.tag, attrs)]
    if (node.text or '').strip():
        out[-1] = out[-1][:-1] + '>' + node.text.strip()
    for ch in node:
        out += ser(ch, depth + 1)
    out.append('%s</%s>' % (ind, node.tag))
    return out

def official_elements():
    root = ET.parse(CACHE).getroot()
    return {m.get('name'): m for m in root.iter('item_modifier')}, os.path.getmtime(CACHE)

def apply_delta_overrides(ovs, d):
    for o in ovs:
        if o.get('name') == '*':
            for p in o.findall('property'):
                if p.get('name') == 'Zoom_max_out' and d['zoom_out']: p.set('value', d['zoom_out'])
                if p.get('name') == 'Zoom_max_in' and d['zoom_in']: p.set('value', d['zoom_in'])
            if d.get('crosshair') and not any(p.get('name') == 'CrosshairOnAim' for p in o.findall('property')):
                o.insert(0, ET.Element('property', {'name': 'CrosshairOnAim', 'value': 'true'}))
    return ovs

def apply_delta_effects(egs, d):
    for eg in egs:
        for t in eg.iter('triggered_effect'):
            if (t.get('action') or '').startswith('ULM_StartPipScope'):
                if d.get('pip_zoom'):
                    t.set('zoom', d['pip_zoom'])
                if d.get('glass_in'):
                    t.set('zoom_in_metallic_roughness', d['glass_in'])
    return egs

def build(target_name, our_elem, off_elem, d, cache_ts):
    lines = []
    lines.append('\t<!-- 2026-11-09 · 机制部分（含 %d 条 item_property_overrides）逐字复用官方 %s'
                 % (len(off_elem.findall('item_property_overrides')), d['src']))
    lines.append('\t     数据源 = UL 合并后的运行时配置 XmlCache\\item_modifiers.xml（cache %s）；'
                 % time.strftime('%Y-%m-%d %H:%M', time.localtime(cache_ts)))
    lines.append('\t     本件只改 <property>/数值 passive/滤镜，不开镜链路手写。由 %s 生成，勿手改。 -->' % MARKER)
    lines.append('\t<item_modifier%s>' % ''.join(' %s="%s"' % (k, v) for k, v in our_elem.attrib.items()))
    for p in our_elem.findall('property'):
        lines += ser(p, 2)
    for eg in our_elem.findall('effect_group'):
        if not is_mechanic_group(eg):
            lines += ser(eg, 2)
    for o in apply_delta_overrides([o for o in off_elem.findall('item_property_overrides')], d):
        if d.get('no_pip'):
            # 2026-11-09：不再使用 UL 的画中画开镜（只借它的瞄具模型）⇒ 去掉 HUD 遮罩贴图，
            # 改由插件自绘圆形镜片（画面 = 主相机原生 FOV 放大，清晰）。
            for p in list(o.findall('property')):
                if p.get('name') == 'Zoom_overlay':
                    o.remove(p)
        lines += ser(o, 2)
    offgroups = [g for g in off_elem.findall('effect_group') if is_mechanic_group(g)]
    if d.get('no_pip'):
        # no_pip 模式（2026-11-09，用户要求不再使用 UL 的画中画开镜、只借瞄具模型）：
        #   ① 丢掉整个 'Picture in Picture Scopes' 组（ULM_StartPipScope / ULM_StopPipScope）
        #   ② 组内逐条删掉 ULM_AddPrefabToHeldItem（PipScope 预置体）
        #   ③ 保留 AttachPrefabToHeldItem / SetTransformActive（这些才是瞄具模型本身）
        keep = []
        for g in offgroups:
            if (g.get('name') or '') == 'Picture in Picture Scopes':
                continue
            for parent in list(g.iter()):
                for child in list(parent):
                    if child.tag == 'triggered_effect' and 'ULM_AddPrefabToHeldItem' in (child.get('action') or ''):
                        parent.remove(child)
            keep.append(g)
        offgroups = keep
    for eg in apply_delta_effects(offgroups, d):
        lines += ser(eg, 2)
    lines.append('\t</item_modifier>')
    return '\n'.join(lines)

def find_element_span(text, name):
    start = text.find('<item_modifier name="%s"' % name)
    if start < 0:
        raise SystemExit('not found: ' + name)
    cs = text.rfind('<!--', max(0, start - 3000), start)
    if cs >= 0 and MARKER in text[cs:start] and text[cs:start].rstrip().endswith('-->'):
        start = text.rfind('\n', 0, cs) + 1
    tagend = text.find('>', start)
    tagend = text.find('<item_modifier name="%s"' % name)
    close_at = text.find('>', tagend)
    if text[close_at - 1] == '/':
        return start, close_at + 1
    depth, i = 1, close_at + 1
    tag_re = re.compile(r'<(/?)item_modifier\b[^>]*?(/?)>')
    while depth:
        m = tag_re.search(text, i)
        if not m:
            raise SystemExit('unbalanced: ' + name)
        if m.group(1) == '/':
            depth -= 1
        elif m.group(2) != '/':
            depth += 1
        i = m.end()
        if depth == 0:
            return start, m.end()
    raise SystemExit('unbalanced: ' + name)

def main():
    check_only = '--check' in sys.argv
    off, ts = official_elements()
    text = io.open(TARGET, encoding='utf-8').read()
    ours = {m.get('name'): m for m in ET.parse(TARGET).getroot().iter('item_modifier')}
    report = []
    for name, d in DELTAS.items():
        if name not in ours:
            raise SystemExit('missing our item: ' + name)
        if d['src'] not in off:
            raise SystemExit('missing official item: ' + d['src'])
        s, e = find_element_span(text, name)
        report.append((name, d['src'], text[s:e], build(name, ours[name], off[d['src']], d, ts)))
    print('cache ts:', time.strftime('%Y-%m-%d %H:%M', time.localtime(ts)))
    diff = []
    for n, src, old, new in report:
        # 头部来源注释（含 cache 时间戳）不参与漂移判定，只比元素本体
        def body(x):
            i = x.find('<item_modifier')
            return x[i:].strip() if i >= 0 else x.strip()
        same = body(old) == body(new)
        if not same:
            diff.append(n)
        print('%-24s <- %-18s old=%6d new=%6d %s' % (n, src, len(old), len(new), 'same' if same else 'CHANGED'))
    if check_only:
        print('CHECK: drift items =', diff)
        return
    out = text
    for n, src, old, new in sorted(report, key=lambda r: -text.find('<item_modifier name="%s"' % r[0])):
        s, e = find_element_span(out, n)
        out = out[:s] + new + out[e:]
    ET.fromstring(out.encode('utf-8'))
    io.open(TARGET, 'w', encoding='utf-8', newline='').write(out)
    print('WRITE ok, well-formed, bytes:', len(out))

main()
