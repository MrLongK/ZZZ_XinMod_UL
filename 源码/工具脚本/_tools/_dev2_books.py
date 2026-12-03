
# -*- coding: utf-8 -*-
import hashlib, sys, xml.etree.ElementTree as ET
UI  = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/ui_display.xml"
IM  = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/item_modifiers.xml"
ITM = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/items.xml"
def md5(b): return hashlib.md5(b).hexdigest()

# ---------- A. title_key 换回原版键（statEntityDamageFire 原版自带中/繁） ----------
ui = open(UI, "rb").read().decode("utf-8")
assert ui.count('title_key="xinStatFireDamage"') == 1
ui = ui.replace('title_key="xinStatFireDamage"', 'title_key="statEntityDamageFire"')
open(UI, "wb").write(ui.encode("utf-8"))
ET.parse(UI)
ub = open(UI, "rb").read()
print("A) ui_display 现 md5", md5(ub), "bytes", len(ub), "crlf", ub.count(b"\r\n"), "display_info", ub.count(b"<item_display_info"))

# ---------- B. 6 本活跃书补 DisplayType + d 属性 ----------
BOOKS = [
    ("xinMod_Ench_GiantSlayer", "xinEnchDmg", "dEntityDamage", "0.02,0.08"),
    ("xinMod_Ench_Durability",  "xinEnchDur", "dDegradationPerUse", "-0.15,-0.45"),
    ("xinMod_Ench_NightWalker", "xinEnchDmg", "dEntityDamage", "0.05,0.15"),
    ("xinMod_Ench_Thorns",      "xinEnchPdr", "dPhysicalDamageResist", "0.05,0.15"),
    ("xinMod_Ench_FrostSpike",  "xinEnchPdr", "dPhysicalDamageResist", "0.05,0.15"),
    ("xinMod_Ench_Rebound",     "xinEnchPdr", "dPhysicalDamageResist", "0.05,0.15"),
]
im_pre = open(IM, "rb").read()
print("B) item_modifiers 改前 md5", md5(im_pre), "bytes", len(im_pre))
lines = im_pre.decode("utf-8").split("\r\n")
done = []
for name, dt, dprop, dval in BOOKS:
    hdr = [i for i, l in enumerate(lines) if '<item_modifier name="%s"' % name in l]
    assert len(hdr) == 1, (name, hdr)
    h = hdr[0]
    # 块内不得已有 DisplayType
    end = [i for i in range(h, len(lines)) if "</item_modifier>" in lines[i]][0]
    assert not any("DisplayType" in lines[i] for i in range(h, end)), name
    ins = [i for i in range(h, end) if 'name="MaxModsAllowed"' in lines[i]][0]
    newlines = ['\t\t\t<property name="DisplayType" value="%s"/>' % dt,
                '\t\t\t<property name="%s" value="%s"/>' % (dprop, dval)]
    lines[ins+1:ins+1] = newlines
    done.append((name, end+1, ins+2, ins+3, dt, dprop, dval))
out = "\r\n".join(lines).encode("utf-8")
open(IM, "wb").write(out)
ET.parse(IM)
ib = open(IM, "rb").read()
print("   item_modifiers 改后 md5", md5(ib), "bytes", len(ib), "crlf", ib.count(b"\r\n"))
print("   item_modifier 计数:", ib.count(b"<item_modifier name="), "（应仍 82）")
print("   DisplayType 计数:", ib.count(b'<property name="DisplayType"'))
static = ib.decode("utf-8").split("\r\n")
print("   各行落点（改后文件行号）:")
for name, e2, p1, p2, dt, dprop, dval in BOOKS:
    print("     %-26s L%d: %s" % (name, p1, static[p1-1].strip()))
    print("     %-26s L%d: %s" % ("", p2, static[p2-1].strip()))
print()
print("C) items.xml 同期 md5（只读，确认没被我碰）:", md5(open(ITM,'rb').read()))
