
# -*- coding: utf-8 -*-
import hashlib, sys
LOC = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
raw = open(LOC, "rb").read()
lines = raw.decode("utf-8").split("\n")
if lines[-1] == "": lines = lines[:-1]
print("改前 md5", hashlib.md5(raw).hexdigest(), "lines", len(lines))
idx = [i for i, l in enumerate(lines, 1) if l.startswith("ammoXin762TungstenDesc,")]
print("命中行:", idx)
assert len(idx) == 1, idx
i = idx[0] - 1
cols = lines[i].split(",")
assert len(cols) == 19, len(cols)
EN  = "Large explosion with knockback. Does not damage blocks."
ZH  = "命中产生大范围爆炸，不破坏方块。\n附带击退与失衡效果。\n适合压制与清场。"
TW  = "命中產生大範圍爆炸，不破壞方塊。\n附帶擊退與失衡效果。\n適合壓制與清場。"
for s in (EN, ZH, TW):
    assert "," not in s, s
print("old en:", cols[5])
print("old zh:", cols[17])
print("old tw:", cols[18])
cols[5], cols[17], cols[18] = EN, ZH, TW
lines[i] = ",".join(cols)
out = ("\n".join(lines) + "\n").encode("utf-8")
open(LOC, "wb").write(out)
nb = open(LOC, "rb").read()
nlines = nb.decode("utf-8").split("\n")[:-1]
print("改后 md5", hashlib.md5(nb).hexdigest(), "lines", len(nlines))
print("改后本行:", nlines[i])
# 全文件列数校验（保留原有引号例外）
bad = [k+1 for k, l in enumerate(nlines) if l.count(",") != 18]
print("非 19 列行（引号例外，应与改前一致 2866/3173/3483）:", bad)
