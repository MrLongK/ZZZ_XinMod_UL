
import re, xml.etree.ElementTree as ET
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
OLD82 = W + r"\backups\modguard_20261111\item_modifiers.xml.bak_before_modguard"
CUR   = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
OLDCACHE = W + r"\backups\display_unify_20261112\XmlCache_backup\item_modifiers.xml"

t82 = open(OLD82, encoding="utf-8-sig").read()
tcur = open(CUR, encoding="utf-8-sig").read()
order_old = re.findall(r'<item_modifier\s+name="([^"]+)"', open(OLDCACHE, encoding="utf-8-sig", errors="replace").read())
tail82 = order_old[-82:]
cur_order = re.findall(r'<item_modifier\s+name="([^"]+)"', tcur)

seg = {}
for m in re.finditer(r'(<!--.*?-->\s*)?(<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>)', t82, re.S):
    seg[m.group(3)] = (m.group(1) or "", m.group(2))
spans = {m.group(1): (m.start(), m.end())
         for m in re.finditer(r'<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>', tcur, re.S)}

# 把 tail82 里连续的缺口分组成"插入run"
runs = []
i = 0
while i < len(tail82):
    if tail82[i] in spans:
        i += 1; continue
    j = i
    while j < len(tail82) and tail82[j] not in spans:
        j += 1
    anchor = next((tail82[k] for k in range(i - 1, -1, -1) if tail82[k] in spans), None)
    runs.append((anchor, tail82[i:j]))
    i = j
print("插入 run 数:", len(runs), "总块:", sum(len(r[1]) for r in runs))

ins = []
for anchor, names in runs:
    body = ""
    for n in names:
        cmt, blk = seg[n]
        body += "\n\n\t" + (cmt.strip() + "\n\t" if cmt.strip() else "") + blk.replace("\n", "\n\t")
    if anchor is None:
        pos = min(s for s, e in spans.values())
        ins.append((pos, body.lstrip("\n") + "\n", None))
    else:
        ins.append((spans[anchor][1], body, anchor))

new = tcur
for pos, text, _a in sorted(ins, key=lambda x: -x[0]):
    new = new[:pos] + text + new[pos:]
ET.fromstring(new)
order_new = re.findall(r'<item_modifier\s+name="([^"]+)"', new)
print("块数:", len(order_new), "| 顺序 == 82版:", order_new == tail82)
if order_new != tail82:
    for i, (a, b) in enumerate(zip(order_new, tail82)):
        if a != b:
            print("不一致 idx", i, "got", a, "want", b); break
else:
    open(CUR, "w", encoding="utf-8").write(new)
    print("已写回 Config（82 块，顺序与工作期缓存一致）")
