
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('    internal static Texture2D maskTex;\n    internal static Texture2D blackTex;',
              '    static Material maskMat;\n    static bool maskMatTried;\n    internal static Texture2D maskTex;\n    internal static Texture2D blackTex;', 1)
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('declared maskMat')
