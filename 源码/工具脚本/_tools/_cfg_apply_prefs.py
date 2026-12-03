
import io, re
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
def setk(s, k, v):
    pat = re.compile(r'(?m)^' + k + r'=.*$')
    if pat.search(s): return pat.sub(k + '=' + v, s, count=1)
    return s.rstrip('\n') + '\n' + k + '=' + v + '\n'
s = setk(s, 'NvIntensity', '1.0')
s = setk(s, 'NvTintR', '0.88')
s = setk(s, 'NvTintG', '0.92')
s = setk(s, 'NvTintB', '0.88')
s = setk(s, 'NvTintAlpha', '0.06')
s = setk(s, 'NvFogClear', '1')
s = setk(s, 'RimPx', '0')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('applied')
