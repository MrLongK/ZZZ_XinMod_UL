
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()

# 1) 版本
s = s.replace('public const string Version = "1.3.0";', 'public const string Version = "1.4.0";')

# 2) 新增 cfg 字段
s = s.replace(
'    internal static bool DisablePlayerOcclusion = true; // \u5173\u4e3b\u76f8\u673a Umbra\uff1a\u9632\u6b62\u73a9\u5bb6\u81ea\u5efa\u7ed3\u6784\u88ab\u8bef\u5254\u9664\uff08\u65b9\u5757\u6574\u5757\u6d88\u5931/\u770b\u7a7f\uff09',
'''    internal static bool DisablePlayerOcclusion = true; // \u5173\u4e3b\u76f8\u673a Umbra\uff1a\u9632\u6b62\u73a9\u5bb6\u81ea\u5efa\u7ed3\u6784\u88ab\u8bef\u5254\u9664\uff08\u65b9\u5757\u6574\u5757\u6d88\u5931/\u770b\u7a7f\uff09

    // 2026-11-09\uff1a\u4e0d\u518d\u7528 UL \u7684\u753b\u4e2d\u753b\u5f00\u955c\uff0c\u53ea\u501f\u5b83\u7684\u7738\u5177\u6a21\u578b\uff1b\u5f00\u955c\u753b\u9762\u6539\u4e3a\u300c\u4e3b\u76f8\u673a\u539f\u751f FOV \u653e\u5927 + \u81ea\u7ed8\u5706\u5f62\u955c\u7247\u906e\u7f69\u300d\u3002
    internal static bool MaskEnabled = true;          // \u5706\u5f62\u906e\u7f69\u603b\u5f00\u5173
    internal static float CircleRadiusPct = 0.36f;    // \u5706\u76d8\u534a\u5f84 = \u5c4f\u5e55\u9ad8\u5ea6\u7684\u767e\u5206\u6bd4
    internal static float OutsideDarkness = 0.9f;     // \u5708\u5916\u538b\u6697\u5f3a\u5ea6 0..1\uff080=\u4e0d\u538b\u6697\uff0c\u7eaf\u5706\u5f62\u5e72\u51c0\u89c6\u91ce\uff09
    internal static float SoftEdge = 0.05f;           // \u5706\u8fb9\u6e10\u53d8\u5bbd\u5ea6\uff08\u5360\u534a\u5f84\u6bd4\u4f8b\uff09
    internal static bool HideWeaponModel = true;      // \u5f00\u955c\u65f6\u628a\u7b2c\u4e09\u4eba\u79f0\u6b66\u5668\u6a21\u578b\u9690\u85cf\uff08layer 10\uff09\uff0c\u907f\u5f00\u6863\u4f4f\u955c\u7247''')

# 3) LoadConfig \u52a0\u6d6e\u70b9\u89e3\u6790
s = s.replace(
'                else if (k == "DisablePlayerOcclusion") DisablePlayerOcclusion = b;',
'''                else if (k == "DisablePlayerOcclusion") DisablePlayerOcclusion = b;
                else if (k == "MaskEnabled") MaskEnabled = b;
                else if (k == "HideWeaponModel") HideWeaponModel = b;
                else if (k == "CircleRadiusPct") CircleRadiusPct = ParseF(v, CircleRadiusPct);
                else if (k == "OutsideDarkness") OutsideDarkness = ParseF(v, OutsideDarkness);
                else if (k == "SoftEdge") SoftEdge = ParseF(v, SoftEdge);''')

# 4) ParseF \u5de5\u5177
s = s.replace('    public static void Create()',
'''    internal static float ParseF(string v, float def)
    {
        try { return float.Parse(v.Trim()); } catch { return def; }
    }

    public static void Create()''')

# 5) Update \u4e2d\u52a0\uff1a\u6b66\u5668\u6a21\u578b\u9690\u85cf
s = s.replace('        if (applier != null && PipActive) ToggleGlass(player);',
'''        SetWeaponHidden(player, PipActive);

        if (applier != null && PipActive) ToggleGlass(player);''')

# 6) \u65b0\u589e\u65b9\u6cd5\uff1a\u6a21\u578b\u9690\u85cf + \u5706\u5f62\u906e\u7f69
s = s.replace('    // \u955c\u7247\u53e0\u52a0\u5c42\uff1a\u975e\u591c\u89c6\u955c\u9690\u85cf\uff0c\u591c\u89c6\u955c\u4fdd\u7559',
'''    static int savedLayer = -1;

    // \u5f00\u955c\u65f6\u628a\u6b66\u5668\u6a21\u578b\u5207\u5230 layer 10\uff08\u4e3b\u76f8\u673a\u4e0d\u6e32\u67d3\u8be5\u5c42\uff09\uff0c\u6536\u955c\u6062\u590d
    // \uff08\u8fd9\u672c\u6765\u662f\u539f\u7248 Zoom_overlay \u5206\u652f\u5e72\u7684\u4e8b\uff1b\u6211\u4eec\u628a Zoom_overlay \u53bb\u6389\u540e\u7531\u63d2\u4ef6\u81ea\u5df1\u505a\uff09
    static void SetWeaponHidden(EntityPlayerLocal p, bool hide)
    {
        if (!HideWeaponModel || p == null) return;
        try
        {
            if (hide)
            {
                if (savedLayer < 0) { savedLayer = p.GetModelLayer(); p.SetModelLayer(10, false, null); }
            }
            else if (savedLayer >= 0)
            {
                p.SetModelLayer(savedLayer, false, null);
                savedLayer = -1;
            }
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 切换模型层失败: " + e.Message); }
    }

    // \u955c\u7247\u53e0\u52a0\u5c42\uff1a\u975e\u591c\u89c6\u955c\u9690\u85cf\uff0c\u591c\u89c6\u955c\u4fdd\u7559''')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched cs")
