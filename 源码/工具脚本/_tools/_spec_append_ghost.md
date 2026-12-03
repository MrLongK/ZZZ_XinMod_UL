
## 已确认事实库追加（2026-11-09 · 登录后全屏「虚影」排查（进行中，含待确认项））

1. **【本机画质设定（日志实证）】** OptionsGfxUpscalerMode=2、OptionsGfxFSRPreset=2、OptionsGfxAA=1、OptionsGfxAASharpness=0.5、OptionsGfxOcclusion=True、Bloom/SSAO/MotionBlur 均关 ⇒ FSR3 时间性放大 + AA 处于开启态。

2. **【我方插件在该会话的运行实况】** 日志有：XinScopeNV v1.1.0 已加载 Enabled=True SyncCam=True CmdBuf=True HideGlass=True NvMaterial=True；已复制主相机 CommandBuffer 5 个到 ScopeCamera；已取到原版 NightVision 材质；无异常栈 ⇒ 插件未崩溃。

3. **【双镜叠加已排除（数据核对）】** ulmGunKineticAssaultRifleAKM12 的 tags = pipScope + stockSights，但没有任何 mods* 标签 ⇒ 不会命中 ULM_AddPrefabToHeldItem（挂载块按 mods* 分流，实测无任何枪同时命中 2 块）；4 件自研镜各含 1 条 SetTransformActive StockSights=false（共 4 条）⇒ 双镜/双预置体不是本症状来源。

4. **【候选根因（待确认）】** ① FSR3/TAA 历史帧错配：时间性放大依赖全局 _PrevViewProjMatrix / _CurrViewProjMatrix（ScreenEffects.OnPreRender，assembly 反编译 514604-514610），而 ULM 给 ScopeCamera 另建独立 PostProcessLayer（StartPipScope 60583），同帧两台相机渲染易让主相机历史帧错配 ⇒ 整屏残影/拖尾；② 2026-11-09 新增的「复制主相机 CommandBuffer 给 ScopeCamera」（5 个）可能含写全局纹理/目标的 pass，副相机再执行一次产生重复影像；③ 存档区块加载异常（Skipping loading of active block data for 2Entry）与显示无关，已排除。

5. **【处置】** 先把 XinScopeNV.cfg 的 CopyCommandBuffers 改为 0（最小二分，其余开关不动）；若虚影消失且「透视」问题回归，则改为选择性只复制 ImageEffects 之前的必要事件，不再全量复制。
