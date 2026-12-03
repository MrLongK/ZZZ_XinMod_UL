
# -*- coding: utf-8 -*-
"""把「整条重写枪械 Tags」的 setattribute 改成「只追加所需标签」的 csv add。
根因：整条覆盖会把 UL 写在这把枪上的 pipScope / mods* / customLightBeam 等标签一起抹掉，
      原版瞄具的 PIP 画中画链路全靠这些标签，抹掉后开镜只剩裸相机与镜体模型。
"""
import re, sys, io, os

TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\items.xml"
DRY = "--apply" not in sys.argv

pat = re.compile(
    r'<setattribute\s+xpath="(/items/item\[@name=\'([^\']+)\'\]/property\[@name=\'Tags\'\]/?)"\s+name="value"\s*>(.*?)</setattribute>',
    re.S)

src = io.open(TARGET, encoding='utf-8').read()
matches = list(pat.finditer(src))
print("matched setattribute-Tags blocks:", len(matches))
bad = []
for m in matches:
    gun, val = m.group(2), m.group(3)
    if 'doubleTapCapable' not in val:
        bad.append(gun)
print("blocks whose value lacks doubleTapCapable:", bad)

def rep(m):
    gun = m.group(2)
    return ('<csv xpath="/items/item[@name=\'%s\']/property[@name=\'Tags\']/@value" op="add">doubleTapCapable</csv>' % gun)

new = pat.sub(rep, src)
print("remaining setattribute-Tags blocks:", len(pat.findall(new)))
if DRY:
    print("DRY-RUN ok, no write. sample:")
    for m in matches[:2]:
        print("  was:", (m.group(0)[:150]))
    print("  now:", rep(matches[0]))
else:
    io.open(TARGET, 'w', encoding='utf-8', newline='').write(new)
    print("WRITE done, bytes:", len(new))
