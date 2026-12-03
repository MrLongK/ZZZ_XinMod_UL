
import hashlib, re
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
raw = open(P,"rb").read()
print("bytes", len(raw), "md5", hashlib.md5(raw).hexdigest())
print("crlf", raw.count(b"\r\n"), "lf", raw.count(b"\n"))
print("item_modifier count", raw.count(b'<item_modifier name='))
print("dProcChance count", raw.count(b'dProcChance'))
lines = raw.decode("utf-8").split("\n")
for i, ln in enumerate(lines, 1):
    if "dProcChance" in ln:
        print(i, repr(ln))
