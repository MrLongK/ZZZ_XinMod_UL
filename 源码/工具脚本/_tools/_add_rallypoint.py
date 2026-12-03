# -*- coding: utf-8 -*-
"""给 36 条 POI 类委托插入原版 RallyPoint 目标（phase=1），并把块内已有 objective 的 phase 全部 +1，
保持原有相对顺序。文本级改动，不重写整个文件（保住注释与格式）。
"""
import io, os, re, shutil
import xml.etree.ElementTree as ET

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\questsxml_20261114"
os.makedirs(BK, exist_ok=True)

# 只给含 POI 内内容目标的主题加旗子（原版旗子只用于 POI 类任务）
THEME_MARKER = {
    "sample": "questRallyMarkerFetch",
    "drive": "questRallyMarkerClear",
    "defuse": "questRallyMarkerRestorePower",
    "purify": "questRallyMarkerInfestation",
    "night_watch": "questRallyMarkerClear",
    "escort": "questRallyMarkerFetch",
}

raw = io.open(P, "r", encoding="utf-8", newline="").read()
if os.path.exists(P):
    shutil.copyfile(P, os.path.join(BK, "quests.xml.before_rallymarker"))

phase_re = re.compile(r'(<property name="phase" value=")(\d+)("/>)')


def theme_of(qid):
    parts = qid.split("_")
    return "_".join(parts[2:-1])


# 找每个 quest 块的起止
quest_re = re.compile(r'(<quest id="(xin_contract_[^"]+)"[^>]*>)(.*?)(</quest>)', re.S)


def patch_block(m):
    head, qid, body, tail = m.group(1), m.group(2), m.group(3), m.group(4)
    theme = theme_of(qid)
    if theme not in THEME_MARKER:
        return m.group(0)

    if '<objective type="RallyPoint"' in body:
        return m.group(0)   # 已有旗子，幂等

    # 1) 块内 phase 全部 +1
    def bump(mm):
        return mm.group(1) + str(int(mm.group(2)) + 1) + mm.group(3)
    body2 = phase_re.sub(bump, body)

    # 2) 在第一个 <objective 之前插入 RallyPoint
    om = re.search(r'\n([ \t]*)<objective ', body2)
    if not om:
        return m.group(0)
    indent = om.group(1)
    insert = (
        "\n{0}<objective type=\"RallyPoint\">\n"
        "{0}\t<property name=\"phase\" value=\"1\"/>\n"
        "{0}\t<property name=\"nav_object\" value=\"rally\"/>\n"
        "{0}\t<property name=\"rally_marker_type\" value=\"{1}\"/>\n"
        "{0}</objective>\n"
    ).format(indent, THEME_MARKER[theme])
    pos = om.start()
    body3 = body2[:pos] + insert + body2[pos:]
    return head + body3 + tail


new = quest_re.sub(patch_block, raw)
io.open(P, "w", encoding="utf-8", newline="").write(new)

# ---- 复核 ----
ET.parse(P)   # XML 合法性
t = ET.parse(P).getroot()
qs = [q for q in t.iter("quest") if (q.get("id") or "").startswith("xin_contract_")]
with_rally = []
no_rally = []
bad_phase = []
for q in qs:
    qid = q.get("id")
    objs = q.findall("objective")
    has = any(o.get("type") == "RallyPoint" for o in objs)
    (with_rally if has else no_rally).append(qid)
    if has:
        phases = []
        for o in objs:
            pv = None
            for p in o.findall("property"):
                if p.get("name") == "phase":
                    pv = int(p.get("value"))
            phases.append((o.get("type"), pv))
        # 旗子必须 phase=1，且其它目标的 phase 都 >= 2（无 phase 的允许，靠默认）
        for otype, pv in phases:
            if otype == "RallyPoint" and pv != 1:
                bad_phase.append((qid, otype, pv))
            if otype != "RallyPoint" and pv is not None and pv < 2:
                bad_phase.append((qid, otype, pv))

print("contract total:", len(qs))
print("with RallyPoint:", len(with_rally))
print("without RallyPoint:", len(no_rally), "->", sorted(set(theme_of(x) for x in no_rally)))
print("phase 异常:", bad_phase if bad_phase else "无")
print("ET.parse: OK")
