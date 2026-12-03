# -*- coding: utf-8 -*-
import io, os
SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"
ADD = """

## 已确认事实库追加（2026-11-08 深夜 · HSR-82(M82) 之类「自带瞄具节点」的枪：装镜头必须关 StockSights）

1. **【枪名对照】** `ulmGunKineticSniperRifleM82` = UL 的 "HSR-82" = 中文「M82"HSR-82"狙击步枪」= Barrett M82。UL 命名表里**没有** SR-82，最接近的是 `ulmGunKineticSniperRifleSRD63`。
2. **【`stockSights` tag 的意义】** UL 给 8 把枪加了 `stockSights`：AKM12 / M4 / MP5 / R90 / AT4 / Spas / SRD63 / M82。带这个 tag 的枪模**自带一套瞄具几何节点 `StockSights`**。
3. **【必须关掉它，否则两套镜重叠】** UL 的 4 件官方瞄具（`modGunReflexSight` L1526、`modGunScopeSmall` L1526/1553、`modGunScopeMedium` L1649、`modGunScopeLarge` L1722）都写了：
   `<triggered_effect trigger="onSelfHoldingItemCreated" action="SetTransformActive" active="false" parent_transform="#HeldItemRoot" transform_path="StockSights"><requirement name="HoldingItemHasTags" tags="stockSights"/></triggered_effect>`
   自研瞄具只点亮 `scope` 却没关 `StockSights` ⇒ 在 stockSights 枪上两套镜同时渲染 ⇒ 表现为「瞄具显示失败 / 绘制异常」。普通原版枪没有该 tag，所以一直没暴露。
4. **【绘制链完全不涉及 DLL】** 镜片显隐全由 `SetTransformActive`（MinEvent 动作，按 `transform_path` 从 `#HeldItemRoot` 向下 FindDeepChild）配置驱动；修法就是加一条带 `stockSights` requirement 的 triggered_effect。
5. **【`ScopeZoomScaleOffset` 用途未确认】** UL 给 M82 的瞄具 override 里有 `<property name="ScopeZoomScaleOffset" value="2"/>`，但该字符串在 `ItemActionULM_Zoom` / `MinEventActionULM_StartPipScope` 反编译源码和 UL.dll 二进制里都搜不到（UL 对字符串做了保护），**暂时按「不写」处理**，若 PIP 画面比例异常优先查它。

详见 `docs\\瞄具系统\\2026-11-08_HSR82瞄具显示修复.md`；脚本 `_tools\\fix_scope_stocksights.py`。
"""
tail = io.open(SPEC, "r", encoding="utf-8").read()[-400:]
if "HSR-82" in tail:
    print("SKIP")
else:
    with io.open(SPEC, "a", encoding="utf-8") as f:
        f.write(ADD)
    print("OK", os.path.getsize(SPEC))
