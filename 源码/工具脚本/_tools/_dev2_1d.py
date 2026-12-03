
# -*- coding: utf-8 -*-
import hashlib, sys, xml.etree.ElementTree as ET
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/ui_display.xml"
raw = open(P,"rb").read()
txt = raw.decode("utf-8-sig") if raw[:3] == b"\xef\xbb\xbf" else raw.decode("utf-8")
lines = txt.split("\n")
target = [14, 20, 23, 32, 35, 44, 47, 62, 71]
rep = []
for n in target:
    ln = lines[n-1]
    if '#dProcChance' not in ln or 'display_leading_plus="true"' not in ln:
        print("UNEXPECTED line", n, ln); sys.exit(1)
    old = ln
    lines[n-1] = ln.replace('display_leading_plus="true"', 'display_leading_plus="false"')
    rep.append((n, old.rstrip("\r"), lines[n-1].rstrip("\r")))
out = "\n".join(lines)
nb = out.encode("utf-8")
open(P, "wb").write(nb)
ET.parse(P)
raw2 = open(P,"rb").read()
print("old md5", hashlib.md5(raw).hexdigest(), len(raw), "new md5", hashlib.md5(raw2).hexdigest(), len(raw2))
print("lines", raw2.decode("utf-8").count("\n"))
print("bom:", raw2[:3] == b"\xef\xbb\xbf", "crlf:", raw2.count(b"\r\n"))
print("display_leading_plus total:", raw2.count(b"display_leading_plus"), "true:", raw2.count(b'display_leading_plus="true"'), "false:", raw2.count(b'display_leading_plus="false"'))
print("changed", len(rep))
for n, o, v in rep:
    print(f"L{n}\n  old: {o.strip()}\n  new: {v.strip()}")
