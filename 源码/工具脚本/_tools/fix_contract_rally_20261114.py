# -*- coding: utf-8 -*-
"""
2026-11-14 随机委托「旗子先出 / 拿货即结算」修复（纯 XML，对齐原版 tier1_fetch 结构）

修三件事：
  A. 36 条 POI 类委托（sample/drive/night_watch/defuse/purify/escort × t1..t6）
     phase 1 的 ClosestPOIGoto → 原版 RandomPOIGoto + poi_tier + biome_filter
     依据：Original Data\\Config\\quests.xml 的 tier1_fetch（738-762 行）用 RandomPOIGoto，
           它走 GetRandomPOINearWorldPos（要求 bSleeperVolumes + GetQuestTag + DifficultyTier 匹配），
           只选"任务 POI"；ClosestPOIGoto 走 GetClosestPOIToWorldPos，会落到非任务 POI，
           那种 POI 里没有 IndexName="Rally" 的 questRallyMarker，ObjectiveRallyPoint 就
           按原版退化逻辑 positionSet=POIPosition、不放旗子（AC 256788-256838）。
  B. sample（取货）6 条：item_count / xin_sample_count 回落到原版口径 1
     依据：ObjectiveFetchFromContainer.Current_ContainerOpened 只 AddItem(ItemStack(expectedItem, 1))，
           Refresh 判定 currentCount != 0（AC 254677-254683 / 254695-254714）。
  C. escort 6 条：`Goto id="trader" phase="1"` → phase="3"
     依据：phase 1 同时放 ClosestPOIGoto 与 Goto trader，两个都要完成才推进（AC 260785-260814），
           玩家不可能同时到 POI 与商人 → 整条委托卡在 phase 1。

用法：
  python fix_contract_rally_20261114.py            # dry-run，打印将发生的改动
  python fix_contract_rally_20261114.py --apply    # 真正落盘（先自行跑 backup_before_change.py）
"""
import io
import re
import sys

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
APPLY = "--apply" in sys.argv

TARGET = {"sample", "drive", "night_watch", "defuse", "purify", "escort"}


def poi_tier(t):
    # 本机 Data\Prefabs\POIs 难度分布 0=577 1=156 2=126 3=102 4=56 5=24，难度 6 一个都没有
    # 原版 tier6_clear_infested 同样把 poi_tier 压到 5
    return min(t, 5)


def biome(t):
    # 原版 tier1..tier4_fetch = SameBiome；tier5/tier6_fetch = AnyBiome
    return "SameBiome" if t <= 4 else "AnyBiome"


src = io.open(P, "r", encoding="utf-8", newline="").read()

qpat = re.compile(
    r'(\t\t<quest id="xin_contract_(?P<theme>[a-z_]+)_t(?P<tier>\d)">\n)'
    r'(?P<body>.*?)(?P<tail>\t\t</quest>)',
    re.S,
)

objpat = re.compile(
    r'\t\t\t<objective type="ClosestPOIGoto">\n((?:\t\t\t\t<property[^\n]*\n)+)\t\t\t</objective>\n'
)


def build_random_goto(tier):
    return (
        '\t\t\t<objective type="RandomPOIGoto">\n'
        '\t\t\t\t<property name="phase" value="1"/>\n'
        '\t\t\t\t<property name="biome_filter_type" value="%s"/>\n'
        '\t\t\t\t<property name="biome_filter" value=""/>\n'
        '\t\t\t\t<property name="poi_tier" value="%d"/>\n'
        '\t\t\t\t<property name="nav_object" value="quest"/>\n'
        '\t\t\t</objective>\n' % (biome(tier), poi_tier(tier))
    )


report = []
changes = 0


def repl(m):
    global changes
    theme, tier = m.group("theme"), int(m.group("tier"))
    if theme not in TARGET:
        return m.group(0)
    body = m.group("body")
    orig = body

    # A. phase 1 选址目标换成原版 RandomPOIGoto
    o = objpat.search(body)
    if not o:
        raise SystemExit("未找到 %s_t%d 的 phase1 ClosestPOIGoto 块" % (theme, tier))
    body = body[:o.start()] + build_random_goto(tier) + body[o.end():]
    report.append("%s_t%d: ClosestPOIGoto -> RandomPOIGoto(poi_tier=%d, %s)"
                  % (theme, tier, poi_tier(tier), biome(tier)))

    # B. sample：数量口径回到原版 1 份
    if theme == "sample":
        n0 = body
        body = re.sub(r'<property name="item_count" value="\d+"/>',
                      '<property name="item_count" value="1"/>', body, count=1)
        body = re.sub(r'<variable name="xin_sample_count" value="\d+"/>',
                      '<variable name="xin_sample_count" value="1"/>', body, count=1)
        body = body.replace("采样｜回收 %d 份样本｜地点：补给箱" % 7 if False else "", "")
        body = re.sub(r'采样｜回收 \d+ 份样本｜地点：补给箱',
                      '采样｜取回 1 份补给｜地点：补给箱', body)
        body = body.replace("开启导航指引的补给箱；取回全部样本即完成",
                            "开启导航指引的补给箱；取回补给即完成")
        if body != n0:
            report.append("sample_t%d: item_count/xin_sample_count/文案 -> 1 份口径" % tier)

    # C. escort：Goto trader 挪到 phase 3（原 phase 1 与选址目标抢同一阶段）
    if theme == "escort":
        n1 = body
        body = body.replace('<objective type="Goto" id="trader" value="5" phase="1">',
                            '<objective type="Goto" id="trader" value="5" phase="3">')
        body = body.replace("沿线抵达商人点位；到达后在点位上驻守 60 秒完成交接",
                            "先到委托点按 E 激活旗子，再到商人点位驻守；离开任务范围视为失败")
        if body != n1:
            report.append("escort_t%d: Goto trader phase 1 -> 3（并更新提示文案）" % tier)

    if body != orig:
        changes += 1
    return m.group(1) + body + m.group("tail")


new = qpat.sub(repl, src)

print("=== 将改动 %d 条委托 ===" % changes)
for r in report:
    print("  " + r)
print("=== 文件长度 %d -> %d ===" % (len(src), len(new)))

if not APPLY:
    print("（dry-run，未落盘；加 --apply 生效）")
    sys.exit(0)

io.open(P, "w", encoding="utf-8", newline="").write(new)
print("已落盘：%s" % P)
