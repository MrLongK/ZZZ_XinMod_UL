
## 已确认事实库追加（2026-11-09 · 夜视/圆圈覆盖方案核查与优化（v2.1.0））

1. **【核查发现的两个真问题】**
   · ScopeNvComposite 常驻 enabled ⇒ 每帧都进 OnRenderImage 并执行 Graphics.Blit(src,dst) = 每帧一次 2K 全屏拷贝（不在夜视镜/未开镜时白花）。修：只在「夜视镜开镜」时 component.enabled = NvActive，其余时刻完全不进 OnRenderImage。
   · DrawMask 在 OutsideDarkness<=0（当前配置=0）时仍然重建并绘制全屏透明遮罩贴图（0.92M 像素重建 + 1 次全屏透明绘制）。修：OutsideDarkness<=0 时跳过遮罩，仅画准星。

2. **【复核通过（无需改）】** 圈外不填色（alpha=0）；夜视仅夜视镜（NvActive = AimingGun && 持有 modGunXinThermalScope）；圈内模式把全局 ScreenEffectManager.SetScreenEffect("NightVision",0) 压掉，避免整屏夜视；非夜视镜不碰画面（identity）；三件倍镜（Skull/Torso/Thermal）同一套逻辑、半径按件 0.40/0.38/0.40；红点 LimbScope 不参与（无覆盖、无夜视）。

3. **【分段数与性能】** 圆扇形由 128 段提到 256 段：顶点 768、1 个 draw call，填充面积不变（π r² ≈ 1.04M px，2K 下约占屏 28%）⇒ 增量 <0.01 ms，可忽略。夜视 prepass（1 次全屏 blit 走游戏自带 NV 材质 + 1 张 2K 临时 RT ≈14MB）才是主要成本 ≈0.1–0.3 ms，且仅在夜视镜开镜时发生。准星约 10 个小矩形 <0.02 ms。

4. **【部署】** XinScopeNV 2.1.0 = 22016 B 已部署 BepInEx\plugins\；启动日志确认 Loading [XinScopeNV 2.1.0]、无异常；已立即关闭进程。

5. **【注意】** MaskEnabled=0 会同时关掉准星（同一开关）；NvInsideMask=0 回退为原版全屏夜视。
