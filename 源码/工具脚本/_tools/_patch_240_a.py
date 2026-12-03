
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "2.3.0";', 'public const string Version = "2.4.0";')

# ---- 1) 新增观感参数 ----
s = s.replace('    internal static float RimPx = 3f;               // 圆形边界线宽（像素）；0 = 不画圆',
'''    internal static float RimPx = 3f;               // 圆形边界线宽（像素）；0 = 不画圆
    // 夜视观感参数（全部可在 cfg 里调，不需要重编译）
    internal static float NvIntensity = 1.00f;      // 原版夜视材质强度：0.2~2.0，越大越亮
    internal static float NvTintR = 0.55f;          // 叠色（圈内）：灰 0.55/0.55/0.55 = 中性灰；偏绿 G 调高
    internal static float NvTintG = 0.58f;
    internal static float NvTintB = 0.55f;
    internal static float NvTintAlpha = 0.15f;      // 叠色不透明度 0~1；0=不叠色
    internal static int NvFogClear = 1;             // 透雾：0=不动 1=雾减弱一半 2=开镜期间关闭雾''')

# ---- 2) cfg 解析 ----
s = s.replace('                else if (k == "RimPx") RimPx = ParseF(v, RimPx);',
'''                else if (k == "RimPx") RimPx = ParseF(v, RimPx);
                else if (k == "NvIntensity") NvIntensity = ParseF(v, NvIntensity);
                else if (k == "NvTintR") NvTintR = ParseF(v, NvTintR);
                else if (k == "NvTintG") NvTintG = ParseF(v, NvTintG);
                else if (k == "NvTintB") NvTintB = ParseF(v, NvTintB);
                else if (k == "NvTintAlpha") NvTintAlpha = ParseF(v, NvTintAlpha);
                else if (k == "NvFogClear") NvFogClear = Mathf.RoundToInt(ParseF(v, NvFogClear));''')

# ---- 3) 新增：alpha 混合材质、叠色贴图 ----
s = s.replace('    // 圆形边界（细圆环）：只画一圈线把"圆"显出来，圈外仍不填色。',
'''    // 需要 alpha 混合的材质（叠色/降饱和用）：优先 UI/Default、Sprites/Default 这类必然存在的透明 shader
    static Material blendMat;
    static bool blendTried;
    internal static Material PickBlendMaterial()
    {
        if (blendMat != null) return blendMat;
        if (blendTried) return null;
        blendTried = true;
        string[] names = { "UI/Default", "Sprites/Default", "Unlit/Transparent", "Unlit/Transparent Colored" };
        for (int i = 0; i < names.Length; i++)
        {
            Shader sh = Shader.Find(names[i]);
            if (sh != null)
            {
                blendMat = new Material(sh);
                if (Log != null) Log.LogInfo("[XinScopeNV] 叠色用 shader: " + names[i]);
                return blendMat;
            }
        }
        if (Log != null) Log.LogWarning("[XinScopeNV] 无 alpha 混合 shader ⇒ 叠色（偏灰/色调）不可用，只保留提亮");
        return null;
    }

    static Texture2D tintTex;
    static float tintR = -1f, tintG = -1f, tintB = -1f, tintA = -1f;
    internal static Texture2D TintTexture()
    {
        if (tintTex != null && tintR == NvTintR && tintG == NvTintG && tintB == NvTintB && tintA == NvTintAlpha) return tintTex;
        if (tintTex == null) tintTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tintTex.wrapMode = TextureWrapMode.Clamp;
        Color32 c = new Color32(
            (byte)Mathf.Clamp(NvTintR * 255f, 0f, 255f),
            (byte)Mathf.Clamp(NvTintG * 255f, 0f, 255f),
            (byte)Mathf.Clamp(NvTintB * 255f, 0f, 255f),
            (byte)Mathf.Clamp(NvTintAlpha * 255f, 0f, 255f));
        tintTex.SetPixels32(new Color32[] { c, c, c, c });
        tintTex.Apply();
        tintR = NvTintR; tintG = NvTintG; tintB = NvTintB; tintA = NvTintAlpha;
        return tintTex;
    }

    // 圆形边界（细圆环）：只画一圈线把"圆"显出来，圈外仍不填色。''')

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('part1 ok')
