
## 已确认事实库追加（2026-11-09 · XinScopeNV v1.2.0 部署与加载验证）

1. **【部署完成（实证）】** BepInEx\plugins\XinScopeNV.dll 由 12288 B（v1.1.0）替换为 13312 B（v1.2.0），md5 8d6babb0f87078860be856806ca232d4 与 Mods\ZZZ_XinMod_UL\plugins\XinScopeNV.dll 一致；旧版备份 XinScopeNV.dll.bak_20261109_001133；.new 已删除；日志 其他文件\\备份\\backups\_autodeploy_scopenv.log。

2. **【加载验证（自启→自抓→自关，符合日志纪律）】** 启动日志 其他文件\\备份\\backups\_verify_scopenv_120.txt 第 119-120 行：Loading [XinScopeNV 1.2.0]，随后 v1.2.0 已加载 Enabled=True SyncCam=True CmdBuf=False HideGlass=True NvMaterial=True IdleOff=True；无插件异常；抓到该行后立即 taskkill（游戏未进世界）。

3. **【当前生效开关】** Enabled=1 / SyncCameraParams=1 / CopyCommandBuffers=0 / HideGlassOnNonNv=1 / UseNvMaterial=1 / IdleDisableScopeCam=1 / HidePipScopeWhenIdle=1（后两项为 2026-11-09 针对"海市蜃楼式透明画面复制"新增；CfgSummary 目前只打印了 IdleOff，未打印 HidePip，属日志字段缺口，不影响功能）。

4. **【待用户实测】** ① 持枪不开镜是否仍有镜片内的画面拷贝；② 开镜是否仍正常放大（非夜视镜无玻璃层）；③ 夜视镜开镜是否变夜视且夜里变亮；④ 若开镜镜内黑屏/空白，先把 HidePipScopeWhenIdle 置 0 复测（ULM 在开镜时会自行 SetActive，但需实测确认没有被我们抢占）。
