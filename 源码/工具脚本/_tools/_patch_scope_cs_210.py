
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "2.0.1";', 'public const string Version = "2.1.0";')

# ---- 1) DrawMask 重构：圈外不填色时不画遮罩（省一次全屏透明绘制），准星照画
old_dm_start = '    internal static void DrawMask(bool postRender)\n    {\n        if (!MaskEnabled || !PipActive) return;'
i = s.find(old_dm_start)
j = s.find('    // 镜内准星：水平/垂直两条基准线', i)
if i < 0 or j < i:
    print('ANCHOR MISS DrawMask'); raise SystemExit(1)
new_dm = '''    internal static void DrawMask(bool postRender)
    {
        if (!MaskEnabled || !PipActive) return;
        if (!maskMatTried)
        {
            maskMatTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) maskMat = new Material(sh);
            if (Log != null) Log.LogInfo("[XinScopeNV] 遮罩绘制方式: " + (maskMat != null ? "PostRender(Unlit/Transparent)" : "OnGUI 回退"));
        }
        // 只走一条路径：有材质走相机 OnPostRender，否则走 OnGUI 回退
        bool usingPost = (maskMat != null);
        if (postRender != usingPost) return;

        // 圈外不填色（OutsideDarkness<=0）时跳过遮罩贴图：既不填色也不浪费一次全屏透明绘制
        if (OutsideDarkness > 0f)
        {
            EnsureMask();
            if (maskTex != null)
            {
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
            }
        }
        if (ReticleEnabled) DrawReticle();
    }

'''
s = s[:i] + new_dm + s[j:]

# ---- 2) 圆扇形分段 128 -> 256（正圆更接近，代价可忽略）
s = s.replace('        const int SEG = 128;', '        const int SEG = 256;   // 分段提升：2K 下弧线误差 <0.25px，顶点数仅 +384')

# ---- 3) 合成组件：非夜视镜/非开镜时彻底停用（避免每帧一次全屏拷贝）
s = s.replace('        if (!ScopeNvDriver.NvActive || !ScopeNvDriver.NvInsideMask)\n        {\n            Graphics.Blit(src, dst);\n            return;\n        }',
'''        // 兜底：组件被 enabled 时才会进来；非夜视场景应已在外层被置为 disabled
        if (!ScopeNvDriver.NvActive || !ScopeNvDriver.NvInsideMask)
        {
            Graphics.Blit(src, dst);
            return;
        }''')

# driver：缓存合成组件引用并每帧同步 enabled
s = s.replace('    ScopeNvApplier applier;', '    ScopeNvApplier applier;\n    ScopeNvComposite composite;')
s = s.replace('''        if (applier != null)
        {
            Camera sc = applier.ScopeCamera;''',
'''        // 夜视合成组件只在「夜视镜开镜」时启用：其余时刻完全不进 OnRenderImage（零额外开销）
        if (player.cameraTransform != null)
        {
            if (composite == null) composite = player.cameraTransform.GetComponent<ScopeNvComposite>();
            if (composite != null && composite.enabled != NvActive) composite.enabled = NvActive;
        }
        if (applier != null)
        {
            Camera sc = applier.ScopeCamera;''')

# EnsureApplier 里缓存 composite 引用
s = s.replace('            player.cameraTransform.gameObject.AddComponent<ScopeNvComposite>();',
'''            player.cameraTransform.gameObject.AddComponent<ScopeNvComposite>();
            composite = player.cameraTransform.GetComponent<ScopeNvComposite>();
            if (composite != null) composite.enabled = false;''')

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v2.1.0")
