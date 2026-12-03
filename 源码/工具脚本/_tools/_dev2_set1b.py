
import hashlib, re, sys
P = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
raw = open(P,"rb").read()
txt = raw.decode("utf-8")
lines = txt.split("\n")
target = [2152, 2196, 2212, 2227, 2242, 2287, 2302, 2317, 2332]
pat = re.compile(r'(<property name="dProcChance" value=")([0-9.]+)("/>\r?)$')
report = []
for n in target:
    ln = lines[n-1]
    m = pat.search(ln)
    if not m:
        print("NO MATCH at", n, repr(ln)); sys.exit(1)
    old = m.group(2)
    new = "1.000"
    lines[n-1] = pat.sub(lambda mm: mm.group(1) + new + mm.group(3), ln)
    report.append((n, old, new))
out = "\r\n".join([l.rstrip("\r") for l in lines]) if False else None
# 保留原 CRLF：split 后每行末尾自带 \r，用 "\n" 拼回即可
out = "\n".join(lines)
new_raw = out.encode("utf-8")
assert new_raw.count(b"\r\n") == 2703, new_raw.count(b"\r\n")
assert new_raw.count(b"\n") == 2703
assert new_raw.count(b"<item_modifier name=") == 82
assert new_raw.count(b"dProcChance") == 9
open(P, "wb").write(new_raw)
print("old md5 04f8cec36bce8bd766211bc3738d4b96 bytes", len(raw))
print("new md5", hashlib.md5(new_raw).hexdigest(), "bytes", len(new_raw))
print("lf", new_raw.count(b"\n"), "item_modifier", new_raw.count(b"<item_modifier name="), "dProcChance", new_raw.count(b"dProcChance"))
for n, o, nv in report:
    print(f"L{n}: old value={o} -> new value={nv}   | {open(P,'rb').read().decode().split(chr(10))[n-1].strip()}")
