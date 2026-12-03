
import io, re
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()

# 1) 版本
s = s.replace('public const string Version = "1.5.0";', 'public const string Version = "1.6.0";')

# 2) 新增 UseAmbientLift 开关（默认关，避免与 XML 的 NightVision 双重抬亮导致白天过曝）
s = s.replace('    internal static bool HideWeaponModel = true;',
'''    internal static bool HideWeaponModel = true;
    internal static bool UseAmbientLift = false;   // 插件自己再抬一次环境光（默认关：XML 的 NightVision 已抬过一次，双开会白天过曝）''')
s = s.replace('                else if (k == "HideWeaponModel") HideWeaponModel = b;',
'''                else if (k == "HideWeaponModel") HideWeaponModel = b;
                else if (k == "UseAmbientLift") UseAmbientLift = b;''')

# 3) OnPreRender 里的 ambient 抬升受开关控制
s = s.replace('        if (ScopeNvDriver.NvActive && ApplyAmbient(true)) ambientApplied = true;',
              '        if (ScopeNvDriver.UseAmbientLift && ScopeNvDriver.NvActive && ApplyAmbient(true)) ambientApplied = true;')

# 4) 只在第一人称隐藏枪体
s = s.replace('            if (hide)\n            {\n                if (savedLayer < 0)',
'            if (hide)\n            {\n                if (p.bFirstPersonView == false) return;\n                if (savedLayer < 0)')

# 5) 删除 driver.OnGUI 与 EnsureMask，改由 ScopeMaskOverlay.OnPostRender 画（这样 HUD 不会被压暗）
start = s.find('    static Texture2D maskTex;')
end = s.find('    void EnsureApplier(EntityPlayerLocal player)')
if start < 0 or end < start:
    print('ANCHOR MISS mask', start, end); raise SystemExit(1)
newmask = '''    internal static Texture2D maskTex;
    static int maskSize;

    // 圆形镜片遮罩：运行时生成 512x512 带渐变 alpha 的黑贴图（圆内 alpha=0，圆外=OutsideDarkness）
    internal static void EnsureMask()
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

    // 在主相机 OnPostRender 阶段画（此时机画面已出、UI 还没画 ⇒ HUD 不会被打暗）
    internal static void DrawMask()
    {
        if (!MaskEnabled || !PipActive || OutsideDarkness <= 0f) return;
        EnsureMask();
        if (maskTex == null) return;
        float side = Screen.height * (CircleRadiusPct * 2f);
        if (side < 8f) return;
        Rect rc = new Rect((Screen.width - side) * 0.5f, (Screen.height - side) * 0.5f, side, side);
        GUI.color = Color.white;
        GUI.DrawTexture(rc, maskTex, ScaleMode.StretchToFill, true);
    }

'''
s = s[:start] + newmask + s[end:]

# 6) EnsureApplier 里给玩家相机挂 ScopeMaskOverlay
s = s.replace('''    void EnsureApplier(EntityPlayerLocal player)
    {
        Transform t = FindDeep(player.cameraTransform, "WeaponScopeCamera");''',
'''    void EnsureApplier(EntityPlayerLocal player)
    {
        if (player.cameraTransform != null && player.cameraTransform.GetComponent<ScopeMaskOverlay>() == null)
        {
            player.cameraTransform.gameObject.AddComponent<ScopeMaskOverlay>();
            Log.LogInfo("[" + ModTag + "] 已挂载圆形镜片遮罩到玩家相机");
        }
        Transform t = FindDeep(player.cameraTransform, "WeaponScopeCamera");''')

# 7) 追加 ScopeMaskOverlay 类
s = s.rstrip() + '''

// 挂在玩家主相机上：只在相机绘制完成后、UI 之前画圆形镜片遮罩，因此 HUD 亮度不受影响
public class ScopeMaskOverlay : MonoBehaviour
{
    void OnPostRender()
    {
        ScopeNvDriver.DrawMask();
    }
}
'''
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v1.6.0")
