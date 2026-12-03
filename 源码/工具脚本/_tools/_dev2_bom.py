
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
raw = open(P,"rb").read()
print("head bytes:", raw[:8])
print("tail repr:", repr(raw[-30:]))
