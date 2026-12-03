# -*- coding: utf-8 -*-
# 定位 Localization.txt 里 modGunXinThermalScope 两行的字段索引（0-based）
import io, csv

P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"
targets = {"modGunXinThermalScope", "modGunXinThermalScopeDesc"}

with io.open(P, "r", encoding="utf-8", newline="") as f:
    for i, line in enumerate(f, 1):
        key = line.split(",", 1)[0]
        if key in targets:
            fields = next(csv.reader([line]))
            print("行", i, "key=", key, "列数=", len(fields))
            for idx, v in enumerate(fields):
                if v.strip():
                    print("   idx", idx, "=", repr(v))
