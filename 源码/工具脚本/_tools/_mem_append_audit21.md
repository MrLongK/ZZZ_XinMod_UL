
- **XinScopeNV v2.1.0（2026-11-09）**：核查修两处浪费 —— ① ScopeNvComposite 只在夜视镜开镜时 enabled（否则每帧白做一次全屏 blit）② OutsideDarkness<=0 时跳过遮罩贴图只画准星；圆扇形 128→256 段（增量 <0.01ms）。
