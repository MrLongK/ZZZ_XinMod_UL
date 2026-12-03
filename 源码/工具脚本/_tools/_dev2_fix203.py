
# -*- coding: utf-8 -*-
import hashlib
LOC = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
lines = open(LOC, "rb").read().decode("utf-8").split("\n")
if lines[-1] == "": lines = lines[:-1]
assert lines[202].startswith("ammoXin762TungstenDesc,")
assert lines[206].strip() == "適合壓制與清場。", lines[206]
joined = "\\n".join([lines[202], lines[203], lines[204], lines[205], lines[206]])
del lines[203:207]
lines[202] = joined
out = ("\n".join(lines) + "\n").encode("utf-8")
open(LOC, "wb").write(out)
nb = open(LOC, "rb").read()
nl = nb.decode("utf-8").split("\n")[:-1]
print("修复后 md5", hashlib.md5(nb).hexdigest(), "lines", len(nl))
print("L203 现内容:", nl[202])
bad = [k+1 for k, l in enumerate(nl) if l.count(",") != 18]
print("非 19 列行:", bad, "（应回到 2866/3173/3483）")
print("含真换行的行数（应 0）:", sum(1 for l in nl if "\n" in l))
cols = nl[202].split(",")
print("列数:", len(cols), "| en:", cols[5], "| zh:", cols[17], "| tw:", cols[18])
