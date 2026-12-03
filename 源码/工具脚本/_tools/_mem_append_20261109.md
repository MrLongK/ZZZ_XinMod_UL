
## 12. 2026-11-09 瞄具开镜 PIP 失效修复（详见 `其他文件\\历史文档\\docs\瞄具系统\2026-11-09_瞄具开镜PIP失效修复.md`）

- **主因**：`Config\items.xml` 旧 L811-847 的 33 条 `<setattribute ... property[@name='Tags']>` 把枪的 Tags **整条覆盖**，抹掉 UL 的 `pipScope` 与 `mods*`（11 把原版枪受害，含 §gunRifleT3SniperRifle§）⇒ 画中画镜链路整条不启动。
- **改法**：Tags 只做增量 —— `<csv ... op="add">doubleTapCapable</csv>`（幂等，不破坏 UL 标签）；4 件自研瞄具机制改为逐字复用官方件（生成器 `源码\\工具脚本\\_源码\\工具脚本\\tools\gen_scope_reuse.py`，`--check` 漂移必须 0）。
- **结论矩阵**：`其他文件\\历史文档\\docs\瞄具系统\2026-11-09_瞄具全适配矩阵.md`（52 枪 × 4 镜，PIP缺几何 0，与官方缺口 0）。
- **待用户实测**：进游戏按文档 §6 清单验证（狙击镜 / UL 三把 Kinetic / 红点 / 双管霰弹枪）。
