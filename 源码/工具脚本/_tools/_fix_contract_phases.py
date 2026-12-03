# -*- coding: utf-8 -*-
"""v2.4.0 修正：给已加 RallyPoint 的 36 条委托补齐原版三段结构
   phase1 = ClosestPOIGoto（定位，让 Quest.SetupPosition 能成功）
   phase2 = RallyPoint（旗子）
   phase3+ = 原内容目标（原 phase 再 +1）
原理：ObjectiveFetchFromContainer 等内容目标没有 SetupPosition override（默认 return false），
必须靠 ObjectiveGoto/ClosestPOIGoto 的 SetupPosition（AC:255298 → BaseObjective.GetPosition AC:255329）来选点。
"""
import io, os, re
import xml.etree.ElementTree as ET

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\quests.xml"
raw = io.open(P, "r", encoding="utf-8", newline="").read()
phase_re = re.compile(r'(<property name="phase" value=")(\d+)("/>)')
quest_re = re.compile(r'<quest id="(xin_contract_[^"]+)"[^>]*>.*?</quest>', re.S)


def patch(m):
    block = m.group(0)
    qid = m.group(1)
    if '<objective type="RallyPoint"' not in block:
        return block
    if '<objective type="ClosestPOIGoto"' in block:
        return block   # 已补齐，幂等

    # 1) RallyPoint 的 phase 1 -> 2
    block = re.sub(r'(<objective type="RallyPoint">\s*\n\s*<property name="phase" value=")1(")',
                   r'\g<1>2\g<2>', block)

    # 2) 除了 RallyPoint 段落之外，其它 objective 的 phase 全部 +1（内容从 2->3、3->4）
    def bump_outside(m2):
        seg = m2.group(0)
        if '<objective type="RallyPoint"' in seg:
            return seg
        return phase_re.sub(lambda mm: mm.group(1) + str(int(mm.group(2)) + 1) + mm.group(3), seg)
    block = re.sub(r'<objective [^>]*>.*?</objective>', bump_outside, block, flags=re.S)

    # 3) 在最前面插入 ClosestPOIGoto（phase=1，nav_object=quest）
    om = re.search(r'\n([ \t]*)<objective ', block)
    if not om:
        return block
    indent = om.group(1)
    insert = (
        "\n{0}<objective type=\"ClosestPOIGoto\">\n"
        "{0}\t<property name=\"phase\" value=\"1\"/>\n"
        "{0}\t<property name=\"nav_object\" value=\"quest\"/>\n"
        "{0}</objective>\n"
    ).format(indent)
    pos = om.start()
    return block[:pos] + insert + block[pos:]


new = quest_re.sub(patch, raw)
io.open(P, "w", encoding="utf-8", newline="").write(new)

ET.parse(P)
t = ET.parse(P).getroot()
ok, bad = 0, []
for q in t.iter("quest"):
    qid = q.get("id") or ""
    if not qid.startswith("xin_contract_"):
        continue
    objs = q.findall("objective")
    types = [o.get("type") for o in objs]
    if "RallyPoint" not in types:
        continue
    # 校验：ClosestPOIGoto 存在且 phase=1；RallyPoint phase=2；其它 phase>=3（无 phase 的放行）
    def ph(o):
        for p in o.findall("property"):
            if p.get("name") == "phase":
                return int(p.get("value"))
        return None
    if types.index("ClosestPOIGoto") == 0 and ph(objs[0]) == 1 and ph(objs[1]) == 2:
        others = [ph(o) for o in objs[2:]]
        if all(v is None or v >= 3 for v in others):
            ok += 1
        else:
            bad.append((qid, types, [ph(o) for o in objs]))
    else:
        bad.append((qid, types, [ph(o) for o in objs]))

print("三段结构正确条数:", ok)
print("异常:", bad if bad else "无")
