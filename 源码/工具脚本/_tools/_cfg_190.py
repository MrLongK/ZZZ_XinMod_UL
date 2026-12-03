
import io
p = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\XinScopeNV.cfg"
s = io.open(p, encoding='utf-8').read()
if 'NvInsideMask' not in s:
    s = s.rstrip('\n') + '\n# 有 XinScopeNV.unity3d 且该项为 1 时：夜视只在镜片圆内（屏幕近似）；没有该 bundle 则自动退回原版全屏夜视\nNvInsideMask=1\n'
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('cfg ok')
