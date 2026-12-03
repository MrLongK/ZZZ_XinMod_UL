
# -*- coding: utf-8 -*-
import hashlib, sys, re, xml.etree.ElementTree as ET
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/ui_display.xml"
raw = open(P,"rb").read()
lines = raw.decode("utf-8").split("\n")
target = [14, 20, 23, 32, 35, 44, 47, 62, 71]
rep = []
for n in target:
    ln = lines[n-1]
    if '#dProcChance' not in ln: print("UNEXPECTED", n, ln); sys.exit(1)
    m = re.search(r'max="([0-9]+)"', ln)
    if not m: print("NO MAX", n, ln); sys.exit(1)
    old_max = m.group(1)
    lines[n-1] = re.sub(r'max="[0-9]+"', 'max="100"', ln, count=1)
    rep.append((n, old_max, "100"))
out = "\n".join(lines)
open(P, "wb").write(out.encode("utf-8"))
ET.parse(P)
raw2 = open(P,"rb").read()
print("old md5", hashlib.md5(raw).hexdigest(), len(raw), "=> new md5", hashlib.md5(raw2).hexdigest(), len(raw2))
print("lines", raw2.decode("utf-8").count("\n"), "crlf", raw2.count(b"\r\n"))
print("display_entry", raw2.count(b"<display_entry"), "leading_true", raw2.count(b'display_leading_plus="true"'), "leading_false", raw2.count(b'display_leading_plus="false"'))
print("changed", len(rep))
for n,o,v in rep:
    print(f"L{n}: max {o} -> {v}   | {open(P,'rb').read().decode().split(chr(10))[n-1].strip()}")
