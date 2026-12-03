# -*- coding: utf-8 -*-
import io, re
V82 = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112\item_modifiers.xml.v82_full_before_delete"
lines = io.open(V82, "r", encoding="utf-8", newline="").read().split("\r\n")
# 找 HeavyBlow 的起止
start = None
for i, ln in enumerate(lines):
    if 'name="xinMod_Ench_HeavyBlow"' in ln and "<item_modifier " in ln:
        start = i
        break
print("HeavyBlow 起始行(1-based)=", start + 1 if start is not None else None)
# 该元素到下一个 </item_modifier>
end = None
for j in range(start, len(lines)):
    if "</item_modifier>" in lines[j]:
        end = j
        break
print("结束行(1-based)=", end + 1)
print("块内 TraderStageTemplate 命中:")
for k in range(start, end + 1):
    if "TraderStageTemplate" in lines[k]:
        print("  行%d: %s" % (k + 1, lines[k].strip()[:160]))
print("块首行:", lines[start].strip()[:200])
# 全文 TraderStageTemplate 出现位置（前 20）
hits = [(i + 1, lines[i].strip()[:110]) for i in range(len(lines)) if "TraderStageTemplate" in lines[i]]
print("全文命中 %d 处，前 8：" % len(hits))
for h in hits[:8]:
    print("   ", h)
