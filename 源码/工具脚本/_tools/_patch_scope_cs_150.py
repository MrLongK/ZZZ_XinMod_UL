
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "1.4.0";', 'public const string Version = "1.5.0";')

start = s.find("    static void SetWeaponHidden(EntityPlayerLocal p, bool hide)")
end = s.find("    // 镜片叠加层：非夜视镜隐藏，夜视镜保留")
if start < 0 or end < start:
    print("ANCHOR MISS", start, end); raise SystemExit(1)

new = '''    static int savedCulling = 0;
    static bool camMasked = false;

    // 开镜隐藏枪体/镜体：光切 layer 10 不够，主相机的 cullingMask 仍包含 layer 10，
    // 所以还要把 1<<10 从主相机遮罩里摘掉（原版 Zoom_overlay 分支就是这么做的），收镜时恢复。
    static void SetWeaponHidden(EntityPlayerLocal p, bool hide)
    {
        if (!HideWeaponModel || p == null) return;
        try
        {
            Camera c = p.cameraTransform == null ? null : p.cameraTransform.GetComponent<Camera>();
            if (hide)
            {
                if (savedLayer < 0) { savedLayer = p.GetModelLayer(); p.SetModelLayer(10, false, null); }
                if (c != null && !camMasked) { savedCulling = c.cullingMask; c.cullingMask &= ~(1 << 10); camMasked = true; }
            }
            else
            {
                if (camMasked && c != null) { c.cullingMask = savedCulling; camMasked = false; }
                if (savedLayer >= 0) { p.SetModelLayer(savedLayer, false, null); savedLayer = -1; }
            }
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 切换模型层失败: " + e.Message); }
    }

'''
s = s[:start] + new + s[end:]
s = s.replace("        GUI.depth = -100;\n        Graphics.DrawTexture(rc, maskTex);",
              "        GUI.depth = -100;\n        GUI.color = Color.white;\n        GUI.DrawTexture(rc, maskTex, ScaleMode.StretchToFill, true);")
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v1.5.0 ok")
