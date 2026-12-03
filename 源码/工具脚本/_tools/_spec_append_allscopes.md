
## 已确认事实库追加（2026-11-09 · 覆盖画面铺到全部倍镜（红点除外）+ 每件镜按倍率适配（v1.8.0））

1. **【覆盖范围（实测矩阵）】** modGunXinSkullScope(zoom 14/7，4-8x) 覆盖=Y 夜视=N 半径=0.40；modGunXinTorsoScope(18/18，约3x) 覆盖=Y 夜视=N 半径=0.38；modGunXinThermalScope(14/14，约4x) 覆盖=Y 夜视=Y 半径=0.40；modGunXinLimbScope(红点 55/55) 覆盖=N 夜视=N（保持原状）。

2. **【按倍率适配的做法】** ① 每件镜独立圆形半径（cfg Skull_/Torso_/Thermal_CircleRadiusPct）；② 刻度间距按「当前相机 FOV」换算：屏幕像素 = 屏高 * 每档角间距(度) / FOV ⇒ 同一角度的刻度在不同倍率下屏幕间距等比变化；4-8x 滚轮变倍时自动跟随，不需要额外配置。

3. **【夜视严格性核验】** item_modifiers.xml 里 ModifyScreenEffect effect_name="NightVision" 只出现在 modGunXinThermalScope（行 1506-1508，onSelfAimingGunStart/Stop + onSelfEquipStop）；其余 3 件镜无任何夜视触发。插件侧 UseNvMaterial=0、UseAmbientLift=0 ⇒ 插件不再自行施加夜视，夜视只来自夜视镜的 XML。

4. **【红点未改】** modGunXinLimbScope 不在插件覆盖名单（PipScopes 只含 Skull/Torso/Thermal），不画遮罩、不隐藏枪体、无夜视，Zoom 仍 55/55（1x 开放式）。

5. **【部署】** XinScopeNV v1.8.0 = 18432 B；游戏运行时 DLL 被占用，已暂存 BepInEx\plugins\XinScopeNV.dll.new 并挂了 autodeploy 守护（游戏退出即备份旧 DLL 并替换），下次启动生效。

6. **【cfg 新增 6 键】** Skull_CircleRadiusPct=0.40 / Torso_CircleRadiusPct=0.38 / Thermal_CircleRadiusPct=0.40 / Skull_MilDeg=0.50 / Torso_MilDeg=0.50 / Thermal_MilDeg=0.50（MilTicks 仍为全局 6）。
