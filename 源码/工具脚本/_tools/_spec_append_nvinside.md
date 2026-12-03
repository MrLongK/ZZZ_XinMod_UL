
## 已确认事实库追加（2026-11-09 · 圈内夜视（屏幕近似）落地状态 v1.9.0）

1. **【圈外不填色已落地】** cfg OutsideDarkness=0 ⇒ 遮罩贴图圈外 alpha=0，不覆盖任何颜色；副作用=屏幕上不再有可见圆盘边界（只剩十字/刻度）。

2. **【夜视接管方案（插件驱动，含自动降级）】** 已从 item_modifiers.xml 移除 modGunXinThermalScope 的 ModifyScreenEffect NightVision 组；改由插件 ScopeNvDriver.DriveNv 在开镜/收镜时驱动：
   · 若 Mods\ZZZ_XinMod_UL\XinScopeNV.unity3d 存在 且 NvInsideMask=1 → 全局屏幕效果置 0，改由玩家相机上的 ScopeNvComposite 在 OnRenderImage 里用 Xin/ScopeNvComposite 材质做「圈内屏幕近似夜视、圈外原画面」；
   · 否则 → 调 p.ScreenEffectManager.SetScreenEffect("NightVision", on?1:0, 0f)，行为与之前完全一致（原版全屏夜视）。实测日志：未找到 XinScopeNV.unity3d ⇒ 夜视退回原版全屏模式。

3. **【bundle 尚缺：本机未安装 Unity Editor】** 已写好着色器源码 源码\\Source\夜视区域限制\Shaders\XinScopeNvComposite.shader 与一键构建脚本 build_bundle.ps1（Unity 2022.3 batchmode 打 AssetBundle 到 Mods\ZZZ_XinMod_UL\XinScopeNV.unity3d）。本机 C:\Program Files\Unity* 不存在 ⇒ 必须装 Unity 2022.3.62f2 才能生成；不需要再改插件代码或 XML。

4. **【技术结论（可行性）】** 圈外不填色=零成本（不做绘制）；「夜视只在圈内」若要求原版光照级 NV，则必须双相机按相机时序切 nightVisionBrightness + mask 合成；若接受屏幕近似，则单相机 OnRenderImage 一次 blit 即可（本方案），代价是暗部提亮/阴影关系不如原版。两者都必须有能采样 mask 的自定义着色器（Unity 不能运行时编译 shader），因此必须走 AssetBundle。

5. **【部署】** XinScopeNV v1.9.0 = 20480 B 已部署 BepInEx\plugins\；启动日志确认加载与降级路径正常；已立即关闭进程。
