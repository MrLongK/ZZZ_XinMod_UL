
## 已确认事实库追加（2026-11-09 · 「圈外不填色 + 夜视仅圈内」可行性评估与落地）

1. **【圈外不填色（用户选 B：露出已放大的同一画面）已落地】** 只改 cfg：OutsideDarkness=0（遮罩贴图圈外 alpha=0，不覆盖任何颜色）。副作用：屏幕上不再有「可见的圆盘边界」（只剩镜内十字/刻度），若要边界感需另加细圆环（RimEnabled，未做）。

2. **【夜视仅圈内的技术瓶颈（结论）】** 7DTD 的夜视是**光照级**（ScreenEffectManager.Update → WorldEnvironment.SetNightVision → nightVisionBrightness → AmbientSpectrumFrameUpdate → RenderSettings.ambient*，均在光栅化之前），不是屏幕后处理 ⇒ 单相机无法只作用一块区域。两条可行路线：① 双相机（同一 FOV，B 相机开 NV）→ 各自渲到 RT → 用圆形 mask 合成（需要能采样 mask 的合成材质=自定义 shader）；② 单相机 + 屏幕空间 NV 近似 + mask 混合（同样需要自定义 shader）。⇒ **唯一阻塞点是需要自定义 shader/asset bundle**（Unity 不能运行时编译 shader；脚本层只能用 Unlit/Transparent 之类不支持"双纹理+mask"的内置 shader）。

3. **【若不准打包 shader 的退路】** 只能是「开镜期间 NV 全屏」（现状），或「圈外压暗把 NV 视觉上压掉」（OutsideDarkness>0，代价是圈外也变暗）。

4. **【部署】** XinScopeNV v1.8.0 = 18432 B 已部署到 BepInEx\plugins\（旧版备份 XinScopeNV.dll.bak_*），无 .new 残留；cfg OutsideDarkness=0 生效于下次启动。
