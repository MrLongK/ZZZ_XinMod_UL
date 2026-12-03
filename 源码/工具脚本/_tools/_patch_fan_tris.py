
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
old = '''        GL.Begin(GL.TRIANGLEFAN);
        GL.TexCoord2(cx, cy);
        GL.Vertex3(cx, cy, 0f);
        for (int i = 0; i <= SEG; i++)
        {
            float a = (i * 2f * Mathf.PI) / SEG;
            float x = cx + Mathf.Cos(a) * rX;
            float y = cy + Mathf.Sin(a) * rY;
            GL.TexCoord2(x, y);
            GL.Vertex3(x, y, 0f);
        }
        GL.End();'''
new = '''        // Unity 2022 的 GL 只支持 TRIANGLES（TRIANGLEFAN 已移除）⇒ 手工展开成逐三角形
        GL.Begin(GL.TRIANGLES);
        for (int i = 0; i < SEG; i++)
        {
            float a0 = (i * 2f * Mathf.PI) / SEG;
            float a1 = ((i + 1) * 2f * Mathf.PI) / SEG;
            float x0 = cx + Mathf.Cos(a0) * rX, y0 = cy + Mathf.Sin(a0) * rY;
            float x1 = cx + Mathf.Cos(a1) * rX, y1 = cy + Mathf.Sin(a1) * rY;
            GL.TexCoord2(cx, cy); GL.Vertex3(cx, cy, 0f);
            GL.TexCoord2(x0, y0); GL.Vertex3(x0, y0, 0f);
            GL.TexCoord2(x1, y1); GL.Vertex3(x1, y1, 0f);
        }
        GL.End();'''
if old not in s:
    print('ANCHOR MISS'); raise SystemExit(1)
s = s.replace(old, new)
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('fan replaced with triangles')
