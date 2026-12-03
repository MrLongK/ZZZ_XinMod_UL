
import io
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
lines = io.open(TARGET, encoding='utf-8').read().split('\n')
out, i, removed = [], 0, 0
while i < len(lines):
    if lines[i].lstrip().startswith('<!-- 2026-11-09') and any('做差异' in lines[j] for j in range(i, min(i+4, len(lines)))):
        j = i
        while j < len(lines) and '-->' not in lines[j]:
            j += 1
        removed += (j - i + 1)
        i = j + 1
        continue
    out.append(lines[i]); i += 1
io.open(TARGET, 'w', encoding='utf-8', newline='').write('\n'.join(out))
print('removed lines:', removed)
import xml.etree.ElementTree as ET
ET.parse(TARGET); print('well-formed ok')
