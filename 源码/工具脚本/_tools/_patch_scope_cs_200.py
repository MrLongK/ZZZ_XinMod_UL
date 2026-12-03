
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "1.9.0";', 'public const string Version = "2.0.0";')

# 1) 驱动类新增：取游戏自带 NightVision 材质（零 shader 方案的核心）
s = s.replace('    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp',
'''    // 取游戏自带的 NightVision 屏幕效果材质（Resources/ScreenEffects/*，与引擎同源，无需自建 shader）
    static Material vanillaNvMat;
    static bool vanillaNvTried;
    internal static Material VanillaNvMaterial()
    {
        if (vanillaNvMat != null) return vanillaNvMat;
        if (vanillaNvTried) return null;
        vanillaNvTried = true;
        try
        {
            Material[] all = Resources.LoadAll<Material>("ScreenEffects/");
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "NightVision")
                {
                    vanillaNvMat = UnityEngine.Object.Instantiate(all[i]);
                    Log.LogInfo("[" + ModTag + "] 已取用游戏自带 NightVision 材质（圈内合成用）");
                    return vanillaNvMat;
                }
            }
            Log.LogWarning("[" + ModTag + "] 未找到 ScreenEffects/NightVision 材质，圈内夜视不可用");
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 取材质失败: " + e.Message); }
        return null;
    }

    // 纯圆形遮罩（alpha=1 表示圈内），供着色器做 lerp''', 1)

# 2) 用「游戏自带 NV 材质 + GL 圆形扇面」替换整段 ScopeNvComposite
start = s.find('// 玩家相机上的合成组件')
end = len(s)
if start < 0:
    print('ANCHOR MISS composite'); raise SystemExit(1)
new_cls = '''// 玩家相机上的合成组件：圈内用「游戏自带的 NightVision 材质」画一遍，然后用 128 段圆扇形
// 只把圆内的那一份贴回屏幕（圈外保持原画面）。全程只用引擎内置 shader（Unlit/Transparent），
// 不需要 Unity 编辑器、不需要自定义 shader 资产。
public class ScopeNvComposite : MonoBehaviour
{
    static Material fanMat;
    static bool fanTried;

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (!ScopeNvDriver.NvActive || !ScopeNvDriver.NvInsideMask)
        {
            Graphics.Blit(src, dst);
            return;
        }
        Material nv = ScopeNvDriver.VanillaNvMaterial();
        if (nv == null) { Graphics.Blit(src, dst); return; }
        if (!fanTried)
        {
            fanTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) fanMat = new Material(sh);
            if (ScopeNvDriver.Log != null)
                ScopeNvDriver.Log.LogInfo("[XinScopeNV] 圈内合成方式: " + (fanMat != null ? "GL 圆扇形 + 游戏自带 NV 材质" : "不可用（缺 Unlit/Transparent）"));
        }
        if (fanMat == null) { Graphics.Blit(src, dst); return; }

        RenderTexture tmp = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
        try
        {
            nv.SetFloat("Intensity", 1f);
            Graphics.Blit(src, tmp, nv);          // 圈内那份：夜视
            Graphics.Blit(src, dst);              // 圈外：原画面
            Graphics.SetRenderTarget(dst);
            fanMat.mainTexture = tmp;
            DrawFan();
        }
        finally
        {
            if (tmp != null) { RenderTexture.ReleaseTemporary(tmp); }
        }
    }

    // 128 段圆扇：在 LoadOrtho 的 0..1 屏幕坐标里画，UV 直接用屏幕坐标 ⇒ 与圈内画面完全对齐
    static void DrawFan()
    {
        const int SEG = 128;
        float rY = Mathf.Clamp(ScopeNvDriver.ActiveRadiusPct, 0.05f, 0.5f);
        float rX = rY * (float)Screen.height / Mathf.Max(1f, Screen.width);
        float cx = 0.5f, cy = 0.5f;
        GL.PushMatrix();
        GL.LoadOrtho();
        fanMat.SetPass(0);
        GL.Begin(GL.TRIANGLEFAN);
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
        GL.End();
        GL.PopMatrix();
    }
}
'''
s = s[:start] + new_cls
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v2.0.0")
