
- **XinScopeNV v1.6.0 审核要点（2026-11-09）**：① 双重抬亮会导致白天过曝 ⇒ UseAmbientLift 默认 0；② 遮罩必须画在相机 OnPostRender（否则压暗 HUD），依赖 Unlit/Transparent 材质，缺失则回退 OnGUI 并在日志标注；③ 隐藏枪体必须 SetModelLayer(10) + 主相机 cullingMask &= ~(1<<10) 同时做。
