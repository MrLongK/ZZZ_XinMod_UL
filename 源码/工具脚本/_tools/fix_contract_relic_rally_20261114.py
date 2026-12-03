# -*- coding: utf-8 -*-
"""
2026-11-14 修复 B：寻遗（藏宝）委托补回原版的「动态生成旗子」环节

原版 `tier1_buried_supplies`（Data\Config\quests.xml）的三段：
  phase1 RandomGotoNPC（给出 Location）
  phase2 RallyPoint  start_mode="Create"  rally_marker_type="questRallyMarkerBuriedSupplies"
  phase3 StayWithin + TreasureChest（use_nearby） + FetchFromTreasure

我方 `xin_contract_relic_*` 只有 TreasureChest + FetchFromTreasure，缺旗子那一环
⇒ 到点直接进藏宝（地图上 treasure 圈先出），没有可点的旗子。

本脚本做两件事（纯 XML）：
  1. 每条 relic 最前面插入一个 `RallyPoint`（start_mode=Create，phase 1）
  2. 原有的 TreasureChest / FetchFromTreasure 的 phase 各 +1（让旗子先于挖宝）

旗子位置由 C# 侧的极小补丁提供（见 docs 报告 §自研论证）：
原版 `ObjectiveTreasureChest.FinalizePoint`（AC 258897-258940）只写 TreasurePoint，
而 `ObjectiveRallyPoint` 的 Create 分支只认 `PositionDataTypes.Location`（AC 256842）。

用法：
  python fix_contract_relic_rally_20261114.py            # dry-run
  python fix_contract_relic_rally_20261114.py --apply    # 落盘
"""
import io
import re
import sys

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
APPLY = "--apply" in sys.argv

src = io.open(P, "r", encoding="utf-8", newline="").read()

qpat = re.compile(
    r'(\t\t<quest id="xin_contract_relic_t(?P<tier>\d)">\n)'
    r'(?P<body>.*?)(?P<tail>\t\t</quest>)',
    re.S,
)

RALLY = (
    '\t\t\t<objective type="RallyPoint">\n'
    '\t\t\t\t<property name="start_mode" value="Create"/>\n'
    '\t\t\t\t<property name="phase" value="1"/>\n'
    '\t\t\t\t<property name="nav_object" value="rally"/>\n'
    '\t\t\t\t<property name="rally_marker_type" value="questRallyMarkerBuriedSupplies"/>\n'
    '\t\t\t</objective>\n'
)

report = []
changed = 0


def bump_phase(body):
    """TreasureChest / FetchFromTreasure 各自块内的 phase 值 +1"""
    out = []
    lines = body.split("\n")
    pending = False
    for ln in lines:
        if ln.strip().startswith('<objective type="TreasureChest"') or \
           ln.strip().startswith('<objective type="FetchFromTreasure"'):
            pending = True
            out.append(ln)
            continue
        if pending:
            m = re.match(r'(\s*)(<property name="phase" value=")(\d+)("/>)', ln)
            if m:
                out.append('%s%s%d%s' % (m.group(1), m.group(2), int(m.group(3)) + 1, m.group(4)))
                pending = False
                continue
        out.append(ln)
    return "\n".join(out)


def repl(m):
    global changed
    tier = m.group("tier")
    body = m.group("body")
    orig = body

    # 1) 插入旗子（放在该 quest 的第一个 objective 之前）
    first = re.search(r'\t\t\t<objective[^\n]*\n', body)
    if not first:
        raise SystemExit("relic_t%s 找不到第一个 objective" % tier)
    body = body[:first.start()] + RALLY + body[first.start():]
    report.append("relic_t%s: + RallyPoint(start_mode=Create, rally_marker_type=%s) @phase1"
                  % (tier, "questRallyMarkerBuriedSupplies"))

    # 2) 挖宝目标 phase +1
    n0 = body
    body = bump_phase(body)
    if body != n0:
        report.append("relic_t%s: TreasureChest / FetchFromTreasure 的 phase 全部 +1" % tier)

    if body != orig:
        changed += 1
    return m.group(1) + body + m.group("tail")


new = qpat.sub(repl, src)

print("=== 将改动 %d 条寻遗委托 ===" % changed)
for r in report:
    print("  " + r)
print("=== 文件长度 %d -> %d ===" % (len(src), len(new)))

if not APPLY:
    print("（dry-run，未落盘；加 --apply 生效）")
    sys.exit(0)

io.open(P, "w", encoding="utf-8", newline="").write(new)
print("已落盘：%s" % P)
