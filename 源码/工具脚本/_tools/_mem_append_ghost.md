
- **登录后全屏虚影（2026-11-09 排查中）**：本机 FSR3（UpscalerMode=2 / FSRPreset=2）+ AA 开启；双镜叠加已用数据排除（AKM12 无 mods* 标签、4 件镜各有 1 条 StockSights 关闭）；首疑 = FSR/TAA 历史帧错配 + 「复制 5 个主相机 CommandBuffer 给 ScopeCamera」。已把 XinScopeNV.cfg 的 CopyCommandBuffers 置 0 做二分，待重启回报。
