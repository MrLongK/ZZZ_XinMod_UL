
## 已确认事实库追加（2026-11-09 · 开镜遮罩改「全屏圆形洞 + 镜内准星」（v1.7.0））

1. **【方框根因】** v1.6.0 的遮罩贴图被铺在一个「边长 = 2*CircleRadiusPct*屏高」的正方形 rect 上，正方形之外没有遮罩 ⇒ 屏幕边缘仍是亮的（截图里正方形外一圈发白）。修：遮罩改为生成「按屏幕宽高比校正」的整屏贴图（纹理分辨率 = 屏幕/2），铺满全屏后仍是正圆，圆外 alpha=OutsideDarkness（默认 1 = 全黑不可见）。

2. **【镜内准星】** 新增 ReticleEnabled / MilTicks：水平 + 垂直两条基准线（线宽 = max(1, 屏高/720)），中心下方等距 MilTicks 档刻度（半宽 = R*0.05），中心 3x3 像素点；全部用 1x1 黑贴图 + Unlit/Transparent 材质绘制，限制在圆半径内。

3. **【性能】** 遮罩贴图改用 Color32[] + SetPixels32（一次性生成，按屏幕分辨率/参数变化才重建），避免首次开镜的卡顿；纹理分辨率取屏幕的一半（2560x1440 ⇒ 1280x720）。

4. **【绘制顺序】** 遮罩与准星都在玩家相机 OnPostRender 里画（画面后、UI 前）⇒ 黑色遮罩不会压暗 HUD；若 Unlit/Transparent 不可用则回退 OnGUI（日志写明）。

5. **【部署】** BepInEx\plugins\XinScopeNV.dll = 17408 B（v1.7.0）；启动日志确认 Loading [XinScopeNV 1.7.0] 与 v1.7.0 已加载（NvMaterial=False IdleOff=True HidePip=True NoOcclusion=True），无异常。

6. **【cfg 现值（16 项）】** Enabled=1 SyncCameraParams=1 CopyCommandBuffers=0 HideGlassOnNonNv=1 UseNvMaterial=0 IdleDisableScopeCam=1 HidePipScopeWhenIdle=1 DisablePlayerOcclusion=1 MaskEnabled=1 CircleRadiusPct=0.40 OutsideDarkness=1 SoftEdge=0.05 HideWeaponModel=1 UseAmbientLift=0 ReticleEnabled=1 MilTicks=6。
