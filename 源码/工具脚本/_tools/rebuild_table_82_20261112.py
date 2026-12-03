# -*- coding: utf-8 -*-
"""阶段A：以 v82 的 name 顺序为骨架，把当前缺失的条目按 v82 原位插回当前 63 条表。
只插入缺失条目；当前 63 条的字节内容与顺序一律不动。"""
import io, sys, re
from lxml import etree

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
V82 = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112\item_modifiers.xml.v82_full_before_delete"

def load(p):
    raw = io.open(p, "r", encoding="utf-8", newline="").read()
    return raw, raw.split("\r\n")

def spans(lines):
    out = []
    start = None
    for i, ln in enumerate(lines):
        if "<item_modifier " in ln and start is None:
            start = i
        if "</item_modifier>" in ln and start is not None:
            m = re.search(r'name="([^"]+)"', lines[start])
            out.append((m.group(1), start, i))
            start = None
    return out

raw_c, lc = load(MOD)
raw_v, lv = load(V82)
sc = spans(lc)
sv = spans(lv)
order_v = [n for n, _, _ in sv]
order_c = [n for n, _, _ in sc]
print("当前条目=%d  v82条目=%d" % (len(sc), len(sv)))

missing = [n for n in order_v if n not in set(order_c)]
extra = [n for n in order_c if n not in set(order_v)]
print("缺失(待插回)=%d: %s" % (len(missing), missing))
if extra:
    print("当前多出（v82 无）= ", extra)
if len(missing) != 19:
    sys.exit("ABORT: 缺失数 %d != 19" % len(missing))

# 每个缺失条目在 v82 中的后继（在当前表里也存在的那一个）作为插入锚点
vpos = {n: (s, e) for n, s, e in sv}
anchor_of = {}
for idx, n in enumerate(order_v):
    if n not in set(missing):
        continue
    nxt = None
    for n2 in order_v[idx + 1:]:
        if n2 in set(order_c):
            nxt = n2
            break
    anchor_of[n] = nxt
print("锚点映射:", anchor_of)

pos_of_c = {n: (s, e) for n, s, e in sc}
inserts = {}   # anchor name -> list of (v82 name)
for n in order_v:
    if n in missing:
        inserts.setdefault(anchor_of[n], []).append(n)

# 先按 v82 原文取出 19 条整段，并做「断获取」检查（须无 TraderStageTemplate）
blocks = {}
for n in missing:
    s, e = vpos[n]
    seg = list(lv[s:e + 1])
    if any("TraderStageTemplate" in x for x in seg):
        sys.exit("ABORT: 恢复条目 %s 的 v82 原文带 TraderStageTemplate，需人工决定" % n)
    blocks[n] = seg
print("19 条恢复条目原文均无 TraderStageTemplate ✓")

new_lines = list(lc)
# 从后往前插，避免行号漂移
anchors = sorted(inserts.keys(), key=lambda k: -1 if k is None else pos_of_c[k][0], reverse=True)
for a in anchors:
    block = []
    for n in inserts[a]:
        block.extend(blocks[n])
    if a is None:
        at = len(new_lines) - 1      # 末尾（</append> 之前由调用者确认）
        ins = pos_of_c[order_c[-1]][1] + 1
    else:
        ins = pos_of_c[a][0]
    new_lines[ins:ins] = block
    print("  插入 %d 条于锚点 %s 的行 %d 之前" % (len(inserts[a]), a, ins))

out = "\r\n".join(new_lines)
try:
    root = etree.fromstring(out.encode("utf-8"))
except Exception as e:
    sys.exit("ABORT: 结构校验失败 %r" % e)
sc2 = spans(new_lines)
names2 = [n for n, _, _ in sc2]
print("重建后条目=%d" % len(sc2))
if len(sc2) != 82:
    sys.exit("ABORT: 条数 %d != 82" % len(sc2))
if names2 != order_v:
    bad = [(i, a, b) for i, (a, b) in enumerate(zip(names2, order_v)) if a != b][:5]
    sys.exit("ABORT: name 序列与 v82 不一致，前 5 处差异 %s" % bad)
print("name 序列与 v82 完全一致 ✓")

# 复核：新文件中 19 条恢复条目的段落内不得出现 TraderStageTemplate
pos2 = {n: (s, e) for n, s, e in sc2}
for n in missing:
    s, e = pos2[n]
    if any("TraderStageTemplate" in x for x in new_lines[s:e + 1]):
        sys.exit("ABORT: 重建文件里 %s 段落含 TraderStageTemplate" % n)
print("重建文件 19 条恢复段落均无 TraderStageTemplate ✓")

io.open(MOD, "w", encoding="utf-8", newline="").write(out)
print("已写盘：%s" % MOD)
