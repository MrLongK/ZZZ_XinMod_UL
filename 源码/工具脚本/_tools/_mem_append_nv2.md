
- **夜视只作用于圆圈内（2026-11-09）**：原版 NightVision 写的是 RenderSettings 全局环境光（只能全屏）⇒ 改用 BepInEx 插件 XinScopeNV：在 WeaponScopeCamera 的 OnPreRender 套用原版算法、OnPostRender 复原；XML 不再挂 ModifyScreenEffect。源码 源码\\Source\夜视区域限制\ScopeNightVision.cs，DLL 在 BepInEx\plugins\。详见 其他文件\\历史文档\\docs\瞄具系统\2026-11-09_夜视仅圆圈内生效.md
