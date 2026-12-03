
- **倍镜圈内偏暗/偏糊（2026-11-09）**：属 UL PIP 镜原生取舍（ScopeCamera 只继承 7 项相机参数，未继承主相机后处理/clearFlags）；已把 3 件带 PIP 瞄具的 zoom_in_metallic_roughness 由 0,1 调到 0,0.25（生成器 DELTAS.glass_in，漂移 0）。另：NightVision 屏幕效果是全屏 blit 材质（挂在单台相机上），旧配置开镜会让整屏变灰变暗 —— 已改为插件只在 ScopeCamera 内施加。
