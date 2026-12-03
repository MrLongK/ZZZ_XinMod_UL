
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "2.0.0";', 'public const string Version = "2.0.1";')

# DriveNv：圈内模式判据改为「有游戏自带 NV 材质」（不再依赖 unity3d）
s = s.replace('            bool insideMode = (NvCompositeMaterial != null && NvInsideMask);',
              '            bool insideMode = (NvInsideMask && VanillaNvMaterial() != null);')

# bundle 缺失日志不再声称"退回全屏"，改为说明改用游戏自带材质
s = s.replace('                Log.LogInfo("[" + ModTag + "] 未找到 XinScopeNV.unity3d ⇒ 夜视退回原版全屏模式");',
              '                Log.LogInfo("[" + ModTag + "] 未找到 XinScopeNV.unity3d（不再需要）⇒ 使用游戏自带 NightVision 材质做圈内合成");')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched 2.0.1')
