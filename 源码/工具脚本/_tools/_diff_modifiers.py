
import re, os, glob
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
CUR = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
def names(p):
    t = open(p, encoding="utf-8-sig", errors="replace").read()
    return set(re.findall(r'<item_modifier\s+name="([^"]+)"', t))
cur = names(CUR)
print("当前 item_modifier 数:", len(cur))
cands = glob.glob(W + r"\backups\display_unify_20261112\*.bak*") + glob.glob(W + r"\backups\**\item_modifiers.xml.bak*", recursive=True)
seen = set()
for p in sorted(set(cands)):
    if os.path.getsize(p) < 10000: continue
    n = names(p)
    if not n: continue
    gone = sorted(n - cur)
    print("\n[%s]  %d 个" % (os.path.basename(p), len(n)))
    if gone:
        print("   当前文件里没有的（可能被删）:", gone[:15])
    else:
        print("   与当前一致（无缺失）")
