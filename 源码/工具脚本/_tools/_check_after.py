
import io, os, xml.etree.ElementTree as ET, difflib
GAME = r"E:\Steam\steamapps\common\7 Days To Die"
A = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\Config\items.xml")
B = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml")
for p in (A, B):
    try:
        ET.parse(p); print('WELL-FORMED:', os.path.basename(p))
    except Exception as e:
        print('PARSE FAIL:', os.path.basename(p), e)
md = io.open(r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\docs\瞄具系统\2026-11-09_瞄具全适配矩阵.md", encoding='utf-8').read().split('\n')
print('--- md lines:', len(md))
print('\n'.join(md[:8]))
print('...')
print('\n'.join([l for l in md if l.startswith('| gunRifleT3SniperRifle') or l.startswith('| ulmGunKineticSniperRifleSRD63') or l.startswith('| gunShotgunT1DoubleBarrel')]))
print('...')
print('\n'.join(md[-14:]))
