import io, sys
P = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\Localization.txt"
NEW = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\_tools\_loc_bounty2.txt"
raw = io.open(P, "rb").read().decode("utf-8")
lines = raw.split("\r\n")
new_rows = {}
for r in io.open(NEW, "rb").read().decode("utf-8").split("\r\n"):
    if r.strip():
        new_rows[r.split(",")[0]] = r
replaced = []
for i, ln in enumerate(lines):
    k = ln.split(",")[0]
    if k in new_rows:
        lines[i] = new_rows[k]
        replaced.append(k)
io.open(P, "wb").write(("\r\n".join(lines)).encode("utf-8"))
print("replaced:", replaced)
print("counts:", {k: (len(r.split(",")) == 19) for k, r in new_rows.items()})
