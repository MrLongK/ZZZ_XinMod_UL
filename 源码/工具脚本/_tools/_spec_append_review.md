
## 已确认事实库追加（2026-11-09 · 开镜代码多轮审核：v1.6.0 修正项与预期画面）

1. **【双重抬亮 ⇒ 白天过曝发白】** XML 的 ModifyScreenEffect NightVision 已经把 WorldEnvironment.nightVisionBrightness 抬起（:319208-319212），插件 ScopeNvApplier.OnPreRender 里又调 ApplyAmbient(true) 再抬一次 ⇒ 白天开镜整屏惨白（截图外圈纯白即此）。修：新增 cfg UseAmbientLift=0（默认关），OnPreRender 的 ambient 抬升受该开关控制。

2. **【遮罩会压暗 HUD】** 遮罩原先在 ScopeNvDriver.OnGUI（IMGUI 层，画在所有 UI 之后）绘制，圆外 75~90% 黑会把 HUD 一起压暗。修：改为挂在玩家相机上的 ScopeMaskOverlay.OnPostRender 绘制（画面已出、UI 未画）。OnPostRender 需要带 alpha 混合的材质，优先 Shader.Find("Unlit/Transparent")；若该 shader 不可用则回退 OnGUI（回退时 HUD 会被压暗，日志会打「遮罩绘制方式: OnGUI 回退」）。

3. **【只换层不摘遮罩 ⇒ 镜筒挡脸】** 见上一条事实：必须同时 player.SetModelLayer(10) 与 camera.cullingMask &= ~(1<<10)（ul_decomp.txt:982-987 原版做法）。v1.5.0 已修，v1.6.0 复核保留；并新增「仅第一人称时隐藏」（p.bFirstPersonView）。

4. **【遮罩 alpha 未生效 ⇒ 黑方块】** Graphics.DrawTexture 不吃贴图 alpha；GUI.DrawTexture 需 alphaBlend=true（v1.5.0 已修）；v1.6.0 走 PostRender + Unlit/Transparent 材质同样按 alpha 混合。

5. **【预期画面（供用户自验对照）】** 非夜视镜开镜：屏幕中央一个正圆盘（直径 = CircleRadiusPct*2 屏高，默认 0.42 ⇒ 0.84），圆内是主相机原生 FOV 放大（Zoom_max_out 14 ≈ 3.9x，4-8x 镜可滚轮变倍），圆外压暗 75%（OutsideDarkness），HUD 亮度不变，圆边 SoftEdge=0.05 渐变；枪体与镜筒不出现在圆内。夜视镜开镜：圆内外都有 NV 色调，但圆外仍被压暗 ⇒ 视觉上「圆内亮、圆外暗」，不再全屏惨白。

6. **【仍属未做（明确标注）】** 圈外「真模糊」需自定义 shader / asset bundle（Unity 不能在运行时编译 shader）；遮罩是屏幕空间圆，与镜筒几何无耦合（没有「从镜筒里看」的立体感）；无专属 ScopeCameraOffset 的枪视点会略偏后（模型已隐藏，影响小）。

7. **【部署】** BepInEx\plugins\XinScopeNV.dll = 16384 B（v1.6.0）；启动日志确认 Loading [XinScopeNV 1.6.0] 与 v1.6.0 已加载（NvMaterial=False IdleOff=True HidePip=True NoOcclusion=True），无异常；已立即关闭进程。
