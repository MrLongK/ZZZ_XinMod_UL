
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "2.1.0";', 'public const string Version = "2.2.0";')

# 1) 新增 RimPx 字段
s = s.replace('    internal static bool NvInsideMask = true;',
'''    internal static float RimPx = 3f;               // 圆形边界线宽（像素）；0 = 不画圆
    internal static bool NvInsideMask = true;''')

# 2) cfg 解析 RimPx
s = s.replace('                else if (k == "NvInsideMask") NvInsideMask = b;',
'''                else if (k == "NvInsideMask") NvInsideMask = b;
                else if (k == "RimPx") RimPx = ParseF(v, RimPx);''')

# 3) 新增：可用的"纯复制"材质（不依赖某个具体内置 shader 名）
s = s.replace('    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp',
'''    // 选一个可用的"纯复制"材质：优先常见内置 shader，都缺失时退回游戏自带 NightVision 的 shader（Intensity=0）
    static Material copyMat;
    static bool copyTried;
    internal static Material PickCopyMaterial()
    {
        if (copyMat != null) return copyMat;
        if (copyTried) return null;
        copyTried = true;
        string[] names = { "Unlit/Texture", "Sprites/Default", "UI/Default", "Unlit/Transparent", "Unlit/Transparent Colored" };
        for (int i = 0; i < names.Length; i++)
        {
            Shader sh = Shader.Find(names[i]);
            if (sh != null)
            {
                copyMat = new Material(sh);
                if (Log != null) Log.LogInfo("[XinScopeNV] 使用内置 shader: " + names[i]);
                return copyMat;
            }
        }
        Material nv = VanillaNvMaterial();
        if (nv != null && nv.shader != null)
        {
            copyMat = new Material(nv.shader);
            copyMat.SetFloat("Intensity", 0f);
            if (Log != null) Log.LogInfo("[XinScopeNV] 内置 shader 都缺失 ⇒ 用游戏自带 NightVision shader（Intensity=0 纯复制）");
            return copyMat;
        }
        if (Log != null) Log.LogWarning("[XinScopeNV] 找不到可用的复制材质：圆圈与圈内合成不可用");
        return null;
    }

    // 圆形边界（细圆环）：不填色，只画一圈黑线，用来把"圆"显出来
    internal static void DrawRing()
    {
        if (!PipActive || RimPx <= 0f) return;
        Material m = PickCopyMaterial();
        if (m == null) return;
        EnsureBlackTex();
        if (blackTex == null) return;
        m.mainTexture = blackTex;
        DrawAnnulus(m, ActiveRadiusPct, RimPx);
    }

    static void DrawAnnulus(Material m, float rPct, float thicknessPx)
    {
        const int SEG = 256;
        float h = Mathf.Max(1f, Screen.height), w = Mathf.Max(1f, Screen.width);
        float rY = Mathf.Clamp(rPct, 0.05f, 0.5f);
        float rX = rY * h / w;
        float tY = Mathf.Max(0.5f, thicknessPx) / h;
        float tX = tY * h / w;
        float cx = 0.5f, cy = 0.5f;
        GL.PushMatrix();
        GL.LoadOrtho();
        m.SetPass(0);
        GL.Begin(GL.TRIANGLES);
        for (int i = 0; i < SEG; i++)
        {
            float a0 = i * 2f * Mathf.PI / SEG;
            float a1 = (i + 1) * 2f * Mathf.PI / SEG;
            float ix0 = cx + Mathf.Cos(a0) * (rX - tX), iy0 = cy + Mathf.Sin(a0) * (rY - tY);
            float ix1 = cx + Mathf.Cos(a1) * (rX - tX), iy1 = cy + Mathf.Sin(a1) * (rY - tY);
            float ox0 = cx + Mathf.Cos(a0) * (rX + tX), oy0 = cy + Mathf.Sin(a0) * (rY + tY);
            float ox1 = cx + Mathf.Cos(a1) * (rX + tX), oy1 = cy + Mathf.Sin(a1) * (rY + tY);
            Vert(ix0, iy0); Vert(ox0, oy0); Vert(ox1, oy1);
            Vert(ix0, iy0); Vert(ox1, oy1); Vert(ix1, iy1);
        }
        GL.End();
        GL.PopMatrix();
    }

    static void Vert(float x, float y)
    {
        GL.TexCoord2(x, y);
        GL.Vertex3(x, y, 0f);
    }

    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp''')

# 4) ScopeMaskOverlay：额外画圆环
s = s.replace('''public class ScopeMaskOverlay : MonoBehaviour
{
    void OnPostRender()
    {
        ScopeNvDriver.DrawMask(true);
    }
}''', '''public class ScopeMaskOverlay : MonoBehaviour
{
    void OnPostRender()
    {
        ScopeNvDriver.DrawRing();      // 细圆环：把"圆"显出来（圈外不填色）
        ScopeNvDriver.DrawMask(true);  // 可选的圈外填充/准星路径
    }
}''')

# 5) 合成组件改用 PickCopyMaterial，并把 DrawFan 改成接收材质
s = s.replace('''    static Material fanMat;
    static bool fanTried;
''', '''''')
s = s.replace('''        if (!fanTried)
        {
            fanTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) fanMat = new Material(sh);
            if (ScopeNvDriver.Log != null)
                ScopeNvDriver.Log.LogInfo("[XinScopeNV] 圈内合成方式: " + (fanMat != null ? "GL 圆扇形 + 游戏自带 NV 材质" : "不可用（缺 Unlit/Transparent）"));
        }
        if (fanMat == null) { Graphics.Blit(src, dst); return; }''',
'''        Material fan = ScopeNvDriver.PickCopyMaterial();
        if (fan == null) { Graphics.Blit(src, dst); return; }''')
s = s.replace('''            fanMat.mainTexture = tmp;
            DrawFan();''', '''            fan.mainTexture = tmp;
            DrawFan(fan);''')
s = s.replace('    static void DrawFan()', '    static void DrawFan(Material fan)')
s = s.replace('        fanMat.SetPass(0);', '        fan.SetPass(0);')

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched v2.2.0')
