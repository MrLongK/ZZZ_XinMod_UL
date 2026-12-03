
## 已确认事实库追加（2026-11-09 · 开镜仍看到镜筒/黑方块：cullingMask 未摘 layer 10 + 遮罩 alpha 未生效）

1. **【镜筒挡脸的根因】** v1.4.0 只做 player.SetModelLayer(10)（把模型切到 layer 10），但**没有把 1<<10 从主相机 cullingMask 里摘掉** ⇒ 相机照样渲染 layer 10，镜头里仍是枪体/镜筒内壁（截图那几圈同心环就是镜筒）。原版 ItemActionULM_Zoom.OnScreenOverlay 的写法是「SetModelLayer(10) + playerCamera.cullingMask &= -1025」两件事都做（ul_decomp.txt:982-987）。

2. **【黑方块根因】** 遮罩用 Graphics.DrawTexture 绘制，alpha 通道未被 GUI 混合尊重 ⇒ 圆盘看起来是方块。改 GUI.DrawTexture(rc, tex, ScaleMode.StretchToFill, true)（alphaBlend=true）后按贴图 alpha 正常出圆。

3. **【v1.5.0 改动】** ① 开镜：savedLayer/savedCulling 备份 → SetModelLayer(10) + 主相机 cullingMask &= ~(1<<10)；收镜：两者全部还原。② 遮罩改 GUI.DrawTexture(alphaBlend)。版本 1.5.0，BepInEx\plugins\XinScopeNV.dll = 15360 B，加载日志确认 Loading [XinScopeNV 1.5.0]，无异常。
