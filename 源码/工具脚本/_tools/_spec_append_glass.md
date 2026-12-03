
## 已确认事实库追加（2026-11-09 · 倍镜圈内偏暗判定与镜片调整 / 开镜渲染参数）

1. **【原始成因（属官方设计，不是本模组引入）】** UL 的 PIP 镜另开 WeaponScopeCamera，MinEventActionULM_StartPipScope（ul_decomp.txt:60569-60581）只继承 renderingPath/depth/far/near/useOcclusionCulling/allowHDR/allowMSAA/targetDisplay + cullingMask&=-4097，并 PostProcessLayer.Init(同资源)；主相机的 clearFlags/天空盒/背景色与 7DTD 专属后处理未一一对应 ⇒ 圈内偏暗偏平。官方 4 件镜同样如此。

2. **【模糊与分辨率无关】** 非 digital 分支把 RT 设为 pixelHeight*pixelHeight（:60638-60642，2K=1440^2），屏幕圆圈直径约 430 px ⇒ 分辨率不是瓶颈；模糊来自「放大露贴图低分辨率」+ 镜片玻璃层。

3. **【镜片调整（已落地）】** zoom_in_metallic_roughness 0,1 → 0,0.25（3 件带 PIP 的瞄具 Skull/Torso/Thermal），削弱满倍近镜面反光压暗；zoom_out_metallic_roughness 不变；红点无 PIP 组不受影响。生成器登记为 DELTAS.glass_in，--check 漂移 0。

4. **【开镜「整屏变灰变暗」的真正机制（2026-11-09 追查）】** NightVision 屏幕效果本身是一个**全屏 blit 材质**：ScreenEffect : PostProcessEffectSubRenderer，Render() 里 Material.SetFloat("Intensity", ...) + context.command.Blit(source, destination, Material)（:514466-514486），由 ScreenEffectsProxy 通过 PostEffectLayer 加入渲染链（:514760-514785）；ScreenEffects 这个 MonoBehaviour 是挂在**某一台相机**上的（cameraRef = GetComponent<Camera>()，:514521-514526）。因此：NV 材质只作用于「装了 ScreenEffects 的那台相机」（通常是主相机），而 nightVisionBrightness 的 ambient 抬升是全局（:319208/:319212/:318992）。⇒ 旧配置（瞄具挂 ModifyScreenEffect NightVision）开镜会让主相机整屏被 NV 材质覆盖（灰+暗+暗角），而 PIP 圈内只有 ambient 变化。

5. **【待确认：镜片内「显示不全 / 能穿墙」的候选原因】** ① cullingMask 未从主相机继承（代码只做 cullingMask&=-4097，:60580）；② ScopeCamera 的 near/far/clearFlags/背景色与主相机不一致；③ RT 为正方形而相机 aspect 沿用屏幕比例（:60638-60642）；④ 7DTD 分块网格的可见性是否按主相机单独计算（未在本仓库反编译文本中找到判定，标待确认）。以上均需实测（哪把枪/哪件镜、缺的是近处墙还是远景、穿透方向）才能定论。

详见 其他文件\\历史文档\\docs/瞄具系统/2026-11-09_倍镜圈内偏暗判定与镜片调整.md。
