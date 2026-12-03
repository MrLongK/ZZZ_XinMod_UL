
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\gen_scope_reuse.py"
txt = io.open(p, encoding='utf-8').read()
start_mark = "    offgroups = [g for g in off_elem.findall('effect_group') if is_mechanic_group(g)]"
end_mark = "    for eg in apply_delta_effects(offgroups, d):"
s = txt.find(start_mark)
e = txt.find(end_mark)
assert s > 0 and e > s, (s, e)
new_block = '''    offgroups = [g for g in off_elem.findall('effect_group') if is_mechanic_group(g)]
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
'''
txt = txt[:s] + new_block + txt[e:]
io.open(p, 'w', encoding='utf-8', newline='').write(txt)
print("patched")
