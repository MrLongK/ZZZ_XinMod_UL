
import hashlib, sys, xml.etree.ElementTree as ET
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
BLOCK = open(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/_tools/_dev2_block.txt", encoding="utf-8").read()
raw = open(P, "rb").read()
lines = raw.decode("utf-8").split("\n")
idx = [i for i, l in enumerate(lines) if l.strip() == "</configs>"]
if len(idx) != 1:
    print("ROOT CLOSE NOT UNIQUE", idx); sys.exit(1)
if "超级回收左轮" in raw.decode("utf-8"):
    print("ITEM NAME ALREADY PRESENT IN OUR FILE"); sys.exit(1)
lines[idx[0]:idx[0]] = BLOCK.rstrip("\n").split("\n")
out = "\n".join(lines)
new = out.encode("utf-8")
open(P, "wb").write(new)
ET.parse(P)
print("old md5 c571934a8af015b122dbf65a625483ad", len(raw), "-> new md5", hashlib.md5(new).hexdigest(), len(new))
print("lines old/new:", raw.decode('utf-8').count("\n"), new.decode('utf-8').count("\n"))
print("crlf:", new.count(b"\r\n"), "set count:", new.count(b"<set "))
print("inserted before line", idx[0]+1, "of old")
