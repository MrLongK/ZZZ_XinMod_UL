
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
if 'RimPx' not in s:
    s = s.rstrip('\n') + '\n# 圆形边界线宽（像素）：0 = 不画圆；想更粗可调 5~8\nRimPx=3\n'
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('cfg RimPx ok')
