
## 已确认事实库追加（2026-11-09 · 用户选定的夜视观感参数）

用户拍板的偏好（已写入 cfg，改完重启生效）：
- 色调：白磷白（几乎不染色，只提亮）⇒ NvTintR=0.88 / NvTintG=0.92 / NvTintB=0.88 / NvTintAlpha=0.06
- 提亮：中 ⇒ NvIntensity=1.0
- 透雾：雾减弱一半 ⇒ NvFogClear=1
- 圆边界：完全不要 ⇒ RimPx=0（DrawRingGui 直接 return，屏幕无任何黑框）

注意：RimPx=0 后圆只有在"圈内与圈外画面对比明显"时才可感知（白天可能看不出边界）；要提示可把 RimPx 调 1~2。
