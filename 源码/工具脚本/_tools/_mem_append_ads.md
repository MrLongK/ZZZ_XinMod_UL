
- **开镜改造（2026-11-09）**：弃用 UL 画中画，只借瞄具模型；开镜 = 主相机原生 FOV 放大（清晰）+ 插件自绘圆形遮罩（cfg: MaskEnabled / CircleRadiusPct=0.36 / OutsideDarkness=0.9 / SoftEdge），开镜时玩家模型切 layer10 隐藏枪体；真模糊需自定义 shader（后续可选）。XML no_pip 模式由 源码\\工具脚本\\_源码\\工具脚本\\tools/gen_scope_reuse.py 生成。
