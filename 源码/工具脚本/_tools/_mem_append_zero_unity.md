
- **零 Unity 方案（2026-11-09，XinScopeNV v2.0.1）**：不装 Unity、不写 shader、不打包 bundle —— 用游戏自带 Resources/ScreenEffects/NightVision 材质 blit 出「夜视版画面」，再用 GL.LoadOrtho + GL.TRIANGLES（128 段，内置 Unlit/Transparent）只贴回圆内；全局 SetScreenEffect 压 0，缺材质时自动退回全屏夜视。GL.TRIANGLEFAN 在 Unity 2022 已移除，必须手工展开三角形。
