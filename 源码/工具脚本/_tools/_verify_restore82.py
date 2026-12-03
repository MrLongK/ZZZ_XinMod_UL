
import re
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
OLD82 = W + r"\backups\modguard_20261111\item_modifiers.xml.bak_before_modguard"
CUR63 = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
def blocks(p):
    t = open(p, encoding="utf-8-sig", errors="replace").read()
    out = {}
    for m in re.finditer(r'<item_modifier\s+name="([^"]+)"[^>]*>.*?</item_modifier>', t, re.S):
        out[m.group(1)] = m.group(0)
    return out
a, b = blocks(OLD82), blocks(CUR63)
print("82 版块数:", len(a), "| 当前块数:", len(b))
only_old = sorted(set(a) - set(b))
shared = sorted(set(a) & set(b))
diff = [n for n in shared if a[n] != b[n]]
print("仅在 82 版里的（被删掉的）:", len(only_old), only_old[:20])
print("共有块中内容不同的:", len(diff), diff[:10])
