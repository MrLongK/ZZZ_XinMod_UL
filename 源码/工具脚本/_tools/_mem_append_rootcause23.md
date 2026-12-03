
- **"没有圆也没有夜视"根因（2026-11-09）**：该构建 Shader.Find("Unlit/Transparent") 返回 null ⇒ 圈内合成直通、且 DriveNv 把全局夜视压成 0 ⇒ 夜视全消失；同时当时无任何圆环绘制代码 ⇒ 无圆。教训：7DTD/UL 构建里内置 shader 名不可靠，绘制兜底要走 GUI.DrawTexture（GUI 自带着色器必存在）。v2.3.0 已改 GUI 圆环 + shader 候选链 + 缺料时退回全屏夜视。
