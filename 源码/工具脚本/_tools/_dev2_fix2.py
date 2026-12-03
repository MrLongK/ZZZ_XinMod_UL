
# -*- coding: utf-8 -*-
import hashlib, sys, xml.etree.ElementTree as ET
IM = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
raw = open(IM, "rb").read()
pre_md5 = hashlib.md5(raw).hexdigest()
lines = raw.decode("utf-8").split("\r\n")
print("改前 md5", pre_md5, "bytes", len(raw), "crlf", raw.count(b"\r\n"))

TARGETS = [
    ("xinMod_Ench_Guard",        "dPhysicalDamageResist", "0.04,0.12", "0.15,0.30"),
    ("xinMod_Ench_BloodDrinker", "dHealthSteal",          "0.02,0.06", "0.05,0.15"),
]
changes = []
for book, prop, oldv, newv in TARGETS:
    h = [i for i, l in enumerate(lines) if '<item_modifier name="%s"' % book in l]
    assert len(h) == 1, (book, h)
    h = h[0]
    e = [i for i in range(h, len(lines)) if "</item_modifier>" in lines[i]][0]
    hits = [i for i in range(h, e) if '<property name="%s" value="%s"/>' % (prop, oldv) in lines[i]]
    assert len(hits) == 1, (book, prop, hits)
    i = hits[0]
    oldline = lines[i]
    lines[i] = lines[i].replace('<property name="%s" value="%s"/>' % (prop, oldv),
                                '<property name="%s" value="%s"/>' % (prop, newv))
    # 同块 passive 实测值（作为一致性证据）
    pas = [l.strip() for l in lines[h:e] if '<passive_effect name="%s"' % prop in l]
    changes.append((book, i + 1, oldline.strip(), lines[i].strip(), pas))

out = "\r\n".join(lines).encode("utf-8")
open(IM, "wb").write(out)
ET.parse(IM)
nb = open(IM, "rb").read()
print("改后 md5", hashlib.md5(nb).hexdigest(), "bytes", len(nb), "crlf", nb.count(b"\r\n"), "lines", nb.decode('utf-8').count("\n"))
print("item_modifier name= 计数:", nb.count(b"<item_modifier name="), "（应仍 82）")
for book, ln, o, n, pas in changes:
    print("\n[%s] L%d" % (book, ln))
    print("  old: " + o)
    print("  new: " + n)
    print("  同块 passive: " + (" | ".join(pas) if pas else "（无）"))
