
import hashlib
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
raw = open(P,"rb").read()
print("bytes", len(raw), "md5", hashlib.md5(raw).hexdigest())
print("bom", raw[:3] == b"\xef\xbb\xbf", "crlf", raw.count(b"\r\n"), "lf", raw.count(b"\n"))
txt = raw.decode("utf-8")
lines = txt.split("\n")
print("last 4 lines:", [repr(x) for x in lines[-4:]])
