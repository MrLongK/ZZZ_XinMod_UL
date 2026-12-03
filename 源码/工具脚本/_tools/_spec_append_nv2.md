
## 已确认事实库追加（2026-11-09 · 夜视作用区域：原版只能全屏，圆圈内需按相机时序施加）

1. **【原版夜视 = 全局 RenderSettings，不可能只作用于屏幕一块区域】** MinEventActionModifyScreenEffect（:200457）→ ScreenEffectManager.Update（:514614-514647）→ WorldEnvironment.SetNightVision（:319208-319211，nightVisionBrightness=intensity*0.4）→ AmbientSpectrumFrameUpdate（:318974-319010，每帧一次）写 RenderSettings.ambientSkyColor/ambientEquatorColor/ambientGroundColor。同一帧所有相机（主相机 + UL WeaponScopeCamera）共用这三项 ⇒ XML 层只能全屏。

2. **【落地：XinScopeNV 插件按相机时序施加】** 挂在 cameraTransform/WeaponScopeCamera 上，OnPreRender 里 set nightVisionBrightness=0.4 + 反射调用原版 AmbientSpectrumFrameUpdate（只让 ScopeCamera 拿到夜视），OnPostRender 复位为 0 再调用一次（全局复原）。状态来源 = EntityPlayerLocal.AimingGun + 手持枪 Modifications 含 modGunXinThermalScope（不再依赖 onSelfItemActivate/手动 F）。源码 源码\\Source\夜视区域限制\ScopeNightVision.cs，产物 BepInEx\plugins\XinScopeNV.dll。

3. **【BepInEx 版本口径】本机 BepInEx 是 6.x：ManualLogSource 只有 LogInfo/LogWarning/LogError（写 Info/Warning/Error 会 CS1061）**；插件编译 csc 在 VS2022 BuildTools 的 Roslyn，源码须先 stage 到 ASCII 临时目录（csc 按 ANSI 代码页解析路径，中文目录会乱码）。

4. **【退化与边界】** 反射找不到 WorldEnvironment 字段/方法时只打错误日志、无夜视，不崩；侧挂夜视仪 modGunXinNightVision 与护甲夜视仪仍为原版全屏夜视（独立功能，未改）。

详见 其他文件\\历史文档\\docs/瞄具系统/2026-11-09_夜视仅圆圈内生效.md。
