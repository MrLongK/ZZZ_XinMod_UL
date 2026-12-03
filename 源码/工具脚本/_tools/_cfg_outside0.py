
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
s = s.replace('OutsideDarkness=1', 'OutsideDarkness=0')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print([l for l in s.splitlines() if l.startswith('OutsideDarkness') or l.startswith('CircleRadiusPct') or l.startswith('MaskEnabled')])
