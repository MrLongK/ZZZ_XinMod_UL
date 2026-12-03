
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()

# DrawMask 增加 postRender 分支与材质兜底
old_draw = '''    // 在主相机 OnPostRender 阶段画（此时机画面已出、UI 还没画 ⇒ HUD 不会被打暗）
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
new_draw = '''    static Material maskMat;
    static bool maskMatTried;
    static bool drawPathLogged;

    // postRender=true：在玩家相机 OnPostRender 里画（画面已出、UI 未画 ⇒ HUD 不受影响）；
    // 需要带 alpha 混合的材质，所以优先用 Unlit/Transparent；若该 shader 不可用则回退到 OnGUI 画，
    // 回退时遮罩会盖住 HUD（这是已知代价），日志会打出来，便于排查。
    internal static void DrawMask(bool postRender)
    {
        if (!MaskEnabled || !PipActive || OutsideDarkness <= 0f) return;
        if (!maskMatTried)
        {
            maskMatTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) maskMat = new Material(sh);
            if (maskMat != null) maskMat.SetTexture("_MainTex", maskTex);
            if (Log != null) Log.LogInfo("[XinScopeNV] 遮罩绘制方式: " + (maskMat != null ? "PostRender(Unlit/Transparent)" : "OnGUI 回退"));
        }
        EnsureMask();
        if (maskTex == null) return;
        float side = Screen.height * (CircleRadiusPct * 2f);
        if (side < 8f) return;
        Rect rc = new Rect((Screen.width - side) * 0.5f, (Screen.height - side) * 0.5f, side, side);
        if (postRender == false && maskMat != null) return;
        if (maskMat != null)
        {
            maskMat.mainTexture = maskTex;
            Graphics.DrawTexture(rc, maskTex, maskMat);
        }
        else if (postRender == false)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rc, maskTex, ScaleMode.StretchToFill, true);
        }
    }
'''
if old_draw not in s:
    print("ANCHOR MISS draw"); raise SystemExit(1)
s = s.replace(old_draw, new_draw)

# OnPostRender 传入 true；driver 加 OnGUI 回退
s = s.replace('''    void OnPostRender()
    {
        ScopeNvDriver.DrawMask();
    }''', '''    void OnPostRender()
    {
        ScopeNvDriver.DrawMask(true);
    }''')

# driver 增加回退 OnGUI（仅当 PostRender 材质不可用时生效）
anchor = '    void EnsureApplier(EntityPlayerLocal player)'
s = s.replace(anchor, '''    void OnGUI()
    {
        ScopeNvDriver.DrawMask(false);
    }

''' + anchor, 1)

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched draw-mask dual path")
