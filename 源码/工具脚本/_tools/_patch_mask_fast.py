
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
old = '''        for (int y = 0; y < h; y++)
        {
            float py = (y + 0.5f) * pxPerTexY;
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) * pxPerTexX;
                float dx = px - cx, dy = py - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / R;
                float a = Mathf.Clamp01((d - (1f - soft)) / soft) * dark;
                maskTex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        }
        maskTex.Apply();'''
new = '''        Color32[] px = new Color32[w * h];
        int i = 0;
        for (int y = 0; y < h; y++)
        {
            float py = (y + 0.5f) * pxPerTexY;
            for (int x = 0; x < w; x++)
            {
                float pxx = (x + 0.5f) * pxPerTexX;
                float dx = pxx - cx, dy = py - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / R;
                float a = Mathf.Clamp01((d - (1f - soft)) / soft) * dark;
                px[i++] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        maskTex.SetPixels32(px);
        maskTex.Apply();'''
if old not in s:
    print('ANCHOR MISS'); raise SystemExit(1)
s = s.replace(old, new)
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('optimized mask build')
