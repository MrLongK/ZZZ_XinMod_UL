
import hashlib, io, sys
A = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
B = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/snap_20261115_0012_ench_loc_card1/ModConfig/Localization.txt"
la = open(A, encoding="utf-8").read().split("\n")
lb = open(B, encoding="utf-8").read().split("\n")
print("new lines:", len(la)-1 if la[-1]=="" else len(la))
print("bak lines:", len(lb)-1 if lb[-1]=="" else len(lb))
print("bak md5:", hashlib.md5(open(B,"rb").read()).hexdigest())
print("new md5:", hashlib.md5(open(A,"rb").read()).hexdigest())
diff = [i+1 for i,(x,y) in enumerate(zip(la,lb)) if x != y]
print("differing lines:", len(diff))
print("diff line numbers:", diff)
# key set unchanged
ka = [l.split(",")[0] for l in la if l.strip()]
kb = [l.split(",")[0] for l in lb if l.strip()]
print("keys identical:", ka == kb, len(ka))
# per-line column check on changed lines + no ascii comma in col 5/17
bad = []
for i in diff:
    c = la[i-1].split(",")
    if len(c) != 19: bad.append((i, "cols", len(c)))
    for ci in (5, 17):
        if "," in c[ci] or '"' in c[ci]: bad.append((i, ci, c[ci][:30]))
    if "概率" in c[4+1] + c[16]:
        bad.append((i, "prob-zh", c[16][:40]))
print("issues:", bad)
# 47 desc count
d = [l for l in la if l.startswith("xinMod_Ench_") and "Desc," in l]
print("desc rows:", len(d))
