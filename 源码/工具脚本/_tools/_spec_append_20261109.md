
## 已确认事实库追加（2026-11-09 · 瞄具开镜 PIP 失效：Tags 整条覆盖是主因 + 机制复用口径）

1. **【根因·主**：枪的 Tags 被**整条** `<setattribute>` 覆盖，UL 的 `pipScope` / `mods*` 标签被抹掉】** `Mods\ZZZ_XinMod_UL\Config\items.xml` 旧 L811-847 共 33 条，把每把枪的 Tags 整串替换成「原版值 + doubleTapCapable」；实测有 11 把**原版**枪被抹掉 `pipScope` 与 `modsPipePistol/modsPistol/modsMagnum/modsVulture/modsSMG/modsPipeMachineGun/modsAK47/modsAR/modsSniperRifle/modsDoubleBarrel/modsAutoShotgun` 以及 `customLightBeam/vanilla`（另 22 把 UL 自家枪无损）。**正确写法 = 增量**：`<csv xpath="/items/item[@name='X']/property[@name='Tags']/@value" op="add">标签</csv>`（`XmlPatcher.CsvOperationsByXPath`：assembly_csharp_full.txt:552843-552972 支持属性、已存在则不加、幂等）。

2. **【`pipScope` 是画中画镜唯一开关；`modsXxx` 决定 PipScope 预置体挂哪】** 瞄具件的 `<effect_group name="Picture in Picture Scopes">` 带 `requirement HoldingItemHasTags tags="pipScope"`，`ULM_AddPrefabToHeldItem ...?PipScope` 各条按 `modsPipeRifle/modsHuntingRifle/modsLeverRifle/modsSniperRifle/modsAK47/modsAR/modsM60/modsSMG/modsPipePistol/modsPistol/modsMagnum/modsVulture/modsPipeMachineGun/modsCompoundCrossbow/modsIronCrossbow` 分流。`MinEventActionULM_StartPipScope`（ul_decomp.txt:60536-60545）在 `FindDeepChild(heldItem,"PipScope")==null` 时直接 `break` ⇒ `hasScopeCam` 恒 false。

3. **【开镜表现由 `OnScreenOverlay` 的两条分支决定】** `ItemActionULM_Zoom.OnScreenOverlay`（:100974）在 `第一人称 && PictureInPictureScopes && hasScopeCam` 时**直接 return**（走 PIP 预置体 = 圆形 + 圈外 `blur` + 圈内放大）；否则走 :100978-100999 的旧式分支（4 个黑矩形 + `sniper_zoom_overlay.tga` + 枪模切 layer 10）。`OnHoldingUpdate`（:101188-101226）按 `hasScopeCam` 二选一：有 PIP 就只更新 ScopeCamera FOV，没有就把**主相机** FOV 压到 `CurrentZoom` ⇒ 凡 PIP 没起来，玩家看到的是「相机怼在镜座上的裸模型」或「整片黑框」。

4. **【item_modifier 的 `Extends` 不继承机制】** `ItemModificationsFromXml.parseItem`（assembly_csharp_full.txt:195164-195233）：`Extends` 只拷 `Properties`；`item.Effects` 由**本元素**再解析（:195233），`item.PropertyOverrides` 由本元素自己的 `item_property_overrides` 重建（:195178-195207）。⇒ 「继承官方瞄具」在数据层不存在，复用只能「逐字搬官方节点」或「Harmony 复制引用」。本次取前者。

5. **【落地口径：生成器 + 漂移检查】** `源码\\工具脚本\\_源码\\工具脚本\\tools\gen_scope_reuse.py` 从运行时真值 `%APPDATA%\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml` 取官方件机制节点，逐字写进 4 件自研瞄具（Skull←ScopeLarge / Torso←ScopeMedium / Thermal←ScopeLarge / Limb←ReflexSight），只留三个声明的差异：`*` 的 `Zoom_max_in/out`、`ULM_StartPipScope` 的 `zoom`、红点补 `CrosshairOnAim`。`--check` 必须 0 漂移（当前 0）。原手抄版的三处被纠正：抄了未合并 UL 的原版（缺 `Barrel/scope` 与 `stockSights` 分组）、`ULM_AddPrefabToHeldItem` 被 `pipScope` 门控、红点误用 `ScopeSmall` 的 351 条镜位表（应为 `ReflexSight` 的 71 条）。

6. **【修正既有事实 2401：XmlCache 里**有** `item_modifiers.xml`】** 2026-11-09 实测 `%APPDATA%\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml` 存在（2.8 MB，含原版+UL `<set>`+`insertAfter` 合并结果），可直接作为「官方最终配置」数据源；改本模组自己的 `item_modifiers.xml` 时无需清缓存（源文件 mtime 变新会自动重算）。

7. **【全适配矩阵脚本】** `源码\\工具脚本\\_源码\\工具脚本\\tools\audit_scope_matrix.py` 输出 `其他文件\\历史文档\\docs\瞄具系统\2026-11-09_瞄具全适配矩阵.md/.csv`：52 把枪 × 4 件镜，实测 PIP正常 7/17/7、红点无PIP 46、PIP缺几何 0、不可装 6..45、与官方逐枪缺口 0。

详见 `其他文件\\历史文档\\docs\瞄具系统\2026-11-09_瞄具开镜PIP失效修复.md`；脚本 `源码\\工具脚本\\_源码\\工具脚本\\tools\gen_scope_reuse.py`（--check）、`源码\\工具脚本\\_源码\\工具脚本\\tools\audit_scope_matrix.py`、`源码\\工具脚本\\_源码\\工具脚本\\tools\fix_gun_tags_incremental.py`、`源码\\工具脚本\\_源码\\工具脚本\\tools\verify_tags_incremental.py`；备份 `其他文件\\备份\\backups\items.xml.bak_20261109_scope`、`其他文件\\备份\\backups\item_modifiers.xml.bak_20261109_scope`。
