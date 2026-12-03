# -*- coding: utf-8 -*-
# 追加 2026-11-08 瞄具黑筒事实库到 7DTD-MOD-SPEC.md
import io, os

SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"

ADD = """

## 已确认事实库追加（2026-11-08 · 自研瞄具「黑筒」根因：缺 item_property_overrides，不是模型问题）

1. **【瞄具放大与遮罩全靠配件的 item_property_overrides】** 武器 Action 里的 `ItemActionZoom` 才是游戏瞄具的真身。`OnModificationsChanged` 用 `itemValue.GetPropertyOverride("Zoom_max_out"/"Zoom_max_in"/"Zoom_overlay"/"ScopeCameraOffset")` 取值，**配件不写这四项，武器就永远用自身默认值**（默认 FOV 55 = 不放大、overlay 为空）。
2. **【「筒子是黑的」= Zoom_overlay 为空导致枪模型不被剔除】** `ItemActionZoom.OnScreenOverlay`（反编译 245~256 行）只有 `ZoomOverlay != null && AimingGun` 才执行 `playerCamera.cullingMask &= -1025` 并把持枪模型 `SetModelLayer(10)`。overlay 为空时该分支整块跳过 ⇒ 封闭镜筒（`scope_4xPrefab` / `scope_8xPrefab`）照常渲染在相机正前方 ⇒ 玩家看到筒内黑壁。**只把模型挂上去（AttachPrefabToHeldItem / SetTransformActive）而不写 overlay，就是必黑。**
3. **【UL 的瞄具是「原版 zoom + PIP 画中画」两套并存】** UL `item_modifiers.xml` 的 `modGunScopeSmall` / `modGunScopeMedium` / `modGunScopeLarge`（L1530 / L1629 / L1702）用 `<set>` 整块重写，同时含 ① 原版 `item_property_overrides name="*"` 四项；② `effect_group name="Picture in Picture Scopes"`（`requirement tags="pipScope"` + `ULM_AddPrefabToHeldItem #Mods/UndeadLegacy/Resources/Subquake_Items.ulm?PipScope` + `ULM_StartPipScope`）。要「调用游戏本身瞄具功能」必须两套都给。
4. **【UL 专有 action 已实证存在，参数名以反编译为准】** `UndeadLegacy.dll` 含 `MinEventActionULM_StartPipScope` / `MinEventActionULM_StopPipScope` / `MinEventActionULM_AddPrefabToHeldItem`；`StartPipScope` 认 `parent` / `transform` / `fov` / `zoom` / `blur` / `digital` / `zoom_in_metallic_roughness` / `zoom_out_metallic_roughness`。`pipScope` tag 由 UL 给原版每把枪追加（UL `items.xml` 数十处），**纯原版无此 tag ⇒ 加 `requirement` 隔离即可做到「UL 生效、原版不崩」。**
5. **【倍率换算基准】** 等效倍率 ≈ BaseFOV / ZoomFOV（BaseFOV 默认 55）。原版系：Small 40/40、Medium 30/20、Large 20/10、Reflex 55/55（1x）。本次自研 4 件定为：红点 55/55（1x）、3 倍镜 18/18、热像 14/14（约 3.9x）、4-8 倍 14/7（PIP zoom 分别 3,3 / 4,4 / 4,8）。
6. **【UL XmlCache 是自动哈希失效，改 XML 不用手动删缓存】** `XmlCacheManager.ComputeCompositeHash` 用各来源 `FileInfo.Length + FileInfo.LastWriteTimeUtc.Ticks` 拼串再 SHA ⇒ 改了源 XML 哈希即变，下次启动自动重建。缓存目录 `%APPDATA%\\7DaysToDie\\UndeadLegacy\\XmlCache\\`（日志行 `[Undead Legacy] Loaded item_modifiers.xml from cache`）。
7. **【陷阱：只写 AttachPrefab 等于只做视觉】** 本次 4 件原先都只有视觉分支 + passive_effect，够不上「瞄具功能」。自查一条 XPath 即可：`item_modifier` 下必须存在 `item_property_overrides[@name='*']` 且含 `Zoom_max_in`。

详见 `docs\\瞄具系统\\2026-11-08_瞄具黑筒修复.md`。
"""

with io.open(SPEC, "r", encoding="utf-8") as f:
    tail = f.read()[-400:]

if "已确认事实库追加（2026-11-08 · 自研瞄具" in tail:
    print("SKIP: 已追加过")
else:
    with io.open(SPEC, "a", encoding="utf-8") as f:
        f.write(ADD)
    print("OK: 已追加, 文件字节数 =", os.path.getsize(SPEC))
