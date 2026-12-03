
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
if 'Skull_CircleRadiusPct' not in s:
    s = s.rstrip('\n') + '\n' + '\n'.join([
        '# 每件倍镜的圆形遮罩半径（占屏幕高度）与每档刻度角间距（度）——按各自放大倍数分别调',
        'Skull_CircleRadiusPct=0.40',
        'Torso_CircleRadiusPct=0.38',
        'Thermal_CircleRadiusPct=0.40',
        'Skull_MilDeg=0.50',
        'Torso_MilDeg=0.50',
        'Thermal_MilDeg=0.50']) + '\n'
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print([l for l in s.splitlines() if '=' in l and not l.startswith('#')])
