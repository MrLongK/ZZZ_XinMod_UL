
import io, csv
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\docs\瞄具系统\2026-11-09_瞄具全适配矩阵.csv"
rows = list(csv.DictReader(io.open(p, encoding='utf-8')))
cols = [c for c in rows[0].keys() if c.startswith('modGunXin')]
for c in cols:
    ok = [r['gun'] for r in rows if r[c].startswith('PIP正常')]
    off = [r['gun'] for r in rows if '专属偏移' in r[c] and r[c].startswith('PIP')]
    red = [r['gun'] for r in rows if r[c].startswith('无PIP')]
    no = [r['gun'] for r in rows if r[c].startswith('不可装')]
    print('%s\n  PIP正常(%d): %s\n  红点or无PIP(%d)\n  不可装(%d): %s' % (c, len(ok), ', '.join(ok), len(red), len(no), ', '.join(no)))
