
## 已确认事实库追加（2026-11-09 · "既没有圆，也没有夜视" 根因 + v2.3.0 修复）

1. **【根因（日志实证）】** 21:45 那次运行的日志同时出现三行：
   · "已取用游戏自带 NightVision 材质（圈内合成用）"（说明 VanillaNvMaterial 成功）
   · "圈内合成方式: 不可用（缺 Unlit/Transparent）"（Shader.Find("Unlit/Transparent") 返回 null）
   · "遮罩绘制方式: OnGUI 回退"（maskMat 也是 null）
   ⇒ 连锁结果：① 圈内合成没有材质 ⇒ Graphics.Blit(src,dst) 直通 ⇒ 圈内没有夜视；② DriveNv 的 insideMode 当时只判 VanillaNvMaterial 成功 ⇒ 把全局 SetScreenEffect("NightVision",0) 压掉了 ⇒ 连全屏夜视也没有 ⇒ **夜视彻底消失**；③ 当时没有任何"圆环"绘制代码，且 OutsideDarkness=0 时遮罩整体跳过 ⇒ **画面上没有圆**。二者叠加即用户所见"既没有圆，也没有夜视"。

2. **【结论】** 该构建里 Shader.Find("Unlit/Transparent") 不可用（游戏/UL 可能剔除了该内置 shader 变体）。任何依赖单一 Shader.Find 名称的绘制都不可靠，必须用「必然存在的绘制路径」兜底。

3. **【v2.3.0 修复三点】**
   · 圆：新增 EnsureRing + DrawRingGui —— 用 GUI.DrawTexture（GUI 自带着色器必然存在，零 Shader.Find 依赖）绘制烘焙好的圆环贴图（RGBA32，size=clamp(diam+2*rim,256,2048)，环内边界=目标半径，避免环外偏 3px），GUI.depth=100 使其位于 HUD 之下；RimPx 控制线宽（默认 3）。
   · 圈内夜视：PickCopyMaterial 改为候选链 UI/Default → Sprites/Default → Unlit/Texture → Unlit/Transparent → Unlit/Transparent Colored → Hidden/Internal-Colored，并打印实际选中的 shader 名；全缺失时再用游戏自带 NightVision 的 shader（Intensity=0）。
   · 安全降级：DriveNv 的 insideMode 追加 PickCopyMaterial() != null；合成不可用时不再压全局夜视，改为原版全屏夜视（宁可全屏，不可消失）。

4. **【部署状态（未完成判据）】** XinScopeNV 2.3.0 = 23552 B 已生成（dll 内含字符串 2.3.0 / NvInsideMask / RimPx），因游戏进程占用而暂存为 BepInEx\plugins\XinScopeNV.dll.new；autodeploy.ps1 监听进程（PID 8068）运行中，游戏退出后自动备份并换装。**完成判据（游戏日志出现 2.3.0）尚未达成**，待下次启动验证。

5. **【待验证】** UI/Default 等内置 shader 是否真实存在（v2.3.0 首次开镜会打印 "使用内置 shader: <name>"）；圆环是否如期出现在准星之外。
