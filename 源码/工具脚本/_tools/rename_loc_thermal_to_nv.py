# -*- coding: utf-8 -*-
# 把 modGunXinThermalScope 的显示名/描述改为「夜视瞄准镜」，保持 19 列结构不变
import io, csv, os

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"

NEW_EN_NAME = "Night Vision Scope"
NEW_CN_NAME = "夜视瞄准镜"
NEW_EN_DESC = ("A large-slot night vision scope. Reuses the vanilla Night Vision armor mod screen effect "
               "and is toggled with the Use key. -10% aiming spread and -12% weapon handling. "
               "Fits weapons with a large-top-attachment slot.")
NEW_CN_DESC = ("1. 套用原版夜视仪的同款夜视屏幕效果（按 F 开关）\\n"
               "2. 开镜散布 -10%\\n"
               "3. 武器操控 -12%（开镜变慢）")

with io.open(P, "rb") as f:
    raw = f.read()

crlf = raw.count(b"\r\n") > 0
text = raw.decode("utf-8")
nl = "\r\n" if crlf else "\n"
lines = text.split(nl)

changed = []
for i, line in enumerate(lines):
    key = line.split(",", 1)[0]
    if key == "modGunXinThermalScope":
        parts = line.split(",")
        assert len(parts) == 19, ("列数异常", len(parts))
        parts[5] = NEW_EN_NAME
        parts[17] = NEW_CN_NAME
        lines[i] = ",".join(parts)
        changed.append(("name", i + 1))
    elif key == "modGunXinThermalScopeDesc":
        parts = line.split(",")
        assert len(parts) == 19, ("列数异常", len(parts))
        parts[5] = NEW_EN_DESC
        parts[17] = NEW_CN_DESC
        lines[i] = ",".join(parts)
        changed.append(("desc", i + 1))

assert len(changed) == 2, ("命中行数异常", changed)

out = nl.join(lines)
with io.open(P, "w", encoding="utf-8", newline="") as f:
    f.write(out)

# 复核
with io.open(P, "r", encoding="utf-8", newline="") as f:
    for i, line in enumerate(f, 1):
        if line.split(",", 1)[0] in ("modGunXinThermalScope", "modGunXinThermalScopeDesc"):
            fs = next(csv.reader([line]))
            print("行", i, "列数=", len(fs), "| en=", fs[5][:40], "| cn=", repr(fs[17])[:60])
print("changed:", changed, "| crlf:", crlf, "| bytes:", os.path.getsize(P))
