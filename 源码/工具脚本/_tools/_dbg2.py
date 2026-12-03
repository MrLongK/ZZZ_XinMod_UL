
import difflib
BK = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\display_unify_20261112"
M  = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config"
a = open(BK + r"\item_modifiers.xml", encoding="utf-8-sig").read().split("\n")
b = open(M  + r"\item_modifiers.xml", encoding="utf-8-sig").read().split("\n")
print("lines:", len(a), len(b))
d = list(difflib.unified_diff(a, b, n=1, lineterm=""))
for ln in d[:24]:
    print(repr(ln)[:220])
print("hunks:", sum(1 for x in d if x.startswith("@@")))
