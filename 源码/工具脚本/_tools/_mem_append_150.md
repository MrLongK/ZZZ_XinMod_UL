
- **XinScopeNV v1.5.0（2026-11-09）**：开镜必须同时做 SetModelLayer(10) 与主相机 cullingMask &= ~(1<<10)（只做前者镜筒仍会挡脸）；圆形遮罩改用 GUI.DrawTexture(alphaBlend=true)，否则出方块。
