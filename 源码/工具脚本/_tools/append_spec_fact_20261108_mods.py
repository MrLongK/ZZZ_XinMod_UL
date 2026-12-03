# -*- coding: utf-8 -*-
# 追加 2026-11-08 配件改造事实库到 7DTD-MOD-SPEC.md
import io, os

SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"

ADD = """

## 已确认事实库追加（2026-11-08 晚 · 枪管/枪口拆分 + 弹匣容量置首 + 配件等级）

1. **【配件互斥只看 `modifier_tags`，`blocked_tags` 查的是武器自身 Tags】** 反编译 `ItemClassModifier.GetModsForItem`（`ICM.cs:36`）：候选 = `!m.HasAnyTags(installedModTypes) && m.InstallableTags.Test_AnySet(weaponTags) && !m.DisallowedTags.Test_AnySet(weaponTags)`。其中 `installedModTypes` = 已装配件的 modifier_tags 并集。⇒ 想让两类配件共存（枪管 vs 枪口）**只需让两边 `modifier_tags` 不同**，`installable_tags` 可以继续复用武器现有槽位 tag（不必给武器新增 tag、不动存档）。`blocked_tags`（DisallowedTags）永远是对**武器 Tags**的检查（`noMods`/`noScopes` 这类），与已装配件无关。
2. **【mod 槽数量 = `ModSlots` 被动值，与 tag 数量无关】** `ItemValue.cs:351`：`Modifications = new ItemValue[ModSlots 被动值]`（按品质分档取值）；原版 `value="1,1,1,2,2,3" tier="1,2,3,4,5,6"`，UL 改写为 1–90 五档。⇒ 「同一把枪同时装两个配件」的前提是这把枪在该品质档有 ≥2 槽；实测 AK47/猎枪品质 1 就有 2 槽、狙击枪 4 槽，所以拆分枪管/枪口不会因槽位不足而失效。
3. **【配件也能有品质：去 `tiered="false"` 即可】** `ItemValue.cs:335-344`：`if (itemClass.HasQuality) Quality = RandomRange(minQuality, maxQuality+1); if (itemClass is ItemClassModifier) return;` ⇒ 配件（ItemClassModifier）**先 roll 品质再返回**，`HasQuality` = `Effects.IsOwnerTiered()`（SPEC 5.4）。所以配件等级功能 = 去掉数值组的 `tiered="false"` + `passive_effect value="低,高" tier="1,6"`，与 UL 的配件等级写法（`<effect_group>` + `value="-.06,-.1" tier="1,90"`）同源，非新机制。
4. **【UL 的品质刻度是 1–90，原版是 1–6】** UL 的 `ModSlots` 与配件被动效果统一用 `tier="1,20/21,40/…/81,90"`；因此模组里写 `tier="1,6"` 时：原版按 1–6 正常插值，UL 下品质 7 以上 clamp 到上限（满值）。若改写成 `"1,90"`，纯原版（品质仅 1–6）只拿到区间前段的弱值，破坏原版平衡 ⇒ **两环境兼容优先选 `tier="1,6"`**。
5. **【tier 化必须排除两类项】** ① `triggered_effect` 所在组（视觉挂载 / PIP / 夜视 / buff 触发）继续 `tiered="false"`，否则触发条件会随品质变化；② `operation="base_set"` 的数值（如 `RoundsPerMinute 750`、`BurstRoundCount 2`）不插值，否则扳机语义被破坏。
6. **【弹匣容量置首的兼容写法】** `MagazineSize` 支持 `base_add` 与 `perc_add` 两种口径，都可写范围值（如 `base_add 14,20`、`perc_add 0.14,0.2`）。重排时应把该 passive_effect 移到**第一个数值组的首位**（不是仅组内首位），否则满足不了「第一个效果」的语义。
7. **【装弹速度现成通道】** 统一用 `passive_effect ReloadSpeedMultiplier`（perc_add，正=更快），不需要新机制。本次自查：正向 4 件（`FlaredMagWell` +0.25 下挂、`DoubleStackMag` +0.2、`IntegralFeed` +0.2、`QuickDrawKit` +0.15），代价型 4 件（`ShotgunDrum` −0.33、`BeltFeeder` −0.3、`StormMagazine` −0.2、`AmmoSaver` −0.1）；`IntegralSuppressor`（一体式消音枪管）原本**没有** reload 效果。

详见 `docs\\配件系统\\2026-11-08_配件套装改造.md`；脚本 `_tools\\apply_mod_redesign.py`（`--dry` 可推演）+ `_tools\\verify_mod_redesign.py`（离线模拟装配逻辑）。
"""

with io.open(SPEC, "r", encoding="utf-8") as f:
    tail = f.read()[-400:]

if "枪管/枪口拆分 + 弹匣容量置首 + 配件等级" in tail:
    print("SKIP: 已追加过")
else:
    with io.open(SPEC, "a", encoding="utf-8") as f:
        f.write(ADD)
    print("OK, bytes =", os.path.getsize(SPEC))
