
## 已确认事实库追加（2026-11-09 深夜 · 夜视镜内无夜视 + 镜内方块缺失：根因与 v1.3.0 修复）

1. **【镜内无夜视的根因：无效的自 blit + 渲染期改命令缓冲】** v1.2.0 在 ScopeCamera 的 OnPreRender 里 new CommandBuffer 并 Blit(CurrentActive, CurrentActive, nvMaterial)，再 AddCommandBuffer(AfterImageEffects)。源与目标都是当前活动目标（自 blit 无效），且 Unity 不允许在相机渲染期间增删命令缓冲 ⇒ 静默无效。日志有「已取到原版 NightVision 材质」（output_log_client__2026-11-09__00-13-07.txt:2315）但镜内无夜视，与该结论一致。修复：改用相机组件上的 OnRenderImage(src, dst) → Graphics.Blit(src, dst, nvMaterial)（Unity 会把同一相机的多个 OnRenderImage 串成链，可与 ULM 的 PostProcessLayer 共存）。

2. **【镜内方块整块缺失/看穿的根因：主相机 Umbra 遮挡剔除】** 日志 GamePref.OptionsGfxOcclusion = True（:1223）与 Occlusion: Enabled（:1651）。Umbra 可见性单元按世界原始结构烘焙，玩家自建砖房/走廊没有对应单元，会被误判为被遮挡 ⇒ 整块几何剔除、能看穿（截图里那个矩形窗口不开镜时同样存在 ⇒ 属主相机问题，非瞄具）。修复：新增 cfg DisablePlayerOcclusion=1，插件把主相机 useOcclusionCulling 置 false（每秒复核一次以覆盖相机重建），日志打一行；置 0 可恢复游戏原行为。

3. **【旁证排除】** 旧日志的「Skipping loading of active block data for 2Entry ... read past the end of the stream」属存档区块实体数据异常，只影响该实体，不会造成整片方块几何消失，故不作为本次主因。

4. **【v1.3.0 其余开关不变】** CopyCommandBuffers=0、IdleDisableScopeCam=1、HidePipScopeWhenIdle=1、HideGlassOnNonNv=1、SyncCameraParams=1、UseNvMaterial=1。

5. **【回退路径】** 若 OnRenderImage 方案仍不见夜视，下一步改用「自建临时 RT + 两段 blit」；若关闭主相机 Umbra 引起性能或视觉异常，把 DisablePlayerOcclusion 置 0。
