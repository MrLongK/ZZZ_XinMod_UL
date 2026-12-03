
import io, os, re, xml.etree.ElementTree as ET
src = io.open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\audit_scope_matrix.py", encoding='utf-8').read()
src = src.rstrip()
assert src.endswith('main()')
src = src[:-len('main()')]
ns = {'__name__': 'x'}
exec(compile(src, 'audit', 'exec'), ns)
tags = ns['base_gun_tags']()
for g in ['gunShotgunT0PipeShotgun','gunShotgunT2PumpShotgun','gunShotgunT3AutoShotgun','gunHandgunPistolAdmin','gunToolDiggerAdmin','ulmGunKineticAssaultRifleAug1']:
    t = tags[g]
    hit = [x for x in ('noMods','noScopes','no2xscope','noreflexsight','noReflex') if x in t]
    print('%-40s slots=%s blocked_hit=%s' % (g, sorted(x for x in t if x.endswith('TopAttachments')), hit))
