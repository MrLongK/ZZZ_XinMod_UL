
import re, os, xml.etree.ElementTree as ET
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
OLD82 = W + r"\backups\modguard_20261111\item_modifiers.xml.bak_before_modguard"
CUR   = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
OLDCACHE = W + r"\backups\display_unify_20261112\XmlCache_backup\item_modifiers.xml"

t82 = open(OLD82, encoding="utf-8-sig").read()
tcur = open(CUR, encoding="utf-8-sig").read()

order_old = re.findall(r'<item_modifier\s+name="([^"]+)"', open(OLDCACHE, encoding="utf-8-sig", errors="replace").read())
tail82 = order_old[-82:]
cur_order = re.findall(r'<item_modifier\s+name="([^"]+)"', tcur)
print("当前 63 顺序是否为 82 顺序的子序列:", [x for x in cur_order if x in tail82] == cur_order)

# 82 文件里每个块的原文 + 其前置注释
seg = {}
for m in re.finditer(r'(?:(<!--.*?-->\s*)?)(<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>)', t82, re.S):
    seg[m.group(3)] = (m.group(1) or "", m.group(2))

# 当前文件里各块区间
spans = {}
for m in re.finditer(r'<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>', tcur, re.S):
    spans[m.group(1)] = (m.start(), m.end())

missing = [n for n in tail82 if n not in cur_order]
print("要补回的块:", len(missing))

ins = []  # (anchor_end, text)
for name in missing:
    i = tail82.index(name)
    anchor = None
    for j in range(i - 1, -1, -1):
        if tail82[j] in spans:
            anchor = tail82[j]
            break
    cmt, blk = seg[name]
    if anchor is None:
        pos = min(s for s, e in spans.values())
        text = "\t" + (cmt.strip() + "\n\t" if cmt.strip() else "") + blk + "\n\n"
        ins.append((pos, text, "head"))
    else:
        end = spans[anchor][1]
        ind = "\t"
        text = "\n\n" + ind + (cmt.strip() + "\n" + ind if cmt.strip() else "") + blk
        ins.append((end, text, anchor))

# 从后往前插入，保持偏移有效
new = tcur
for pos, text, _a in sorted(ins, key=lambda x: -x[0]):
    new = new[:pos] + text + new[pos:]

ET.fromstring(new)
order_new = re.findall(r'<item_modifier\s+name="([^"]+)"', new)
print("插入后块数:", len(order_new), "| 顺序与 82 一致:", order_new == tail82)
if order_new != tail82:
    for i, (a, b) in enumerate(zip(order_new, tail82)):
        if a != b:
            print("首个不一致位置", i, a, b); break
open(CUR, "w", encoding="utf-8").write(new)
print("已写回 Config\item_modifiers.xml")
