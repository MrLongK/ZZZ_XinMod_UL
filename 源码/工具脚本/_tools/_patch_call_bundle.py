
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
old = '''    public static void Create()
    {
        GameObject go = new GameObject("XinScopeNVDriver");'''
new = '''    public static void Create()
    {
        TryLoadBundle();
        GameObject go = new GameObject("XinScopeNVDriver");'''
if old not in s:
    print('ANCHOR MISS'); raise SystemExit(1)
s = s.replace(old, new, 1)
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('call added')
