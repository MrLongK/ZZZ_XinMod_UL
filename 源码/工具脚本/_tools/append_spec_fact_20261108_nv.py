# -*- coding: utf-8 -*-
# 追加 2026-11-08 夜视瞄准镜事实库到 7DTD-MOD-SPEC.md
import io, os

SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"

ADD = """

## 已确认事实库追加（2026-11-08 晚 · 瞄具改名「夜视瞄准镜」+ 套用护甲夜视仪实现）

1. **【夜视的官方实现只有一条路：`ModifyScreenEffect effect_name="NightVision"`】** 原版护甲夜视仪 `modArmorNightVision`（`Data\\Config\\item_modifiers.xml` L1911-1928）就是全部答案：`onSelfItemActivate` → `intensity="1" fade="0"`、`onSelfItemDeactivate` / `onSelfEquipStop` → `intensity="0" fade="0"`，外加 `flashlight_toggle` 开关音。复用这套即可，不需要自研 shader。原版可用屏幕效果共 23 个（`Blur/Cold*/Dark/Distortion/Drunk/FadeToBlack/Greyscale/Hot*/Infected/NightVision/Radiation*/Smoke*/Storm*/Trippy`），**没有热成像项**——所以「热成像瞄具」在纯 XML 层面无法成立，只能是命名误导。
2. **【`IsEquipped` 只认护甲槽，枪配件上恒假】** 反编译 `IsEquipped.IsValid`：`itemValue.IsMod` 时遍历 `target.equipment.GetItems()` 找带该配件的护甲；`equipment` 不含手持武器 ⇒ 枪械顶部/侧挂配件套用 `requirement IsEquipped` 会导致效果**永不触发**。枪配件直接不写该 requirement，触发时机由 `onSelfItemActivate` / `onSelfItemDeactivate` 天然限定在持枪状态（既有先例：本模组 `modGunXinPiercerModule` 激光开关同样无 requirement）。
3. **【改名只改显示层，内部 ID 不动（项目惯例）】** v1.5.0/v1.5.1 配件改名均遵循「显示名改、内部 ID 不变」，因为内部 ID 是**存档键 + loot 表键 + Localization key**。本次 `modGunXinThermalScope` 保留内部名，只改 `Localization.txt` 第 6 列（英文 `Night Vision Scope`）与第 18 列（中文 `夜视瞄准镜`）以及描述，游戏内已无任何旧字样。
4. **【Localization 19 列改写的安全做法】** 不要手写逗号：用 Python 按 `line.split(",")` 改 `parts[5]`（english）与 `parts[17]`（schinese）后 `join`，保留行尾逗号；改完用 `csv.reader` 复核 `len(fields)==19`。本次两行改动前后均 19 列。
5. **【配件按 F 的键位语义】** 夜视与手电/激光共用 `onSelfItemActivate`（默认 `F`）。同一把枪同时装夜视与激光/手电时，一次按键会同时作用于它们——这是引擎「物品激活」机制，不是本件引入的冲突。

详见 `docs\\瞄具系统\\2026-11-08_瞄具黑筒修复.md` §9。
"""

with io.open(SPEC, "r", encoding="utf-8") as f:
    tail = f.read()[-400:]

if "瞄具改名「夜视瞄准镜」" in tail:
    print("SKIP: 已追加过")
else:
    with io.open(SPEC, "a", encoding="utf-8") as f:
        f.write(ADD)
    print("OK: 已追加, 文件字节数 =", os.path.getsize(SPEC))
