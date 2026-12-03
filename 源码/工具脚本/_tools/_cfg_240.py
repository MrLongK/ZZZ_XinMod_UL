
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
if 'NvIntensity' not in s:
    s = s.rstrip('\n') + '''
# ---- 夜视观感（圈内生效）----
# 原版夜视材质强度：0.2~2.0，越大越亮（提亮/去饱和由它负责）
NvIntensity=1.0
# 叠色（灰/绿/青）：R,G,B 0~1 + 不透明度 0~1（0=不叠色）。中性灰=0.55/0.55/0.55；偏绿=0.40/0.85/0.50
NvTintR=0.55
NvTintG=0.58
NvTintB=0.55
NvTintAlpha=0.15
# 透雾：0=不动 1=雾减弱一半 2=开镜期间关闭雾
NvFogClear=1
'''
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('cfg ok')
