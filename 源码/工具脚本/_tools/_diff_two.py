
import io, difflib, xml.etree.ElementTree as ET
GAME = r"E:\Steam\steamapps\common\7 Days To Die"
def textlines(p, name):
    txt = io.open(p, encoding='utf-8').read()
    s = txt.find('<item_modifier name="%s"' % name)
    e = txt.find('</item_modifier>', s)
    return txt[s:e].split('\n')
for name in ['modGunXinMarksmanBarrel','modGunXinDoubleStackMag']:
    a = textlines(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\item_modifiers.xml.bak_20261109_scope", name)
    b = textlines(GAME + r"\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml", name)
    print('='*60, name)
    for l in list(difflib.unified_diff(a, b, lineterm='', n=1))[:40]:
        print(l[:160])
