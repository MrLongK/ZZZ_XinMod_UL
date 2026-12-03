
import io, difflib, xml.etree.ElementTree as ET
src = io.open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\gen_scope_reuse.py", encoding='utf-8').read().rstrip()
assert src.endswith('main()'); src = src[:-6]
ns = {'__name__':'x'}
exec(compile(src,'g','exec'), ns)
off, ts = ns['official_elements']()
text = io.open(ns['TARGET'], encoding='utf-8').read()
ours = {m.get('name'): m for m in ET.parse(ns['TARGET']).getroot().iter('item_modifier')}
name='modGunXinLimbScope'; d=ns['DELTAS'][name]
s,e = ns['find_element_span'](text,name)
old = text[s:e]; new = ns['build'](name, ours[name], off[d['src']], d, ts)
print('marker branch start text:', repr(text[max(0,s-60):s+40]))
diff = list(difflib.unified_diff(old.split('\n'), new.split('\n'), lineterm='', n=1))
print(len(diff)); print('\n'.join(x[:150] for x in diff[:20]))
