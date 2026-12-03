
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()

s = s.replace('public const string Version = "1.6.0";', 'public const string Version = "1.7.0";')

# 新增 cfg 字段
s = s.replace('    internal static bool UseAmbientLift = false;',
'''    internal static bool UseAmbientLift = false;
    internal static bool ReticleEnabled = true;     // 镜内十字标线 + 下坠刻度
    internal static int MilTicks = 6;               // 向下刻度的档数''')
s = s.replace('                else if (k == "UseAmbientLift") UseAmbientLift = b;',
'''                else if (k == "UseAmbientLift") UseAmbientLift = b;
                else if (k == "ReticleEnabled") ReticleEnabled = b;
                else if (k == "MilTicks") { try { MilTicks = int.Parse(v.Trim()); } catch { } }''')

# 用「全屏遮罩 + 正圆（按屏幕宽高比校正）」替换旧的方块式实现，并加准星
start = s.find('    internal static Texture2D maskTex;')
end = s.find('    void OnGUI()')
if start < 0 or end < start:
    print('ANCHOR MISS', start, end); raise SystemExit(1)

new_block = '''    internal static Texture2D maskTex;
    internal static Texture2D blackTex;
    static int maskW, maskH;
    static float maskRadiusPct, maskDark, maskSoft;

    // 全屏圆形遮罩：纹理按“屏幕像素/2”生成，并按屏幕宽高比校正，所以铺满全屏后仍是正圆。
    // 圆内 alpha=0（看到放大画面），圆外 alpha=OutsideDarkness（默认 1 = 全黑不可见）。
    internal static void EnsureMask()
    {
        int w = Mathf.Max(16, Screen.width / 2);
        int h = Mathf.Max(16, Screen.height / 2);
        if (maskTex != null && maskW == w && maskH == h && Mathf.Approximately(maskRadiusPct, CircleRadiusPct)
            && Mathf.Approximately(maskDark, OutsideDarkness) && Mathf.Approximately(maskSoft, SoftEdge))
            return;

        if (maskTex != null) { UnityEngine.Object.Destroy(maskTex); maskTex = null; }
        maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        maskTex.wrapMode = TextureWrapMode.Clamp;

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float R = Mathf.Max(8f, Screen.height * CircleRadiusPct);
        float pxPerTexX = (float)Screen.width / w;
        float pxPerTexY = (float)Screen.height / h;
        float soft = Mathf.Max(0.002f, SoftEdge);
        float dark = Mathf.Clamp01(OutsideDarkness);

        for (int y = 0; y < h; y++)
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
        maskTex.Apply();
        maskW = w; maskH = h; maskRadiusPct = CircleRadiusPct; maskDark = OutsideDarkness; maskSoft = SoftEdge;
    }

    internal static void EnsureBlackTex()
    {
        if (blackTex != null) return;
        blackTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        blackTex.SetPixel(0, 0, Color.black);
        blackTex.Apply();
    }

    // postRender=true：玩家相机 OnPostRender 阶段画（画面已出、UI 未画 ⇒ HUD 不受影响）
    internal static void DrawMask(bool postRender)
    {
        if (!MaskEnabled || !PipActive) return;
        if (!maskMatTried)
        {
            maskMatTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) maskMat = new Material(sh);
            if (Log != null) Log.LogInfo("[XinScopeNV] 遮罩绘制方式: " + (maskMat != null ? "PostRender(Unlit/Transparent)" : "OnGUI 回退"));
        }
        if (postRender == false && maskMat != null) return;

        if (maskMat != null) { if (postRender == false) return; }
        else if (postRender) return;

        EnsureMask();
        EnsureBlackTex();
        if (maskTex == null) return;

        Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
        if (maskMat != null)
        {
            maskMat.mainTexture = maskTex;
            Graphics.DrawTexture(full, maskTex, maskMat);
        }
        else
        {
            GUI.color = Color.white;
            GUI.DrawTexture(full, maskTex, ScaleMode.StretchToFill, true);
        }
        if (ReticleEnabled) DrawReticle();
    }

    // 镜内准星：水平/垂直两条基准线 + 中心向下的等距刻度（下坠刻度），全部限制在圆内
    static void DrawReticle()
    {
        float R = Mathf.Max(8f, Screen.height * CircleRadiusPct);
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float t = Mathf.Max(1f, Screen.height / 720f);
        DrawLine(new Rect(cx - R, cy - t * 0.5f, R * 2f, t));
        DrawLine(new Rect(cx - t * 0.5f, cy - R, t, R * 2f));
        int ticks = Mathf.Clamp(MilTicks, 1, 20);
        float step = R / (ticks + 1f);
        float halfW = Mathf.Max(t, R * 0.05f);
        for (int i = 1; i <= ticks; i++)
        {
            float y = cy + step * i;
            DrawLine(new Rect(cx - halfW, y - t * 0.5f, halfW * 2f, t));
        }
        DrawLine(new Rect(cx - t * 1.5f, cy - t * 1.5f, t * 3f, t * 3f));
    }

    static void DrawLine(Rect r)
    {
        EnsureBlackTex();
        if (maskMat != null)
        {
            maskMat.mainTexture = blackTex;
            Graphics.DrawTexture(r, blackTex, maskMat);
        }
        else
        {
            GUI.color = Color.black;
            GUI.DrawTexture(r, blackTex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
    }

'''
s = s[:start] + new_block + s[end:]
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v1.7.0")
