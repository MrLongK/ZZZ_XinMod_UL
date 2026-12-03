
# -*- coding: utf-8 -*-
import hashlib
LOC = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
lines = open(LOC, "rb").read().decode("utf-8").split("\n")
if lines[-1] == "": lines = lines[:-1]
print("当前 lines:", len(lines))
for i in range(202, 208):
    print("L%d: %r" % (i+1, lines[i]))
