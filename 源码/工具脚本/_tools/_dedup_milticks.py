
import io, re
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
line = '    internal static int MilTicks = 6;               // 向下刻度的档数\n'
n = s.count(line)
print('occurrences:', n)
if n > 1:
    idx = s.find(line)
    s = s[:idx] + s[idx+len(line):]   # 删掉第一处（保留后面带注释说明的那处）
    print('removed one duplicate')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
