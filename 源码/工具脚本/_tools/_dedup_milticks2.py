
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
lines = io.open(p, encoding='utf-8').read().split('\n')
out = []
seen = False
for i, l in enumerate(lines, 1):
    if l.strip().startswith('internal static int MilTicks = 6;'):
        if seen:
            print('drop duplicate at line', i)
            continue
        seen = True
    out.append(l)
io.open(p, 'w', encoding='utf-8', newline='').write('\n'.join(out))
print('done')
