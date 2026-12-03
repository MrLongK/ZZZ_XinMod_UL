import io
P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"

rows = {}

def add(key, en, zh, tw):
    rows[key] = ",".join([key, "buffs", "Buff", "", "", en] + [""] * 11 + [zh, tw])

add("xin_event_airdrop_desc",
    "Intro: a native air-drop plane delivers one encrypted supply crate. Trigger: this event drawn for the day (silent on blood-moon day and the day after). Where: 150-300 m around you; toast gives the bearing and the crate is marked on map and compass. Goal: empty the crate before the day ends (next 00:00) to end early. Reward: cfg [airdrop] Loot list.",
    "【简介】原版飞机空投一箱加密补给，落地可搜刮｜【触发】当天抽中「加密空投」（血月当天与次日静默）｜【地点】你周围 150~300 米的空地，落点确定后 toast 给方位、箱子在大地图与罗盘有标记｜【达成】当天结束（次日 00:00）前取空箱子即提前结束｜【收益】箱内按 cfg [airdrop] Loot 清单",
    "【簡介】原版飛機空投一箱加密補給，落地可搜刮｜【觸發】當天抽中「加密空投」（血月當天與次日靜默）｜【地點】你周圍 150~300 米的空地，落點確定後 toast 給方位、箱子在大地圖與羅盤有標記｜【達成】當天結束（次日 00:00）前取空箱子即提前結束｜【收益】箱內按 cfg [airdrop] Loot 清單")

add("xin_event_horde_desc",
    "Intro: the native wandering-horde system sends a group of zombies past you. Trigger: this event drawn for the day. Where: 50-150 m along their march route and they do not aim at you. Goal: ends at day end (next 00:00). Reward: no direct reward and kill loot is yours.",
    "【简介】原版游荡尸群系统刷出一群丧尸沿路经过｜【触发】当天抽中「游荡尸群」｜【地点】你周围 50~150 米的野外行军路线（不主动瞄准你）｜【达成】当天结束（次日 00:00）自动收尾，也可自行清完｜【收益】无直接奖励，击杀掉落归你",
    "【簡介】原版遊蕩屍群系統刷出一群喪屍沿路經過｜【觸發】當天抽中「遊蕩屍群」｜【地點】你周圍 50~150 米的野外行軍路線（不主動瞄準你）｜【達成】當天結束（次日 00:00）自動收尾，也可自行清完｜【收益】無直接獎勵，擊殺掉落歸你")

add("xin_event_bounty_desc",
    "Intro: a frenzied elite (HP x5 and faster and harder) named Bounty roams nearby. Trigger: this event drawn for the day. Where: 80-150 m away; coarse bearing and terrain are in the notice below plus a red skull on map compass and screen. Goal: kill it before the day ends (next 00:00); timeout means it dissipates with no reward. Reward: cfg [bounty] Reward dropped at the corpse.",
    "【简介】在你附近生成一只强化精英（血量×5、更快更痛），名字前缀「赏金·」｜【触发】当天抽中「狂暴精英」｜【地点】你 80~150 米外的随机空地，粗略方位与地貌见「本次地点」，红色骷髅已在地图、罗盘与画面内标出｜【达成】当天结束（次日 00:00）前击杀，超时精英消散不给奖｜【收益】击杀后按 cfg [bounty] Reward 在尸体处掉落",
    "【簡介】在你附近生成一隻強化精英（血量×5、更快更痛），名字前綴「賞金·」｜【觸發】當天抽中「狂暴精英」｜【地點】你 80~150 米外的隨機空地，粗略方位與地貌見「本次地點」，紅色骷髏已在地圖、羅盤與畫面內標出｜【達成】當天結束（次日 00:00）前擊殺，超時精英消散不給獎｜【收益】擊殺後按 cfg [bounty] Reward 在屍體處掉落")

add("xin_event_hunting_desc",
    "Intro: animal spawn rate raised (default 3x). Trigger: this event drawn for the day. Where: 50-150 m woods water and grass around you. Goal: ends at day end (next 00:00) with no objective. Reward: no direct reward since the hunt itself is the reward.",
    "【简介】附近野生动物刷新量提升（默认 ×3）｜【触发】当天抽中「狩猎季」｜【地点】你周围 50~150 米的林地、水边与草地｜【达成】当天结束（次日 00:00）自动恢复，无需完成目标｜【收益】无直接奖励，猎获物即收益",
    "【簡介】附近野生動物刷新量提升（預設 ×3）｜【觸發】當天抽中「狩獵季」｜【地點】你周圍 50~150 米的林地、水邊與草地｜【達成】當天結束（次日 00:00）自動恢復，無需完成目標｜【收益】無直接獎勵，獵獲物即收益")

add("xin_event_lucky_desc",
    "Intro: one of three lucky effects is rolled at random (+50% XP or -50% stamina use or +25% tool and melee damage). Trigger: this event drawn for the day. Where: no location since it is a state buff. Goal: ends after 720 real seconds (12 real minutes). Reward: the rolled buff effect with its own HUD icon and timer.",
    "【简介】随机获得三种好运之一（经验+50% / 耐力消耗-50% / 工具近战伤害+25%）｜【触发】当天抽中「幸运增益」｜【地点】不涉及地点，状态增益全程生效｜【达成】720 现实秒（12 现实分钟）后自动结束｜【收益】对应 buff 效果，HUD 有独立图标与倒计时",
    "【簡介】隨機獲得三種好運之一（經驗+50% / 耐力消耗-50% / 工具近戰傷害+25%）｜【觸發】當天抽中「幸運增益」｜【地點】不涉及地點，狀態增益全程生效｜【達成】720 現實秒（12 現實分鐘）後自動結束｜【收益】對應 buff 效果，HUD 有獨立圖標與倒計時")

add("xin_event_fog_desc",
    "Intro: fog density maxed for the night and atmosphere only. Trigger: this event drawn for the day (disabled by default). Where: whole map at night with no travel needed. Goal: restores next day with no objective. Reward: no numeric benefit.",
    "【简介】当夜雾浓度拉满，纯氛围事件｜【触发】当天抽中「浓雾之夜」（默认 Enabled=false 暂缓）｜【地点】全地图夜间生效，无需前往｜【达成】次日自动恢复，无需完成目标｜【收益】无数值收益",
    "【簡介】當夜霧濃度拉滿，純氛圍事件｜【觸發】當天抽中「濃霧之夜」（預設 Enabled=false 暫緩）｜【地點】全地圖夜間生效，無需前往｜【達成】次日自動恢復，無需完成目標｜【收益】無數值收益")

add("xin_event_sale_desc",
    "Intro: all traders lower buy prices (default x0.85) while sell prices stay. Trigger: this event drawn for the day. Where: any trader applies automatically with no travel needed. Goal: restores at day end (next 00:00). Reward: buying discount tunable via cfg SaleMultiplier.",
    "【简介】当天所有商人买入价下调（默认 ×0.85），卖出价不变｜【触发】当天抽中「商人特卖日」｜【地点】任意商人处交易时自动生效，无需前往｜【达成】当天结束（次日 00:00）自动恢复原价｜【收益】买入折扣（cfg SaleMultiplier 可调）",
    "【簡介】當天所有商人買入價下調（預設 ×0.85），賣出價不變｜【觸發】當天抽中「商人特賣日」｜【地點】任意商人處交易時自動生效，無需前往｜【達成】當天結束（次日 00:00）自動恢復原價｜【收益】買入折扣（cfg SaleMultiplier 可調）")

add("xin_event_treasure_desc",
    "Intro: one treasure chest is buried nearby with a visible ground mark. Trigger: this event drawn for the day. Where: 100-300 m away; coarse bearing is in the notice and look for the ground mark. Goal: empty it before the day ends (next 00:00) otherwise it is recycled. Reward: cfg [treasure] Loot list.",
    "【简介】在你附近埋下一箱宝藏，地面有可辨认标记｜【触发】当天抽中「埋藏宝藏」｜【地点】你 100~300 米外的地点，粗略方位见「本次地点」，留意地面标记｜【达成】当天结束（次日 00:00）前取空箱子即提前结束，超时回收｜【收益】箱内按 cfg [treasure] Loot 清单",
    "【簡介】在你附近埋下一箱寶藏，地面有可辨認標記｜【觸發】當天抽中「埋藏寶藏」｜【地點】你 100~300 米外的地點，粗略方位見「本次地點」，留意地面標記｜【達成】當天結束（次日 00:00）前取空箱子即提前結束，超時回收｜【收益】箱內按 cfg [treasure] Loot 清單")

add("xin_event_raid_desc",
    "Intro: from 22:00 two to three waves totalling 15-30 zombies attack your base until dawn. Trigger: this event drawn for the day. Where: 50-150 m outside your land claim and they path toward the base. Goal: ends at 04:00 dawn. Reward: no direct reward and kill loot is yours.",
    "【简介】当晚 22:00 起基地外围分 2~3 波共 15~30 只丧尸进攻，天亮停｜【触发】当天抽中「夜袭警报」｜【地点】你当前据点（领地石）外围 50~150 米，会朝基地方向寻路｜【达成】次日 04:00 天亮自动结束｜【收益】无直接奖励，击杀掉落归你",
    "【簡介】當晚 22:00 起基地外圍分 2~3 波共 15~30 隻喪屍進攻，天亮停｜【觸發】當天抽中「夜襲警報」｜【地點】你當前據點（領地石）外圍 50~150 米，會朝基地方向尋路｜【達成】次日 04:00 天亮自動結束｜【收益】無直接獎勵，擊殺掉落歸你")

add("xin_event_vehicle_desc",
    "Intro: a lootable and salvageable abandoned vehicle spawns with about 15% HP. Trigger: this event drawn for the day. Where: 80-200 m away on asphalt or gravel roads and the coarse bearing is in the notice. Goal: recycled at day end (next 00:00) and on spawn failure only one scrap fallback. Reward: vehicle loot or salvaged mechanical parts.",
    "【简介】在你附近的道路旁生成一辆可搜刮/可拆解的废弃车辆（血量约 15%）｜【触发】当天抽中「废弃车辆」｜【地点】你 80~200 米外的沥青/碎石路段，粗略方位见「本次地点」｜【达成】当天结束（次日 00:00）自动回收；生成失败只兜底一次残骸物资｜【收益】可搜刮物资或拆解出机械零件",
    "【簡介】在你附近的道路旁生成一輛可搜刮/可拆解的廢棄車輛（血量約 15%）｜【觸發】當天抽中「廢棄車輛」｜【地點】你 80~200 米外的瀝青/碎石路段，粗略方位見「本次地點」｜【達成】當天結束（次日 00:00）自動回收；生成失敗只兜底一次殘骸物資｜【收益】可搜刮物資或拆解出機械零件")

add("xin_event_contract_desc",
    "Intro: five commission types rotate all day - Sweep (kills) / Travel / Home / Hold / No-Damage. Trigger: this event drawn for the day and it starts 06:00-09:00. Where: centred on your start point - Sweep about 100 m and Hold 50 m while Travel and Home use it as reference. Goal: each finished commission pays and issues the next until day end or TaskMax reached. Reward: cfg [contract_day] Reward per commission with the count scaling.",
    "【简介】一整天连续下发五类委托：净街（击杀）／远行／归家／驻守／不死｜【触发】当天抽中「委托日」（06:00-09:00 开始）｜【地点】以委托开始时的出发点为圆心：净街约一百米内、驻守五十米内、远行与归家以此为基准｜【达成】每完成一条立刻发奖励并下发下一条，直到当天结束或 TaskMax 件达标｜【收益】每件按 cfg [contract_day] Reward 掉落，数量随完成条数放大",
    "【簡介】一整天連續下發五類委託：淨街（擊殺）／遠行／歸家／駐守／不死｜【觸發】當天抽中「委託日」（06:00-09:00 開始）｜【地點】以委託開始時的出發點為圓心：淨街約一百米內、駐守五十米內、遠行與歸家以此為基準｜【達成】每完成一條立刻發獎勵並下發下一條，直到當天結束或 TaskMax 件達標｜【收益】每件按 cfg [contract_day] Reward 掉落，數量隨完成條數放大")

raw = io.open(P, "rb").read().decode("utf-8")
lines = raw.split("\r\n")
keymap = {ln.split(",")[0]: i for i, ln in enumerate(lines)}
replaced, appended, bad = [], [], []
for k, row in rows.items():
    if len(row.split(",")) != 19:
        bad.append((k, len(row.split(","))))
    if k in keymap:
        lines[keymap[k]] = row
        replaced.append(k)
    else:
        lines.append(row)
        appended.append(k)
io.open(P, "wb").write(("\r\n".join(lines)).encode("utf-8"))
print("replaced:", len(replaced), replaced)
print("appended:", len(appended), appended)
print("bad_cols:", bad)
