
import csv, sys
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
NEW = [
 ("xinStatReloadSpeed",   "Reload Speed",          "装填速度",     "裝填速度"),
 ("xinStatRecoil",        "Recoil",                "后坐力",       "後坐力"),
 ("xinStatSpreadAiming",  "Aim Spread",            "开镜散布",     "開鏡散布"),
 ("xinStatSpreadHip",     "Hip-fire Spread",       "腰射散布",     "腰射散布"),
 ("xinStatSpreadBurst",   "Sustained-fire Spread", "连射扩散",     "連射擴散"),
 ("xinStatSpreadMove",    "Moving Spread",         "移动散布",     "移動散布"),
 ("xinStatSpreadWalk",    "Walking Spread",        "行走散布",     "行走散布"),
 ("xinStatSpreadDegrees", "Base Spread",           "基础散布角",   "基礎散布角"),
 ("xinStatMoveSpeed",     "Movement Speed",        "移动速度",     "移動速度"),
 ("xinStatProcChance",    "Trigger Chance",        "命中触发概率", "命中觸發機率"),
]
p = M + r"\Localization.txt"
raw = open(p, "rb").read()
bom = raw.startswith(b"\xef\xbb\xbf")
txt = raw.decode("utf-8-sig")
have = set(ln.split(",")[0] for ln in txt.split("\n") if ln.strip())
rows = []
for k, en, cn, tw in NEW:
    if k in have: continue
    f = [k, "ui_display", "Item stat", "", "", en] + [""] * 11 + [cn, tw]
    assert len(f) == 19, (k, len(f))
    rows.append(",".join(f))
if rows:
    if not txt.endswith("\n"): txt += "\n"
    txt += "\n".join(rows) + "\n"
    open(p, "wb").write((b"\xef\xbb\xbf" if bom else b"") + txt.encode("utf-8"))
print("追加行数:", len(rows))
chk = list(csv.reader(open(p, encoding="utf-8-sig")))
bad = [(i + 1, len(r), r[0] if r else "") for i, r in enumerate(chk) if r and len(r) != 19]
empty = [i + 1 for i, r in enumerate(chk) if not r]
print("总行:", len(chk), "| 非19列行:", bad[:4], "| 空行:", empty[:4])
for k, en, cn, tw in NEW:
    hit = [r for r in chk if r and r[0] == k]
    print(k, "->", (len(hit[0]), hit[0][5], hit[0][17], hit[0][18]) if hit else "MISSING")
