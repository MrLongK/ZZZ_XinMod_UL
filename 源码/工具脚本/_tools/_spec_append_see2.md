
## 已确认事实库追加（2026-11-09 · 开镜「方块整块不显示 / 看穿建筑」修正与镜内画面规则）

1. **【症状归因（候选，按低成本排序）】** UL 的 PIP 副相机只继承 7 项相机参数（StartPipScope :60572-60581），未继承 clearFlags/背景色与主相机的 CommandBuffer；若副相机沿用主相机的 Umbra 遮挡剔除结果，会把本该可见的方块判为被遮挡 ⇒ 墙整块消失、看穿建筑。另：cullingMask 未跟随主相机（本次未动）。

2. **【落地：插件 XinScopeNV v1.1.0（cfg 可单开关）】** ① ScopeCamera.useOcclusionCulling 强制 false；② clearFlags/backgroundColor/near/far/renderingPath/allowHDR 与主相机对齐；③ 复制主相机各 CameraEvent 的 CommandBuffer（CopyCommandBuffers 可关）；④ 非夜视镜隐藏 PipScope 下的 ScopeGlass（只留放大画面），夜视镜保留；⑤ 夜视镜取原版 Resources/ScreenEffects/NightVision 材质按相机 blit（UseNvMaterial 可关）+ 环境光抬升。源码 源码\\Source\夜视区域限制\ScopeNightVision.cs；cfg Mods\ZZZ_XinMod_UL\XinScopeNV.cfg。

3. **【PIP 显示部件职责（反编译实证）】** 承载放大画面的是 PipScope 下的 ScopeView（StartPipScope :60566/:60581 里 targetTexture = ScopeView 材质 mainTexture）；ScopeGlass 只是叠加玻璃层（:60615-60619 取材质、:60626-60647 改 _Metallic/_Glossiness）；ScopeBlur 是圈外模糊层（:60605-60612，_Radius=blur）。⇒ 隐藏 ScopeGlass 不影响放大画面本身。

4. **【二分排查法】** 若开镜仍异常：先 CopyCommandBuffers=0 重启试，再 SyncCameraParams=0 重启试，用两次结果定位是 CommandBuffer 复制还是遮挡剔除/参数对齐引起。

详见 其他文件\\历史文档\\docs/瞄具系统/2026-11-09_开镜透视与镜内画面修正.md。
