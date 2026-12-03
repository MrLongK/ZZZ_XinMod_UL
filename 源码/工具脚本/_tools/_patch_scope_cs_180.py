
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()
s = s.replace('public const string Version = "1.7.0";', 'public const string Version = "1.8.0";')

# 1) 每件倍镜的独立参数
s = s.replace('    internal static bool ReticleEnabled = true;     // 镜内十字标线 + 下坠刻度',
'''    internal static bool ReticleEnabled = true;     // 镜内十字标线 + 下坠刻度
    internal static int MilTicks = 6;               // 向下刻度的档数

    // 每件倍镜独立参数（屏幕高度占比 / 每档刻度的角间距，单位度）
    internal static float SkullRadiusPct = 0.40f, TorsoRadiusPct = 0.38f, ThermalRadiusPct = 0.40f;
    internal static float SkullMilDeg = 0.50f, TorsoMilDeg = 0.50f, ThermalMilDeg = 0.50f;
    internal static float ActiveRadiusPct = 0.40f;
    internal static float ActiveMilDeg = 0.50f;''')

# 2) cfg 解析
s = s.replace('                else if (k == "MilTicks") { try { MilTicks = int.Parse(v.Trim()); } catch { } }',
'''                else if (k == "MilTicks") { try { MilTicks = int.Parse(v.Trim()); } catch { } }
                else if (k == "Skull_CircleRadiusPct") SkullRadiusPct = ParseF(v, SkullRadiusPct);
                else if (k == "Torso_CircleRadiusPct") TorsoRadiusPct = ParseF(v, TorsoRadiusPct);
                else if (k == "Thermal_CircleRadiusPct") ThermalRadiusPct = ParseF(v, ThermalRadiusPct);
                else if (k == "Skull_MilDeg") SkullMilDeg = ParseF(v, SkullMilDeg);
                else if (k == "Torso_MilDeg") TorsoMilDeg = ParseF(v, TorsoMilDeg);
                else if (k == "Thermal_MilDeg") ThermalMilDeg = ParseF(v, ThermalMilDeg);''')

# 3) Update 里按当前持有镜件选参数
s = s.replace('        bool aiming = player.AimingGun;\n        bool nvScope = HoldingHas(player, NvScopeMod);',
'''        bool aiming = player.AimingGun;
        bool nvScope = HoldingHas(player, NvScopeMod);
        float rad = CircleRadiusPct, mil = 0.50f;
        if (HoldingHas(player, "modGunXinSkullScope")) { rad = SkullRadiusPct; mil = SkullMilDeg; }
        else if (HoldingHas(player, "modGunXinTorsoScope")) { rad = TorsoRadiusPct; mil = TorsoMilDeg; }
        else if (nvScope) { rad = ThermalRadiusPct; mil = ThermalMilDeg; }
        ActiveRadiusPct = rad; ActiveMilDeg = mil;''')

# 4) 遮罩半径改用 ActiveRadiusPct（含缓存键）
s = s.replace('        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;\n        float R = Mathf.Max(8f, Screen.height * CircleRadiusPct);',
              '        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;\n        float R = Mathf.Max(8f, Screen.height * ActiveRadiusPct);')
s = s.replace('if (maskTex != null && maskW == w && maskH == h && Mathf.Approximately(maskRadiusPct, CircleRadiusPct)',
              'if (maskTex != null && maskW == w && maskH == h && Mathf.Approximately(maskRadiusPct, ActiveRadiusPct)')
s = s.replace('maskW = w; maskH = h; maskRadiusPct = CircleRadiusPct;',
              'maskW = w; maskH = h; maskRadiusPct = ActiveRadiusPct;')

# 5) 准星：半径按件、刻度间距按当前 FOV（保持角间距恒定 ⇒ 不同倍率下表现一致）
old_ret = '''        float R = Mathf.Max(8f, Screen.height * CircleRadiusPct);
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float t = Mathf.Max(1f, Screen.height / 720f);
        DrawLine(new Rect(cx - R, cy - t * 0.5f, R * 2f, t));
        DrawLine(new Rect(cx - t * 0.5f, cy - R, t, R * 2f));
        int ticks = Mathf.Clamp(MilTicks, 1, 20);
        float step = R / (ticks + 1f);'''
new_ret = '''        float R = Mathf.Max(8f, Screen.height * ActiveRadiusPct);
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float t = Mathf.Max(1f, Screen.height / 720f);
        DrawLine(new Rect(cx - R, cy - t * 0.5f, R * 2f, t));
        DrawLine(new Rect(cx - t * 0.5f, cy - R, t, R * 2f));

        // 刻度间距按「当前相机 FOV」换算：屏幕像素 = 屏高 * 每档角度 / FOV
        // ⇒ 放大倍率变了（如 4-8x 滚轮变倍）时，同一角度的刻度在屏幕上的间距等比变化，观感一致。
        float fov = 55f;
        EntityPlayerLocal pl = GameManager.Instance == null || GameManager.Instance.World == null
            ? null : GameManager.Instance.World.GetPrimaryPlayer();
        if (pl != null && pl.cameraTransform != null)
        {
            Camera pc = pl.cameraTransform.GetComponent<Camera>();
            if (pc != null && pc.fieldOfView > 1f) fov = pc.fieldOfView;
        }
        int ticks = Mathf.Clamp(MilTicks, 1, 20);
        float step = Mathf.Max(t * 2f, Screen.height * ActiveMilDeg / fov);'''
if old_ret not in s:
    print('ANCHOR MISS reticle'); raise SystemExit(1)
s = s.replace(old_ret, new_ret)

# 6) 刻度循环：按像素步进、限制在圆内
old_loop = '''        float halfW = Mathf.Max(t, R * 0.05f);
        for (int i = 1; i <= ticks; i++)
        {
            float y = cy + step * i;
            DrawLine(new Rect(cx - halfW, y - t * 0.5f, halfW * 2f, t));
        }'''
new_loop = '''        float halfW = Mathf.Max(t, R * 0.05f);
        for (int i = 1; i <= ticks; i++)
        {
            float y = cy + step * i;
            if (y > cy + R - t) break;
            DrawLine(new Rect(cx - halfW, y - t * 0.5f, halfW * 2f, t));
        }'''
if old_loop not in s:
    print('ANCHOR MISS loop'); raise SystemExit(1)
s = s.replace(old_loop, new_loop)

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print("patched v1.8.0")
