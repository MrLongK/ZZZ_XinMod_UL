
## 已确认事实库追加（2026-11-09 · 夜视瞄准镜：夜视状态与开镜状态绑定）

1. **【坑：照抄 modArmorNightVision 的 onSelfItemActivate 在枪瞄具上永远不会自动触发】** 配件（ItemClassModifier）的激活态 ItemValue.Activated 默认 0，只有玩家在「可激活物品」径向菜单/快捷键里手动 toggle 才置 1（UIRadialSystem.SetActivatableItemData :421968-421977、handleActivatableItemCommand :421981-422002）；Inventory.syncHeldItem 与 toolbelt 同步按 Activated 派发 onSelfItemActivate/Deactivate（:161761-161795 / :153199-153226）。⇒ 装镜后必须按 F 才有夜视。

2. **【正确触发：onSelfAimingGunStart/Stop】** EntityPlayerLocal.SetMoveState 在 aimingGun != moveStateAiming 时 FireEvent(onSelfAimingGunStart/Stop)（:135138-135148）；经 EntityAlive.FireEvent（:121138-121155）→ Inventory.FireEvent（:152878-152888）→ ItemValue.FireEvent 转发 Modifications（:163716-163753），枪上配件收得到。落地：modGunXinThermalScope 的夜视组改为 onSelfAimingGunStart(1) / onSelfAimingGunStop(0) / onSelfEquipStop(0)（兜底）。

3. **【夜视效果本体链路】** MinEventActionModifyScreenEffect（:200457-200485）→ EntityPlayerLocal.ScreenEffectManager.SetScreenEffect → ScreenEffectManager.Update（:514614-514647）强度变化时 WorldEnvironment.SetNightVision（:319208-319211，nightVisionBrightness = intensity*0.4）→ 参与世界环境光照（:318992）。同名屏幕效果只有一份，侧挂夜视仪与瞄具同时开会互相覆盖（既有交互，未改）。

详见 其他文件\\历史文档\\docs/瞄具系统/2026-11-09_夜视瞄准镜开镜联动.md。生成器口径不变：源码\\工具脚本\\_源码\\工具脚本\\tools/gen_scope_reuse.py --check 漂移仍为 0（元素内注释不保留，说明性注释一律写在元素外）。
