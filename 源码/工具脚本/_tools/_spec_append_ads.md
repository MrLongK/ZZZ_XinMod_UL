
## 已确认事实库追加（2026-11-09 · 开镜改为「原生 FOV 放大 + 自绘圆形遮罩」（弃用 UL 画中画））

1. **【用户新指令覆盖旧约束】** 2026-11-09 用户明确：不再使用 UL 的画中画开镜，只借它的瞄具模型；开镜画面仿《三角洲》狙击镜（大圆形镜片 + 圆内清晰放大，圈外模糊/不模糊可开关）。

2. **【为什么必须弃用 PIP】** UL 的 PIP 是另开 WeaponScopeCamera 渲染到 RenderTexture 再贴到 PipScope 面片（ul_decomp.txt:60541 / 60581）；清晰度受 RT 采样与副相机后处理/CommandBuffer 缺失影响（:60572-60581 只继承 7 项），要「画面一定清晰」只能走主相机原生 FOV 放大。

3. **【落地改动（XML，3 件带 PIP 的镜：Skull/Torso/Thermal）】** 由 源码\\工具脚本\\_源码\\工具脚本\\tools/gen_scope_reuse.py 的 no_pip 模式生成：删除 Picture in Picture Scopes 组（ULM_StartPipScope/StopPipScope）与每条 ULM_AddPrefabToHeldItem（PipScope 预置体），删除 * 里的 Zoom_overlay（否则回落到原版黑框+贴图遮罩）；保留 AttachPrefabToHeldItem（瞄具模型）、SetTransformActive scope、StockSights 关闭、Zoom_max_out/in、逐枪 ScopeCameraOffset/Rotation。Thermal 恢复 ModifyScreenEffect NightVision（开镜驱动，由主相机承担）。生成器 --check 漂移 0。

4. **【落地改动（插件 XinScopeNV v1.4.0）】** 新增：① 圆形遮罩（运行时生成 512x512 带渐变 alpha 的黑贴图，OnGUI 用 Graphics.DrawTexture 画在屏幕中心，圆内全透明 = 看到主相机原生放大画面）；② 开镜把玩家模型切 layer 10（隐藏枪体，替代原版 Zoom_overlay 分支的模型剔除），收镜恢复。保留 SyncCameraParams / HideGlassOnNonNv / IdleDisableScopeCam / HidePipScopeWhenIdle / DisablePlayerOcclusion；CopyCommandBuffers=0、UseNvMaterial=0。

5. **【已知限制（如实标注）】** 圈外「真模糊」需要自定义 shader 或 asset bundle（Unity 不能在运行时编译 shader）；本轮先提供「压暗 / 不压暗」开关（OutsideDarkness 0~1），真模糊列为后续可选。

6. **【部署与验证】** BepInEx\plugins\XinScopeNV.dll = 14848 B（v1.4.0，与 Mods 产物一致），自启抓日志确认 Loading [XinScopeNV 1.4.0]、v1.4.0 已加载 NvMaterial=False IdleOff=True HidePip=True NoOcclusion=True，无异常，随即关闭进程（未进世界）。
