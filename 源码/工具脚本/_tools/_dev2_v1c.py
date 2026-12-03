
import hashlib
A = r"E:/Steam/steamapps/common/7 Days to Die/Mods/ZZZ_XinMod_UL/Config/Localization.txt"
B = r"D:/我的资料/Agent工作区/七日杀MOD制作工作区/backups/snap_20261115_0017_tchinese_1c/ModConfig/Localization.txt"
la = open(A, encoding="utf-8").read().split("\n")
lb = open(B, encoding="utf-8").read().split("\n")
print("bak md5:", hashlib.md5(open(B,"rb").read()).hexdigest(), "lines", len(lb)-1)
print("new md5:", hashlib.md5(open(A,"rb").read()).hexdigest(), "lines", len(la)-1)
d = [i+1 for i,(x,y) in enumerate(zip(la,lb)) if x != y]
print("diff lines:", len(d), d)
only19 = []
for i in d:
    a = la[i-1].split(","); b = lb[i-1].split(",")
    cols = [j+1 for j in range(19) if a[j] != b[j]]
    only19.append((i, cols))
print("changed columns per line:", set(tuple(c) for _,c in only19))
# 只有第19列 = 索引18
print("all only col19:", all(c == [19] for _,c in only19))
print("keys same:", [l.split(",")[0] for l in la if l.strip()] == [l.split(",")[0] for l in lb if l.strip()])
