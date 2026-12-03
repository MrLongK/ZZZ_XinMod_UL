# -*- coding: utf-8 -*-
"""
2026-11-14 委托全量规范化（第三轮）：把「位置来源 / 地图标记 / 阶段链」统一到原版口径

审计发现（62 条委托）：
  · recon 6 条：全部是 ClosestPOIGoto 且 **没有 nav_object** ⇒ 目标自己只挂世界地图图标、罗盘/小地图无标记；
    并且多个 ClosestPOIGoto 共用同一个 POIPosition（原版数据是单键）⇒ "连续勘察"其实一直指同一个点。
  · night_watch 6 条：同一条任务塞了 3~8 个 POIStayWithin（每个都会设 QuestBounds 圈、且出圈即判任务失败）。
  · hunt_zone：仍是 ClosestPOIGoto（不筛任务 POI）。
  · convoy 6 条：FetchKeep + StayWithin 都不提供位置 ⇒ Quest.SetupPosition 必然 false ⇒ **这类委托永远不会下发**。
  · repair 6 条：只有 Craft，也不提供位置 ⇒ 同样永远不下发（由 C# 侧"无位置型任务"兜底解决）。

本脚本：
  1. recon_tN  → 单个 RandomPOIGoto(poi_tier/biome/nav_object=quest)，到达即完成
  2. night_watch_tN → 只保留一个 POIStayWithin(phase 3, radius 25)
  3. hunt_zone → ClosestPOIGoto 换成 RandomPOIGoto(poi_tier=3)
  4. convoy_tN → 最前面加 RandomPOIGoto(phase 1)，FetchKeep 顺延到 2，StayWithin 顺延到 3
  5. 同步改 subtitle / quest_hints 文案（与实际机制一致）

用法：python normalize_contract_quests_20261114.py [--apply]
"""
import io
import re
import sys

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
APPLY = "--apply" in sys.argv


def poi_tier(t):
    return min(t, 5)


def biome(t):
    return "SameBiome" if t <= 4 else "AnyBiome"


def random_goto(phase, tier):
    return (
        '\t\t\t<objective type="RandomPOIGoto">\n'
        '\t\t\t\t<property name="phase" value="%d"/>\n'
        '\t\t\t\t<property name="biome_filter_type" value="%s"/>\n'
        '\t\t\t\t<property name="biome_filter" value=""/>\n'
        '\t\t\t\t<property name="poi_tier" value="%d"/>\n'
        '\t\t\t\t<property name="nav_object" value="quest"/>\n'
        '\t\t\t</objective>\n' % (phase, biome(tier), poi_tier(tier))
    )


src = io.open(P, "r", encoding="utf-8", newline="").read()
report = []


def quest_block(qid):
    m = re.search(r'\t\t<quest id="%s">\n(?P<body>.*?)\t\t</quest>' % re.escape(qid), src, re.S)
    if not m:
        raise SystemExit("找不到 quest 块: " + qid)
    return m


def replace_body(m, body_new):
    global src
    src = src[:m.start("body")] + body_new + src[m.end("body"):]


# ── 1. recon：多点 ClosestPOIGoto → 单个 RandomPOIGoto ─────────────────────
for tier in range(1, 7):
    qid = "xin_contract_recon_t%d" % tier
    m = quest_block(qid)
    body = m.group("body")
    seq = re.compile(r'\t\t\t<objective type="ClosestPOIGoto">\n(?:\t{4}<[^\n]*\n)*\t\t\t</objective>\n')
    n = len(seq.findall(body))
    body = seq.sub("", body)
    first_obj = re.search(r'\t\t\t<objective', body) or re.search(r'\t\t\t<reward', body)
    if not first_obj:
        raise SystemExit("recon_t%d 找不到插入锚点" % tier)
    body = body[:first_obj.start()] + random_goto(1, tier) + body[first_obj.start():]
    body = re.sub(r'<property name="subtitle" value="[^"]*"/>',
                  '<property name="subtitle" value="勘察｜到一处任务点确认情况｜地点：就近任务点"/>', body, count=1)
    body = re.sub(r'<property name="quest_hints" value="[^"]*"/>',
                  '<property name="quest_hints" value="抵达任务点即完成勘察"/>', body, count=1)
    replace_body(m, body)
    report.append("recon_t%d: %d 个 ClosestPOIGoto → 1 个 RandomPOIGoto(poi_tier=%d)" % (tier, n, poi_tier(tier)))

# ── 2. night_watch：多个 POIStayWithin → 只留第一个 ───────────────────────
for tier in range(1, 7):
    qid = "xin_contract_night_watch_t%d" % tier
    m = quest_block(qid)
    body = m.group("body")
    stay = re.compile(r'\t\t\t<objective type="POIStayWithin">\n\t\t\t\t<property name="phase" value="\d+"/>\n\t\t\t\t<property name="radius" value="\d+"/>\n\t\t\t</objective>\n')
    blocks = stay.findall(body)
    n = len(blocks)
    if n > 1:
        keep = blocks[0]
        body = stay.sub("", body)
        # 插回第一个（放在 RallyPoint 之后）
        anchor = re.search(r'\t\t\t<objective type="RallyPoint">\n(?:.+\n)*?\t\t\t</objective>\n', body)
        if not anchor:
            raise SystemExit("night_watch_t%d 找不到 RallyPoint 块" % tier)
        body = body[:anchor.end()] + keep + body[anchor.end():]
    body = re.sub(r'<property name="subtitle" value="[^"]*"/>',
                  '<property name="subtitle" value="守夜｜在据点驻守并清场｜地点：据点"/>', body, count=1)
    body = re.sub(r'<property name="quest_hints" value="[^"]*"/>',
                  '<property name="quest_hints" value="按 E 激活旗子后进入据点范围驻守；离开范围任务会失败"/>', body, count=1)
    replace_body(m, body)
    report.append("night_watch_t%d: %d 个 POIStayWithin → 1 个（避免多圈叠加与出圈即失败）" % (tier, n))

# ── 3. hunt_zone：ClosestPOIGoto → RandomPOIGoto ─────────────────────────
m = quest_block("xin_contract_hunt_zone")
body = m.group("body")
body = re.compile(r'\t\t\t<objective type="ClosestPOIGoto">\n(?:\t{4}<[^\n]*\n)*\t\t\t</objective>\n').sub(random_goto(1, 3), body, count=1)
replace_body(m, body)
report.append("hunt_zone: ClosestPOIGoto → RandomPOIGoto(poi_tier=3)")

# ── 4. convoy：加位置来源，FetchKeep/StayWithin 顺延 ──────────────────────
for tier in range(1, 7):
    qid = "xin_contract_convoy_t%d" % tier
    m = quest_block(qid)
    body = m.group("body")
    first = re.search(r'\t\t\t<objective', body)
    body = body[:first.start()] + random_goto(1, tier) + body[first.start():]
    body = body.replace('<objective type="FetchKeep" id="resourceForgedIron" value="5" phase="1"/>',
                        '<objective type="FetchKeep" id="resourceForgedIron" value="5" phase="2"/>')
    body = re.sub(r'(<objective type="StayWithin">\n)\t\t\t\t<property name="phase" value="2"/>',
                  r'\1\t\t\t\t<property name="phase" value="3"/>', body, count=1)
    body = re.sub(r'<property name="subtitle" value="[^"]*"/>',
                  '<property name="subtitle" value="押运｜携带押运物资抵达终点并驻守｜地点：押运路线"/>', body, count=1)
    body = re.sub(r'<property name="quest_hints" value="[^"]*"/>',
                  '<property name="quest_hints" value="先到任务点按 E 激活旗子，再携带押运物资抵达终点驻守"/>', body, count=1)
    replace_body(m, body)
    report.append("convoy_t%d: + RandomPOIGoto@1，FetchKeep→2，StayWithin→3（原版 SetupPosition 才有位置来源）" % tier)

print("=== 改动汇总 ===")
for r in report:
    print("  " + r)
print("=== 文件长度 %d -> %d ===" % (len(io.open(P, encoding="utf-8", newline="").read()), len(src)))

if not APPLY:
    print("（dry-run，未落盘）")
    sys.exit(0)

io.open(P, "w", encoding="utf-8", newline="").write(src)
print("已落盘：%s" % P)
