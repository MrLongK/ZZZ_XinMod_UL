# -*- coding: utf-8 -*-
"""把「枪口/枪管共存判定修复」的已确认事实追加到 SPEC 事实库（幂等）"""
import io, sys
sys.stdout.reconfigure(encoding="utf-8")
SPEC = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\7DTD-MOD-SPEC.md"

BLOCK = """

## 已确认事实库追加（2026-11-08 · 枪口/枪管共存判定修复：modifier_tags 才是互斥开关）

1. **【装配互斥只由 `modifier_tags` 决定，判定链已逐行实证】** `ItemModificationsFromXml.cs:35-46` 把元素属性映射成三个 FastTags：`installable_tags`→`InstallableTags`、`blocked_tags`→`DisallowedTags`、`modifier_tags`→**`ItemTags`**。装件的三道闸（`XUiM_AssembleItem.cs:118-160` AddPartToItem；UI 灰显同套逻辑见 `XUiC_ItemPartStack.cs:83-137` CanSwap、`XUiC_ItemStack.cs:1617-1651`）：
  ① `武器.ItemClass.HasAnyTags(新件.DisallowedTags)` → 拒绝；
  ② `武器.ItemClass.HasAnyTags(新件.InstallableTags)` 不成立 → 拒绝（`installable_tags` 为空 = 永远装不上，注意判断方向与直觉相反）；
  ③ 已装 `Modifications[]` 里 ItemClass 的 `ItemTags` 与新件 `ItemTags` 有交集的数量 `num >= 新件.MaxModsAllowed`（默认 1）→ 拒绝。
  ⇒ **两类配件能否共存，只看 `modifier_tags` 是否重叠**；`installable_tags` 管"能不能装到这把枪"，`blocked_tags` 管"这把枪是否禁改"。

2. **【`blocked_tags` 永远比对武器自身 Tags，写槽位 tag 是无效噪声；写武器真 tag 会误杀】** 原版武器 Tags 是复数槽位名（`barrelAttachments` / `sideAttachments` / `stock` / `bottomAttachments`）与功能 tag（`shotgun` / `pistol` / `revolver` / `noScopes` / `noSilencer` / `noMods`）。本模组曾把单数槽位 tag（`barrelAttachment`、`muzzleAttachment`、`grips`、`trigger`、`scope`、`sideAttachment`、`stocks`）写进 `blocked_tags` —— 这些**都不是武器 tag**，永远不命中（纯噪声）；而 **`magazine` 是真实武器 tag**（AK47 / 狙击 / 手枪 / SMG5 都带），写进 `blocked_tags` 直接造成 `modGunXinDoubleStackMag`、`modGunXinIntegralFeed` 在所有这些枪上**装不上**（真 bug，非统计噪声）。已清 22 件的槽位 tag，只保留 `noMods` / `noScopes` / `noSilencer` / `shotgun` / `pistol` / `revolver` / `shortRange` / `dBarrel`。

3. **【原版 4 件枪口类件与枪管件同槽 `barrelAttachment`，UL 的 `<set>` 不改元素属性】** `Data\\Config\\item_modifiers.xml`：`modGunMuzzleBrake`(:47) / `modGunSoundSuppressorSilencer`(:63) / `modGunChoke`(:963) / `modGunDuckbill`(:951) 全为 `modifier_tags="barrelAttachment"`；枪管类 `modGunBarrelExtender`(:25) / `modShotgunSawedOffBarrel`(:933) 也是同一值。UL 对这 6 件都用 `<set xpath="/item_modifiers/item_modifier[@name='X']">` 重写子内容，而 `XmlPatchMethods.SetByXPath` 的元素分支是 `xElement.ReplaceNodes(...)`，**只换子节点、保留元素属性** ⇒ 槽位归属始终是原版值。上一轮"枪管/枪口拆分"只改了自研件（4 件枪口→`muzzleAttachment`），原版枪口件仍与任何枪管件互斥 ⇒ 症状 = "装上加长枪管后装不了消音器 / 装枪口后装不了枪管"。修法：用 `<set xpath=".../item_modifier[@name='X']/@modifier_tags">muzzleAttachment</set>` 只改属性值（`SetByXPath` 的 `XAttribute` 分支），不动任何效果组。

4. **【落地数据（`Mods\\ZZZ_XinMod_UL\\Config\\item_modifiers.xml`，纯 XML）】** ① 末尾新增 4 条属性 `<set>`：`modGunMuzzleBrake` / `modGunSoundSuppressorSilencer` / `modGunChoke` / `modGunDuckbill` 的 `modifier_tags` → `muzzleAttachment`；② 22 件自研件 `blocked_tags` 清槽位 tag 噪声（含 `modGunXinIntegralSuppressor` → `noMods,noSilencer`、`modGunXinIntegralFeed` → `noMods`）；③ 不动 `installable_tags` / `MaxModsAllowed` / 效果组 / 数值 / `display_value` / 武器 `ModSlots`。终值：枪管 10 件 `barrelAttachment`、枪口 8 件（4 原版 + 4 自研）`muzzleAttachment`、`modGunXinIntegralSuppressor` 双占 `barrelAttachment,muzzleAttachment`、`modGunXinIntegralFeed` 双占 `barrelAttachment,magazine`。校验：离线模拟 `_tools\\verify_muzzle_barrel_tags.py` 全场景符合预期（枪管+枪口双向共存 ✅、同槽二进拒绝 ✅、一体式装后枪管/枪口同时拒 ✅、AK47 带 magazine tag 的弹匣件恢复可装 ✅）；启动日志 `item_modifiers.xml` 相关 `did not apply` = **0** 条。

5. **【纠正：UL 的 XmlCache 里没有 `item_modifiers.xml`】** 实测 `C:\\Users\\Administrator\\AppData\\Roaming\\7DaysToDie\\UndeadLegacy\\XmlCache\\` 共 47 个条目，含 `items.xml` / `loot.xml` / `recipes.xml` / `buffs.xml` / `qualityinfo.xml` 等，**不含 `item_modifiers.xml`**（两次完整启动后均未生成）。⇒ 改 `Config\\item_modifiers.xml` **无需清理该缓存**（此前文档里"删 XmlCache\\item_modifiers.xml"在实机上无文件可删，属无效动作，不要作为排错前提）；改 `items.xml` / `ui_display.xml` / `buffs.xml` 才必须清对应缓存。

6. **【登记：items.xml 15 条 csv 注入未命中（既有，非本次改动引入）】** 启动日志有 15 条 `XML patch for "items.xml" from mod "ZZZ_XinMod_UL" did not apply`，全部是 2026-11-08 部位弹注入用的 `<csv xpath="/items/item[@name='枪']/property[@class='Action0']/property[@name='Magazine_items']/@value[contains(., '原版弹名')]" op="add">`。原因方向：UL 的 `<set>` 重写枪械元素后 `Magazine_items` 的路径/取值与 `contains` 条件不再同时满足（UL 霰弹枪 StatsRanged 为空组是同类现象的已知案例，见坑位库）。⇒ 特化弹可能进不了这些枪的装填列表，需单独一轮核对（本次未动）。

详见 `docs\\配件系统\\2026-11-08_枪口枪管共存判定修复.md`；脚本 `_tools\\fix_muzzle_barrel_tags.py`（幂等，`--dry` 可推演）+ `_tools\\verify_muzzle_barrel_tags.py`（离线模拟三道闸）。
"""

raw = io.open(SPEC, "r", encoding="utf-8").read()
if "枪口/枪管共存判定修复" in raw:
    print("[skip] SPEC 已含本节，不重复追加")
else:
    io.open(SPEC, "a", encoding="utf-8", newline="").write(BLOCK)
    print("[ok] SPEC 追加完成，新行数 =", io.open(SPEC, encoding="utf-8").read().count("\n") + 1)
