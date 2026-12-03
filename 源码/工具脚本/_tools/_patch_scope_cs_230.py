
import io, re
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "2.2.0";', 'public const string Version = "2.3.0";')

# ---------- 1) 用 GUI 绘制圆环替换 GL+材质版本（彻底摆脱 Shader.Find 依赖）----------
i = s.find('    // 圆形边界（细圆环）：不填色，只画一圈黑线，用来把"圆"显出来')
j = s.find('    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp')
if i < 0 or j < i:
    print('ANCHOR MISS ring'); raise SystemExit(1)
new_ring = '''    // 圆形边界（细圆环）：只画一圈线把"圆"显出来，圈外仍不填色。
    // 走 OnGUI + GUI.DrawTexture（GUI 自带着色器必存在）⇒ 不依赖 Shader.Find，任何构建都能画出来。
    static Texture2D ringTex;
    static int ringDiamPx, ringRimPx;

    internal static void EnsureRing()
    {
        int diam = Mathf.RoundToInt(2f * Mathf.Clamp(ActiveRadiusPct, 0.05f, 0.5f) * Screen.height / Screen.height * Screen.height * 0f + 2f * Mathf.Clamp(ActiveRadiusPct, 0.05f, 0.5f) * Screen.height);
        int rim = Mathf.Max(1, Mathf.RoundToInt(RimPx));
        if (ringTex != null && ringDiamPx == diam && ringRimPx == rim) return;
        int size = Mathf.Clamp(diam + rim * 2, 256, 2048);
        float half = size * 0.5f;
        float rimT = Mathf.Max(1f, rim * (size / (float)Mathf.Max(1, diam)));
        Color32[] px = new Color32[size * size];
        int idx = 0;
        for (int y = 0; y < size; y++)
        {
            float dy = y + 0.5f - half;
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = half;                     // 半径 = half（1 像素对应 diam/size）
                float a = Mathf.Abs(d - edge);
                byte alpha = (byte)(a <= rimT * 0.5f ? 255 : (a <= rimT * 0.5f + 1f ? 160 : 0));
                px[idx++] = new Color32(0, 0, 0, alpha);
            }
        }
        if (ringTex == null) ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        else if (ringTex.width != size) { UnityEngine.Object.Destroy(ringTex); ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false); }
        ringTex.wrapMode = TextureWrapMode.Clamp;
        ringTex.SetPixels32(px);
        ringTex.Apply();
        ringDiamPx = diam; ringRimPx = rim;
    }

    internal static void DrawRingGui()
    {
        if (!PipActive || RimPx <= 0f) return;
        EnsureRing();
        if (ringTex == null) return;
        float side = 2f * Mathf.Clamp(ActiveRadiusPct, 0.05f, 0.5f) * Screen.height + 2f * Mathf.Max(1f, RimPx);
        Rect r = new Rect((Screen.width - side) * 0.5f, (Screen.height - side) * 0.5f, side, side);
        int old = GUI.depth;
        GUI.depth = 100;
        GUI.color = Color.white;
        GUI.DrawTexture(r, ringTex, ScaleMode.StretchToFill, true);
        GUI.depth = old;
    }

'''
s = s[:i] + new_ring + s[j:]

# ---------- 2) PickCopyMaterial：把最可能存在的内置 shader 放前面，并记录实际用的是哪个 ----------
s = s.replace('        string[] names = { "Unlit/Texture", "Sprites/Default", "UI/Default", "Unlit/Transparent", "Unlit/Transparent Colored" };',
              '        // 顺序按"实际存在概率"排：uGUI 与 Sprite 几乎必然存在，其次 Unlit 系列\n        string[] names = { "UI/Default", "Sprites/Default", "Unlit/Texture", "Unlit/Transparent", "Unlit/Transparent Colored", "Hidden/Internal-Colored" };')

# ---------- 3) OnGUI 里画圆环 ----------
s = s.replace('''    void OnGUI()
    {
        ScopeNvDriver.DrawMask(false);
    }''', '''    void OnGUI()
    {
        ScopeNvDriver.DrawRingGui();   // 圆（细圆环）：零 shader 依赖
        ScopeNvDriver.DrawMask(false); // 圈外填充（OutsideDarkness=0 时跳过）+ 准星
    }''')

# ---------- 4) ScopeMaskOverlay 不再调 GL 版 DrawRing ----------
s = s.replace('''        ScopeNvDriver.DrawRing();      // 细圆环：把"圆"显出来（圈外不填色）
        ScopeNvDriver.DrawMask(true);  // 可选的圈外填充/准星路径''',
'''        ScopeNvDriver.DrawMask(true);  // 可选的圈外填充/准星路径（圆环走 OnGUI）''')

# ---------- 5) DriveNv：没有复制材质时不压全局夜视（宁可全屏夜视，也不能夜视消失）----------
s = s.replace('            bool insideMode = (NvInsideMask && VanillaNvMaterial() != null);',
'''            // 缺任何一个必要材质 ⇒ 圈内合成不可用 ⇒ 退回原版全屏夜视（保证"夜视"不消失）
            bool insideMode = (NvInsideMask && VanillaNvMaterial() != null && PickCopyMaterial() != null);''')

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched v2.3.0')
