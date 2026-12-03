
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
anchor = '    void EnsureApplier(EntityPlayerLocal player)'
add = '''    static Texture2D maskTex;
    static int maskSize;

    // \u4e09\u89d2\u6d32\u5f0f\u5f00\u955c\u906e\u7f69\uff1a\u5c4f\u5e55\u4e2d\u95f4\u4e00\u4e2a\u6b63\u5706\u5b54\uff08\u5706\u5185\u900f\u660e = \u770b\u5230\u4e3b\u76f8\u673a\u539f\u751f\u653e\u5927\u753b\u9762\uff09\uff0c
    // \u5706\u5916\u6309 OutsideDarkness \u538b\u6697/\u906e\u6321\u3002\u7531\u7a0b\u5e8f\u751f\u6210\u5e26\u6e10\u53d8 alpha \u7684\u8d34\u56fe\uff0c\u4e0d\u4f9d\u8d56\u4efb\u4f55\u81ea\u5b9a\u4e49 shader\u8d44\u4ea7\u3002
    void OnGUI()
    {
        if (!MaskEnabled || !PipActive || OutsideDarkness <= 0f) return;
        EnsureMask();
        if (maskTex == null) return;
        float side = Screen.height * (CircleRadiusPct * 2f);
        if (side < 8f) return;
        Rect rc = new Rect((Screen.width - side) * 0.5f, (Screen.height - side) * 0.5f, side, side);
        GUI.depth = -100;
        Graphics.DrawTexture(rc, maskTex);
    }

    static void EnsureMask()
    {
        const int size = 512;
        if (maskTex != null && maskSize == size) return;
        maskTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        maskTex.wrapMode = TextureWrapMode.Clamp;
        float r = size * 0.5f;
        float soft = Mathf.Max(0.001f, SoftEdge);
        float dark = Mathf.Clamp01(OutsideDarkness);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01((d - (1f - soft)) / soft) * dark;
                maskTex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        }
        maskTex.Apply();
        maskSize = size;
    }

'''
s = s.replace(anchor, add + anchor, 1)
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("onGUI added")
