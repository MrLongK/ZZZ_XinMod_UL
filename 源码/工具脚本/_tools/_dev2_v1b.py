
import hashlib, xml.etree.ElementTree as ET
A = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
B = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/snap_20261115_0018_dprocchance_1b/ModConfig/item_modifiers.xml"
ET.parse(A); print("ET.parse OK")
la = open(A, encoding="utf-8").read().split("\n")
lb = open(B, encoding="utf-8").read().split("\n")
print("lines new/bak:", len(la), len(lb))
d = [i+1 for i,(x,y) in enumerate(zip(la,lb)) if x != y]
print("diff lines:", len(d), d)
import re
names = re.findall(r'<item_modifier name="([^"]+)"', open(A, encoding="utf-8").read())
print("blocks:", len(names), "first/last:", names[0], names[-1])
namesb = re.findall(r'<item_modifier name="([^"]+)"', open(B, encoding="utf-8").read())
print("names identical to backup:", names == namesb)
rawA = open(A,"rb").read(); rawB = open(B,"rb").read()
print("md5 new:", hashlib.md5(rawA).hexdigest(), "bak:", hashlib.md5(rawB).hexdigest())
print("crlf new/bak:", rawA.count(b"\r\n"), rawB.count(b"\r\n"))
print("dProcChance new/bak:", rawA.count(b"dProcChance"), rawB.count(b"dProcChance"))
for n in d:
    print(n, la[n-1].strip(), "|| was:", lb[n-1].strip())
