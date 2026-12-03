
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
s = s.replace('OutsideDarkness=0.9', 'OutsideDarkness=0.75')
s = s.replace('CircleRadiusPct=0.36', 'CircleRadiusPct=0.42')
if 'UseAmbientLift' not in s:
    s = s.rstrip('\n') + '\n# 插件是否自己再抬一次环境光（默认 0：XML 的 NightVision 已经抬过一次，双开会白天过曝发白）\nUseAmbientLift=0\n'
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print([l for l in s.splitlines() if '=' in l and not l.startswith('#')])
