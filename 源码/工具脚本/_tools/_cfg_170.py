
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
s = s.replace('OutsideDarkness=0.75', 'OutsideDarkness=1')
s = s.replace('CircleRadiusPct=0.42', 'CircleRadiusPct=0.40')
if 'ReticleEnabled' not in s:
    s = s.rstrip('\n') + '\n# 镜内十字标线 + 向下刻度（下坠刻度）\nReticleEnabled=1\nMilTicks=6\n'
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print([l for l in s.splitlines() if '=' in l and not l.startswith('#')])
