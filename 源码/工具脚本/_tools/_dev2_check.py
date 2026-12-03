
import csv, io, hashlib
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
raw = open(P, "rb").read()
data = raw.decode("utf-8")
lines = data.split("\n")
print("bytes", len(raw), "md5", hashlib.md5(raw).hexdigest(), "lines(split)", len(lines))
print("header:", repr(lines[0]))
bad = []
for i, ln in enumerate(lines, 1):
    if "xinMod_Ench_" in ln:
        n = ln.count(",")
        if n != 18:
            bad.append((i, n, ln[:60]))
print("non-19-col ench lines:", bad[:10], "total", len(bad))
print("crlf?", raw.count(b"\r\n"), "lf", raw.count(b"\n"))
