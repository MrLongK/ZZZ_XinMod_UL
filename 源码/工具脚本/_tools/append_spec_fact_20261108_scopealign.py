# -*- coding: utf-8 -*-
import io, os
SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"
ADD = """

## 已确认事实库追加（2026-11-08 深夜 · 瞄具镜座对齐：ScopeCameraRotation + 逐枪 ScopeCameraOffset 两样都不能缺）

1. **【UL 会用 `ScopeCameraRotation` 旋转整把枪】** `ItemActionULM_Zoom` L160-162 读该属性（`GetPropertyOverride`），L607-619 `ApplyZoomRotation` 执行 `holdingItemTransform.localRotation = Quaternion.Euler(x,y,z)`，日志失败时打 `ApplyZoomRotation ScopeCameraRotation is NULL`。UL 官方 4 件瞄具的 `item_property_overrides name="*"` **全部**写了 `ScopeCameraRotation="0,0,0"`；枪身自身若有非零值（如 M82 `items.xml:8971` = `1.99,0,0`）就会让镜片/相机轴线错位。⇒ 自研瞄具必须补 `0,0,0`。
2. **【开镜相机位置由 `ScopeCameraOffset` 决定，必须逐枪给】** `OnHoldingUpdate` 里 `vp_FPWeapon.AimingPositionOffset = ScopeCameraOffset`（`HasScope` 为真时）。UL 官方镜给几乎每把枪都写了专属值（缓存实测：ScopeSmall **350** 条、ScopeMedium **38**、ScopeLarge **38**、ReflexSight **69**）。M82 枪身默认 `0,-.0142,-.1`（前移 10cm）vs UL 官方 8x 镜给的 `0,-0.01855,-.016`（1.6cm），**差 8.4cm** ⇒ 相机钻进镜筒内壁，画面被巨大镜体占满。⇒ 自研瞄具必须按槽位照抄官方逐枪 offset。
3. **【最高效的数据源 = UL 的 XmlCache】** `%APPDATA%\\7DaysToDie\\UndeadLegacy\\XmlCache\\item_modifiers.xml` 是原版 + UL `<set>` + UL `insertAfter` 合并后的**运行时真实生效值**。想照抄"官方最终配置"直接读缓存，比在 Config 里手工合并 set/insertAfter 可靠得多。注意缓存有时间戳，读之前确认它比源文件新（否则是旧配置）。
4. **【镜像修复要走全矩阵核查】** 单点修枪会漏。`_tools\\audit_scope_matrix.py` 的做法：枪集合 = 原版 `items.xml` + UL `items.xml` 里所有带 `smallTopAttachments`/`mediumTopAttachments`/`largeTopAttachments` 的枪（实测 20 把），逐件瞄具算 `installable_tags` 命中 + `blocked_tags` 排除 + 是否在 override 表里，输出「可装/有专属/缺口」三列。本次修完自研 4 件缺口全 0；原版镜自身仍有 4/2 个缺口（管式霰弹、管理员枪），属既有、不越界改。
5. **【`ScopeZoomScaleOffset` 仍属未确认】** UL 给 M82 的 8x 镜 override 有它（值 2），但 `ItemActionULM_Zoom` / `MinEventActionULM_StartPipScope` / `MinEventActionULM_InitPipCamera` 反编译源码均无引用，`UL.dll` 二进制按 UTF-16 搜也搜不到（UL 对字符串做了保护）。按"照抄官方"保留，但若 PIP 比例仍异常，它是下一个排查点。
6. **【`scope` 节点是否存在决定镜模型能否显形】** `SetTransformActive(transform_path="scope")` 找不到节点时静默失败；M82 有 `stockSights` + `attachmentsIncluded`，若它没有名为 `scope` 的子节点，自研镜模型就不会出现，此时应改用 `ULM_AddPrefabToHeldItem` 显式挂载（照 UL 对 pipScope 枪的写法）。此点需解包 `Subquake_Items.ulm` 才能证实。

详见 `docs\\瞄具系统\\2026-11-08_瞄具镜座对齐修复.md`；脚本 `_tools\\fix_scope_offsets.py`（照抄官方 override）、`_tools\\audit_scope_matrix.py`（全矩阵核查）。
"""
tail = io.open(SPEC, "r", encoding="utf-8").read()[-400:]
if "瞄具镜座对齐" in tail:
    print("SKIP")
else:
    with io.open(SPEC, "a", encoding="utf-8") as f:
        f.write(ADD)
    print("OK", os.path.getsize(SPEC))
