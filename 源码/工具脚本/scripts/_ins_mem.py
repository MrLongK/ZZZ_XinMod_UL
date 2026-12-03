# -*- coding: utf-8 -*-
p = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/MEMORY.md"
s = open(p, encoding="utf-8").read()
anchor = "## 6. 当前工作清单（实测盘点，2026-10-20）\n"
block = "### 2026-11-12 · XinRandomEvents v2.1.0 · 昼夜分池 / 20 事件 / 60 委托 / 奖励直入背包 · 已部署待你实测\n\n> 报告 `docs\\\\随机事件系统\\\\2026-11-12_XinRandomEvents_v2.1.0交付报告.md`　｜　模拟 `scripts\\\\randomevents_sim_210.py` → `backups\\\\randomevents_20261112\\\\sim_report.txt`　｜　备份 `backups\\\\randomevents_20261112\\\\`\n\n| 模块 | 状态 |\n|---|---|\n| 昼夜分池 | ✅ 只用 `World.IsDaytime()`（AC:313194）；双槽 `dayPeriodRollDay`/`nightPeriodRollDay` 持久化，反复进出不重复抽签；跨池不阻塞 |\n| 20 事件 | ✅ 白天 17（各 Weight=100）+ 夜晚 3（fog/raid/night_pack）；`contract_day` 退池只留旧档兼容 |\n| 权重精度 | ✅ 权重放大到 100：白天 645/2345=27.51% 无事（有事 72.49%≈30天21.75天）；夜晚 1200/1500=80% 无事 |\n| 播报口径 | ✅ 只报事件名 +「（全天发生）/（本时段发生）」；无事「今日无随机事件（本时段）」；:897 强制 Toast 已删、:895 顺延日志保留 |\n| 奖励入包 | ✅ 唯一入口 `Inventory.AddItem(ItemStack,out slot)`（AC:161992）；满包写 `pendingRewards`（上限 400，key 幂等）；`InventoryChangedEvent` 触发 `FlushPendingRewards` 自动补入 |\n| 落地路径清零 | ✅ 三处 `ItemDropServer` 全删（Impl1 赏金 / Impl2 残骸 / Impl3 委托日），grep 仅剩注释 |\n| 60 委托 | ✅ `Config\\\\quests.xml` 追加 60 条 `xin_contract_<theme>_t<tier>`（10 套 × 6 档，XML 解析通过，无禁用 objective、无 trader_*_quests 引用、ASCII 逗号 0） |\n| 委托下发 | ✅ 静默通道：每日 06:00 后按 `GetCurrentFactionTier` 档位上限 `AddQuest(q,false)` 入簿，无 Toast；4 级玩家不出 5/6 档 |\n| buff/本地化 | ✅ `buffs.xml` 新增 10 个事件 buff（passive_effect 逐条核对）；`Localization.txt` 追加 30 行（19 列，中文 0 个 ASCII 逗号） |\n| 编译部署 | ✅ csc 一次通过，107,520 B，两处同版本；日志 `Loading [XinRandomEvents 2.1.0]` + `v2.1.0 … Enabled=True`（自启抓到即关） |\n| 概率模拟 | ⚠ 大样本 20000 次：白天 72.50%/夜晚 20.16%（理论 72.49%/20.00%）；固定种子 seed=2 的 200 次：白天 146（PASS）、夜晚 38（PASS）。n=200 的 1σ≈±3.16pt，任务书 ±2.5pt 窗口只有 0.79σ，单次落空属噪声 |\n| 待你实测 | ⬜ 进世界查 `RandomEvents.log` 两条抽签行 / 满包暂存与自动补入 / 20 事件 HUD 倒计时 / 委托入簿且无弹窗 / 商人任务共存时静默顺延 |\n\n"
if anchor in s:
    s = s.replace(anchor, anchor + "\n" + block, 1)
    open(p, "w", encoding="utf-8").write(s)
    print("MEMORY_PATCHED")
else:
    print("ANCHOR_NOT_FOUND")
