# -*- coding: utf-8 -*-
"""附魔书互斥矩阵（07/47 本 · 零代码 · 纯 XML 判定复算）

判定依据（反编译实证，勿改）：
  · XUiC_ItemModSlot.CanSwap（Assembly-CSharp.decompiled.cs:387836）：遍历已装的每个 Modifications[j]，
    若本次拖入书的 ItemTags 与已装书的 ItemTags 有任意交集就 num++，
    然后 `if (num >= stack.itemValue.ItemClass.MaxModsAllowed) return false`。
  · modifier_tags -> ItemClassModifier.ItemTags（:195152-195154，FastTags.Parse）。
  · 书的 MaxModsAllowed 默认 1（:177559），本模组 47 本 XML 也都是 1。
  => 两本书互斥 ⟺ set(A.modifier_tags) & set(B.modifier_tags) != 空集

用法：
  python scripts\\ench_conflict_matrix.py [item_modifiers.xml 路径]
"""
import io, os, sys
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from itertools import combinations

DEFAULT_CFG = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
PATH = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_CFG

EXPECT_BOOKS = 47
EXPECT_PAIRS = 1081          # C(47,2)
EXPECT_CONFLICT = 26
EXPECT_SHARED = {"xinEnchGrpA": 5, "xinEnchGrpC": 3, "xinEnchGrpD": 3, "xinEnchGrpE": 5}
EXPECT_GROUPS = {"xinEnchGrpA": 10, "xinEnchGrpC": 3, "xinEnchGrpD": 3, "xinEnchGrpE": 10}

root = ET.parse(PATH).getroot()
books = {}
for e in root.iter("item_modifier"):
    n = e.get("name") or ""
    if not n.startswith("xinMod_Ench"):
        continue
    tags = [t for t in (e.get("modifier_tags") or "").split(",") if t]
    books[n] = set(tags)

names = sorted(books)
print("source =", PATH)
print("books = %d   (expect %d)   %s" % (len(names), EXPECT_BOOKS, "PASS" if len(names) == EXPECT_BOOKS else "FAIL"))

pairs = list(combinations(names, 2))
print("total_pairs = %d   (expect %d)   %s" % (len(pairs), EXPECT_PAIRS, "PASS" if len(pairs) == EXPECT_PAIRS else "FAIL"))

conf = [(a, b) for a, b in pairs if books[a] & books[b]]
print("conflicting_pairs = %d   (expect %d)   %s" % (len(conf), EXPECT_CONFLICT, "PASS" if len(conf) == EXPECT_CONFLICT else "FAIL"))

# 被 2 本及以上共享的 tag
tag_count = Counter()
for n in names:
    for t in books[n]:
        tag_count[t] += 1
shared = {t: c for t, c in tag_count.items() if c >= 2}
print("tags_shared_by_2plus =", dict(sorted(shared.items())))
print("  expect =", EXPECT_SHARED, "  %s" % ("PASS" if shared == EXPECT_SHARED else "FAIL"))

# 按共享 tag 给互斥对归类
buckets = defaultdict(list)
other = []
for a, b in conf:
    common = books[a] & books[b]
    hit = [t for t in common if t in EXPECT_GROUPS]
    if hit:
        for t in hit:
            buckets[t].append((a, b))
    else:
        other.append((a, b, sorted(common)))

print("conflict_by_group:")
for t in sorted(EXPECT_GROUPS):
    got = len(buckets.get(t, []))
    print("  %-14s %d   (expect %d)   %s" % (t, got, EXPECT_GROUPS[t], "PASS" if got == EXPECT_GROUPS[t] else "FAIL"))
print("  cross_or_free     %d   (expect 0)   %s" % (len(other), "PASS" if not other else "FAIL"))
if other:
    print("  other detail:", other[:10])

# 分组明细（供文档分类对照表）
grp = defaultdict(list)
free = []
for n in names:
    g = [t for t in sorted(books[n]) if t.startswith("xinEnchGrp")]
    if g:
        grp[g[0]].append(n)
    else:
        free.append(n)
print("group_members (%d groups):" % len(grp))
for g in sorted(grp):
    print("  %-20s %d  %s" % (g, len(grp[g]), ", ".join(grp[g])))
print("free_books = %d  %s" % (len(free), ", ".join(free)))

# 26 对明细
print("conflicting pair detail:")
for a, b in conf:
    print("  %-30s <-> %-30s common=%s" % (a, b, ",".join(sorted(books[a] & books[b]))))
