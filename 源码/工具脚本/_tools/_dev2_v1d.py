
import hashlib, xml.etree.ElementTree as ET
A = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/ui_display.xml"
B = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/snap_20261115_0020_ui_display_1d/ModConfig/ui_display.xml"
ET.parse(A); print("ET.parse OK")
la = open(A, encoding="utf-8").read().split("\n")
lb = open(B, encoding="utf-8").read().split("\n")
d = [i+1 for i,(x,y) in enumerate(zip(la,lb)) if x != y]
print("lines new/bak:", len(la), len(lb), "diff:", len(d), d)
print("md5 new/bak:", hashlib.md5(open(A,"rb").read()).hexdigest(), hashlib.md5(open(B,"rb").read()).hexdigest())
print("display_entry count new/bak:", open(A,encoding="utf-8").read().count("<display_entry"), open(B,encoding="utf-8").read().count("<display_entry"))
