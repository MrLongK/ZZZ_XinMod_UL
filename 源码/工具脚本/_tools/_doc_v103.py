# -*- coding: utf-8 -*-
"""把文档更新到 v1.0.3：版本 / dll 大小 / 日志文件名 / §五第10条收紧 / 风险节加 qa-F 已修条目。"""
import io

p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\docs\商人体验\2026-11-12_商人悬停长按自动出售.md"
s = io.open(p, encoding="utf-8", newline="").read()

subs = [
 ("# 商人悬停长按自动出售（03-008 XinTraderHoverSell）v1.0.2",
  "# 商人悬停长按自动出售（03-008 XinTraderHoverSell）v1.0.3"),

 ("（**19,968 B，v1.0.2**；历史：v1.0.0 17,920 B / v1.0.1 18,432 B）",
  "（**20,480 B，v1.0.3**；历史：v1.0.0 17,920 B / v1.0.1 18,432 B / v1.0.2 19,968 B）"),

 ("> 验证日志：`backups\\hoversell_20261112\\_verify_hoversell_v102.txt`（v1.0.1 见 `_verify_hoversell_v101.txt`，v1.0.0 见 `_verify_hoversell_2320.txt`）",
  "> 验证日志：`backups\\hoversell_20261112\\_verify_hoversell_v103.txt`（v1.0.2 / v1.0.1 / v1.0.0 分别见 `_verify_hoversell_v102.txt` / `_v101.txt` / `_2320.txt`）"),

 ("> 改动前留底：`backups\\hoversell_20261112\\`（ModInfo.xml / README.md 原件 + v1.0.0 dll `.bak_v1.0.0` + v1.0.1 dll `.bak_v1.0.1`）",
  "> 改动前留底：`backups\\hoversell_20261112\\`（ModInfo.xml / README.md 原件 + 逐版 dll：`.bak_v1.0.0` 17,920 B / `.bak_v1.0.1` 18,432 B / `.bak_v1.0.2` 19,968 B）"),

 ("10. **失败处置收窄（v1.0.1）**：只有「原版判定不可卖 / 价格为 0」（`RefreshEnabled()` 后 `Enabled == false`）才**永久拉黑该格**（同格 + 同 type + 同 count 签名）；「商人库存上限 / 经济堆叠倍数 / 背包无空位」属于可恢复原因，只设 `RetryCooldownSec = 1.5` 秒的**临时冷却**，冷却到点或换格 / 数量变化后照常重试，**绝不永久拦截**；「本轮未成交」日志另有 1.5 秒提示节流，不会刷屏；",
  "10. **失败处置收窄（v1.0.1 起，v1.0.3 再收紧）**：只有「**首拍**（按整堆原量）`RefreshEnabled()` 后 `Enabled == false`」才**永久拉黑该格**（同格 + 同 type + 同 count 签名）；「商人库存上限 / 经济堆叠倍数 / 背包无空位 / **降级拍总价为 0**」全部属于可恢复原因，只设 `RetryCooldownSec = 1.5` 秒的**临时冷却**，冷却到点或换格 / 数量变化后照常重试，**绝不永久拦截**。v1.0.3 修的正是「降级拍被误判成永久不可卖」：`RefreshEnabled` 的 `PriceTooLow` 是**按 count 算总价**（`XUiM_Trader.GetSellPrice(xui, itemValue, count, itemClass) <= 0`，:356999-357002），第 2/3 拍把 Count 换成更小的 `suggested` 后，低价可堆叠物品的总价会取整为 0 ⇒ 它只是「这个量太小」，不是不可卖；现已单独走冷却通道并打「降级拍总价为 0（量太小，不是不可卖）…已冷却 1.5 秒后重试该格」。日志另有 1.5 秒提示节流，不会刷屏；"),

 ("[XinTraderHoverSell] v1.0.2 已加载：长按 A 悬停自动出售",
  "[XinTraderHoverSell] v1.0.3 已加载：长按 A 悬停自动出售"),

 ("`[XinTraderHoverSell] v1.0.2 已加载：…[新版·悬停格接管]`",
  "`[XinTraderHoverSell] v1.0.3 已加载：…[新版·悬停格接管]`"),

 ("| 产物 | `Mods\\ZZZ_XinMod_UL\\03-008_XinTraderHoverSell.dll`（**19,968 B，v1.0.2**；v1.0.1 = 18,432 B、v1.0.0 = 17,920 B） |",
  "| 产物 | `Mods\\ZZZ_XinMod_UL\\03-008_XinTraderHoverSell.dll`（**20,480 B，v1.0.3**；v1.0.2 = 19,968 B、v1.0.1 = 18,432 B、v1.0.0 = 17,920 B） |"),
]

for a, b in subs:
    if s.count(a) != 1:
        print("MISS(%d): %s" % (s.count(a), a[:70]))
    s = s.replace(a, b)

anchor = "- ✅ **整堆被原版经济规则拒卖 → 自动降级为商人可收量，最多 3 拍内成交（v1.0.1 已修）**"
newitem = (
 "- ✅ **降级拍被误判成「永久不可卖」→ 已修（v1.0.3，qa-F）**：v1.0.2 及以前每一拍都用 `entry.Enabled` 判不可卖并置 `notSellable`，`attempts > 1` 也一样；"
 "而 `RefreshEnabled` 的 `PriceTooLow` 是**按 count 算总价**（:356999-357002），第 2/3 拍把 Count 换成更小的 `suggested` 后，低价可堆叠物品的总价会取整为 0 ⇒ 被当成永久不可卖拉黑，实际只是「这个量太小」。"
 "现已改为：`attempts == 1`（首拍按整堆原量）才允许永久拉黑；`attempts > 1 && !Enabled` 不拉黑，改走 1.5 秒冷却并打「降级拍总价为 0（量太小，不是不可卖）…已冷却 1.5 秒后重试该格」。仍属未实测项（需实机验低价可堆叠小量成交）。\n")
if s.count(anchor) != 1:
    print("MISS-ANCHOR risk: %d" % s.count(anchor))
s = s.replace(anchor, newitem + anchor)

io.open(p, "w", encoding="utf-8", newline="").write(s)
print("done")
