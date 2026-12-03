
## 已确认事实库追加（2026-11-09 · 零 Unity 落地：复用游戏自带 NightVision 材质 + 圆内 GL 扇形合成（v2.0.1））

1. **【路线选择（用户委托自行决定）】** 不安装 Unity、不写自定义 shader、不打包 AssetBundle，改为「只用游戏原生资产 + 引擎内置着色器」：取 Resources/ScreenEffects 下的 NightVision 材质做夜视画面，再用 GL.LoadOrtho + 128 段三角形（材质 = 内置 Unlit/Transparent）把这份画面只贴回圆内。

2. **【实现要点（ScopeNightVision.cs v2.0.1）】**
   · VanillaNvMaterial()：Resources.LoadAll<Material>("ScreenEffects/") 里找 name == "NightVision"，Instantiate 后复用（日志「已取用游戏自带 NightVision 材质（圈内合成用）」）。
   · ScopeNvComposite.OnRenderImage：nv.SetFloat("Intensity",1) → Graphics.Blit(src, tmp, nv) 得夜视版；Graphics.Blit(src, dst) 保留原画面；Graphics.SetRenderTarget(dst) 后 fanMat.mainTexture = tmp，DrawFan() 只覆盖圆内。
   · DrawFan：GL.PushMatrix/LoadOrtho；Unity 2022 已移除 GL.TRIANGLEFAN，必须用 GL.TRIANGLES 手工展开三角形（已踩坑修正）；UV 直接取屏幕归一化坐标 ⇒ 与圈内画面逐像素对齐（无翻转、无偏移）。
   · DriveNv：insideMode = NvInsideMask && VanillaNvMaterial() != null；成立时把 ScreenEffectManager.SetScreenEffect("NightVision", 0) 压掉全局全屏夜视；不成立则退回原版全屏夜视（安全降级）。

3. **【半径与倍率】ActiveRadiusPct 仍按件取（Skull 0.40 / Torso 0.38 / Thermal 0.40），扇形半径 ry=ActiveRadiusPct、rx=ry*屏幕高/屏宽（保持正圆）。

4. **【圈外透明】** cfg OutsideDarkness=0 ⇒ 外层遮罩 alpha=0，不再填色。

5. **【限制】** 圆边为 128 段多边形（1440 高、半径≈576px 时弦高误差 <1px，肉眼难辨）；夜视是屏幕近似（游戏自带 NightVision 材质本身就是屏幕后处理，不是光照级）；「圈外真模糊」仍需自定义 shader，未做。

6. **【部署】** XinScopeNV 2.0.1 = 22016 B 已部署 BepInEx\plugins\；启动日志确认 Loading [XinScopeNV 2.0.1] 与「未找到 XinScopeNV.unity3d（不再需要）⇒ 使用游戏自带 NightVision 材质做圈内合成」，无异常；已立即关闭进程。
