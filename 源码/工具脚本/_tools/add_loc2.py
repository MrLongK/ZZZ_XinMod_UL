
import csv
M = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
NEW = [("xinStatRecoilVert",  "Vertical Recoil",  "竖直后坐力", "豎直後坐力"),
       ("xinStatRecoilHoriz", "Horizontal Recoil","水平后坐力", "水平後坐力")]
p = M + r"\Localization.txt"
raw = open(p, "rb").read(); bom = raw.startswith(b"\xef\xbb\xbf")
txt = raw.decode("utf-8-sig")
have = set(ln.split(",")[0] for ln in txt.split("\n") if ln.strip())
rows = []
for k, en, cn, tw in NEW:
    if k in have: continue
    f = [k, "ui_display", "Item stat", "", "", en] + [""] * 11 + [cn, tw]
    assert len(f) == 19
    rows.append(",".join(f))
if rows:
    if not txt.endswith("\n"): txt += "\n"
    txt += "\n".join(rows) + "\n"
    open(p, "wb").write((b"\xef\xbb\xbf" if bom else b"") + txt.encode("utf-8"))
print("追加:", len(rows))
