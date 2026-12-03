
## 已确认事实库追加（2026-11-09 · 夜视观感改造 v2.4.0，零 shader 路线）

1. **【用户目标】** UL 夜视仪观感 = 整体偏灰 + 提亮 + 细节清晰 + 透雾；不要黑框；只要最终视觉，不做方案对比。

2. **【技术决策（我方拍板，用户授权自行决定）】** 因本机无 Unity Editor（自定义 shader 需 AssetBundle，属外部依赖），采用零 shader 三件套：
   · 提亮：游戏自带 ScreenEffects/NightVision 材质 Intensity 可调（NvIntensity）
   · 偏灰/色调：圈内叠纯色层（NvTintR/G/B + NvTintAlpha），走 alpha 混合材质（UI/Default 或 Sprites/Default）
   · 透雾：开镜期间临时削弱/关闭 RenderSettings.fogDensity / fog，收镜恢复原值（只影响渲染，不改天气数据）
   该决定已写入长期记忆（memory_save 项目记忆「夜视观感改造用零shader叠加方案」）。

3. **【代码位置】** ScopeNightVision.cs v2.4.0：VanillaNvMaterial（L188）、PickBlendMaterial/TintTexture（新增，L243 前）、ScopeNvComposite.OnRenderImage 使用 NvIntensity 并追加叠色扇形、ScopeNvComposite.OnPreRender/OnPostRender 处理雾。

4. **【新增 cfg 项】** NvIntensity=1.0 / NvTintR=0.55 / NvTintG=0.58 / NvTintB=0.55 / NvTintAlpha=0.15 / NvFogClear=1（0=不动 1=雾减半 2=关闭）。

5. **【部署与验证】** XinScopeNV 2.4.0 = 25088 B 已直接部署 BepInEx\plugins\（游戏当时未运行，无需 .new）；短启动日志确认 Loading [XinScopeNV 2.4.0]、无异常，已立即关闭进程。

6. **【待验证】** 首次开镜会打印「叠色用 shader: <名字>」——据此确认 UI/Default 或 Sprites/Default 是否存在；若打印「无 alpha 混合 shader」则叠色不可用，仅保留提亮。
