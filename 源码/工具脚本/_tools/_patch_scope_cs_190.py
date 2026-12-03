
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "1.8.0";', 'public const string Version = "1.9.0";')

# 字段
s = s.replace('    internal static int MilTicks = 6;',
'''    internal static bool NvInsideMask = true;      // 有合成材质时：夜视只在圈内（屏幕近似），否则退回原版全屏夜视
    internal static Material NvCompositeMaterial;  // 来自 XinScopeNV.unity3d 里的 Xin/ScopeNvComposite
    static bool bundleTried;
    static Texture2D circleMaskTex;

    internal static int MilTicks = 6;''', 1)

# cfg 解析
s = s.replace('                else if (k == "ReticleEnabled") ReticleEnabled = b;',
'''                else if (k == "ReticleEnabled") ReticleEnabled = b;
                else if (k == "NvInsideMask") NvInsideMask = b;''')

# 创建时尝试加载 bundle（有就用圈内近似，没有就退回原版全屏夜视）
s = s.replace('    public static void Create()',
'''    // 尝试加载 Mods\ZZZ_XinMod_UL\XinScopeNV.unity3d 里的 Xin/ScopeNvComposite 着色器
    internal static void TryLoadBundle()
    {
        if (bundleTried) return;
        bundleTried = true;
        try
        {
            string path = Path.Combine(Paths.GameRootPath, "Mods", "ZZZ_XinMod_UL", "XinScopeNV.unity3d");
            if (!File.Exists(path))
            {
                Log.LogInfo("[" + ModTag + "] 未找到 XinScopeNV.unity3d ⇒ 夜视退回原版全屏模式");
                return;
            }
            AssetBundle ab = AssetBundle.LoadFromFile(path);
            if (ab == null) { Log.LogWarning("[" + ModTag + "] unity3d 加载失败 ⇒ 夜视退回全屏模式"); return; }
            Shader sh = ab.LoadAsset<Shader>("XinScopeNvComposite");
            if (sh == null) { Log.LogWarning("[" + ModTag + "] unity3d 里没有 XinScopeNvComposite ⇒ 退回全屏模式"); return; }
            NvCompositeMaterial = new Material(sh);
            Log.LogInfo("[" + ModTag + "] 已加载圈内夜视合成材质（单相机屏幕近似）");
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 加载 unity3d 失败: " + e.Message); }
    }

    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp
    internal static Texture2D CircleMaskTexture()
    {
        const int size = 512;
        if (circleMaskTex != null) return circleMaskTex;
        circleMaskTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        circleMaskTex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[size * size];
        float r = size * 0.5f;
        float soft = Mathf.Max(0.002f, SoftEdge);
        int i = 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float inside = 1f - Mathf.Clamp01((d - (1f - soft)) / soft);
                px[i++] = new Color32(255, 255, 255, (byte)(inside * 255f));
            }
        }
        circleMaskTex.SetPixels32(px);
        circleMaskTex.Apply();
        return circleMaskTex;
    }

    public static void Create()''', 1)

# 状态机：驱动夜视（圈内近似 / 原版全屏）
s = s.replace('        NvActive = aiming && nvScope;\n        PipActive = aiming && pipScope;',
'''        NvActive = aiming && nvScope;
        PipActive = aiming && pipScope;
        if (NvActive != lastNvState)
        {
            lastNvState = NvActive;
            DriveNv(player, NvActive);
        }''')
s = s.replace('    static int lastState = -1;', '    static int lastState = -1;\n    static bool lastNvState;')

# DriveNv 方法
s = s.replace('    void EnsureApplier(EntityPlayerLocal player)',
'''    // 有合成材质且启用 NvInsideMask：全局屏幕效果置 0，夜视只由 ScopeNvComposite 在圈内做；
    // 否则调用游戏原版夜视（全屏），保证没有 unity3d 时行为与之前一致。
    static void DriveNv(EntityPlayerLocal p, bool on)
    {
        if (p == null || p.ScreenEffectManager == null) return;
        try
        {
            bool insideMode = (NvCompositeMaterial != null && NvInsideMask);
            float v = (insideMode || !on) ? 0f : 1f;
            p.ScreenEffectManager.SetScreenEffect("NightVision", v, 0f);
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 夜视切换失败: " + e.Message); }
    }

    void EnsureApplier(EntityPlayerLocal player)''', 1)

# 挂合成组件到玩家相机
s = s.replace('            Log.LogInfo("[" + ModTag + "] 已挂载圆形镜片遮罩到玩家相机");',
'''            Log.LogInfo("[" + ModTag + "] 已挂载圆形镜片遮罩到玩家相机");
        }
        if (player.cameraTransform != null && player.cameraTransform.GetComponent<ScopeNvComposite>() == null)
        {
            player.cameraTransform.gameObject.AddComponent<ScopeNvComposite>();''')

# 追加 ScopeNvComposite 类
s = s.rstrip() + '''

// 玩家相机上的合成组件：圈内套用屏幕空间夜视近似（需要 unity3d 里的 Xin/ScopeNvComposite）
public class ScopeNvComposite : MonoBehaviour
{
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        Material m = ScopeNvDriver.NvCompositeMaterial;
        if (m != null && ScopeNvDriver.NvInsideMask && ScopeNvDriver.NvActive)
        {
            m.SetTexture("_MaskTex", ScopeNvDriver.CircleMaskTexture());
            Graphics.Blit(src, dst, m);
        }
        else
        {
            Graphics.Blit(src, dst);
        }
    }
}
'''
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v1.9.0")
