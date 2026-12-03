# -*- coding: utf-8 -*-
"""附魔书互斥范围修正：只从 47 条 xinMod_Ench* 的 modifier_tags 里删掉 xinEnchAll 这一个 tag 及其逗号。
约束（照 SPEC 与任务书）：
  · 本文件是 CRLF —— 逐行 rstrip('\\r') 再匹配，写回补回 '\\r'（坑位：CRLF 文件里 '$' 匹配不到行尾）
  · 其余 tag 原样保留、顺序不变
  · 条目总数仍 82；grep -c 'xinEnchAll' == 0；47 条的 installable_tags/blocked_tags 一字未变
"""
import io, json, os, re, sys
import xml.etree.ElementTree as ET

GAME = r"E:\Steam\steamapps\common\7 Days To Die"
CFG = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml")
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\enchconflict_20261112_2353"
SNAP = os.path.join(BK, "ench_attrs_before.json")

os.makedirs(BK, exist_ok=True)

raw_bytes = open(CFG, "rb").read()
if b"xinEnchAll" not in raw_bytes:
    print("已无 xinEnchAll，无需改动"); sys.exit(0)

# 存档原件（回滚用）
if not os.path.exists(os.path.join(BK, "item_modifiers.xml.before")):
    open(os.path.join(BK, "item_modifiers.xml.before"), "wb").write(raw_bytes)
    print("原件已存档 ->", os.path.join(BK, "item_modifiers.xml.before"))

# 改前快照：47 条附魔书的 name / installable_tags / blocked_tags / modifier_tags
def ench_elems(root):
    return [e for e in root.iter("item_modifier") if (e.get("name") or "").startswith("xinMod_Ench")]

root_before = ET.fromstring(raw_bytes)
attrs_before = {}
for e in ench_elems(root_before):
    attrs_before[e.get("name")] = {
        "installable_tags": e.get("installable_tags"),
        "blocked_tags": e.get("blocked_tags"),
        "modifier_tags": e.get("modifier_tags"),
    }
io.open(SNAP, "w", encoding="utf-8", newline="").write(json.dumps(attrs_before, ensure_ascii=False, indent=1))
print("改前快照：%d 条 -> %s" % (len(attrs_before), SNAP))

ATTR_RE = re.compile(r'modifier_tags="([^"]*)"')


def strip_all(value):
    parts = value.split(",")
    kept = [p for p in parts if p.strip() != "xinEnchAll"]
    return ",".join(kept)


lines = io.open(CFG, "r", encoding="utf-8", newline="").read().split("\n")
changed = 0
for i, line in enumerate(lines):
    cr = line.endswith("\r")
    body = line.rstrip("\r")
    if "xinEnchAll" not in body:
        continue
    def _sub(m):
        return 'modifier_tags="%s"' % strip_all(m.group(1))
    new_body, n = ATTR_RE.subn(_sub, body)
    if n and "xinEnchAll" not in new_body and new_body != body:
        lines[i] = new_body + ("\r" if cr else "")
        changed += 1

io.open(CFG, "w", encoding="utf-8", newline="").write("\n".join(lines))
print("已改 %d 行" % changed)

# ---- 复核 ----
after_bytes = open(CFG, "rb").read()
ET.parse(CFG)
root_after = ET.fromstring(after_bytes)
total = len(list(root_after.iter("item_modifier")))
ench = ench_elems(root_after)
left = after_bytes.count(b"xinEnchAll")
print("条目总数=%d（应 82）  xinMod_Ench 条数=%d（应 47）  xinEnchAll 残留=%d（应 0）" % (total, len(ench), left))

bad = []
for e in ench:
    n = e.get("name")
    b = attrs_before.get(n)
    if b is None:
        bad.append((n, "改前快照缺失该条目")); continue
    if e.get("installable_tags") != b["installable_tags"]:
        bad.append((n, "installable_tags 变化", b["installable_tags"], e.get("installable_tags")))
    if e.get("blocked_tags") != b["blocked_tags"]:
        bad.append((n, "blocked_tags 变化", b["blocked_tags"], e.get("blocked_tags")))
    # modifier_tags 必须恰好等于「原值去掉 xinEnchAll」
    if e.get("modifier_tags") != strip_all(b["modifier_tags"] or ""):
        bad.append((n, "modifier_tags 与预期不符", b["modifier_tags"], e.get("modifier_tags")))

print("installable_tags/blocked_tags/modifier_tags 一致性 = %s" % ("全部通过 ✓" if not bad else bad))

# CRLF 保持
crlf_ok = after_bytes.count(b"\r\n") > 0 and after_bytes.count(b"\r\n") >= after_bytes.count(b"\n") - 1
print("CRLF 保持 = %s（\\r\\n=%d / \\n=%d）" % (crlf_ok, after_bytes.count(b"\r\n"), after_bytes.count(b"\n")))
