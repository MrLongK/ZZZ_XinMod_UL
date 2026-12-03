using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

// ============================================================================
// XinScopeNV —— 瞄具画中画（PIP）相机修正 + 夜视只作用于圆圈内
// 归口 Mods\ZZZ_XinMod_UL（源码 工作区\Source\夜视区域限制\，DLL 放 BepInEx\plugins\）
//
// 反编译依据（artifacts\ul_decomp.txt）：
//   MinEventActionULM_StartPipScope :60566-60649
//     · 真正显示 RenderTexture 的是 PipScope 下的 ScopeView（:60681 附近 targetTexture = ScopeView.sharedMaterial.mainTexture）
//     · ScopeGlass 只是叠加在画面上的玻璃层（:60615-60619 取材质，:60626-60647 设 _Metallic/_Glossiness）
//     · ScopeBlur 是圈外模糊层（:60605-60612，_Radius=blur）
//     · 相机参数只抄了 renderingPath/depth/far/near/useOcclusionCulling/allowHDR/allowMSAA/targetDisplay,
//       并 cullingMask &= -4097（:60572-60581）——clearFlags/背景色与主相机的 CommandBuffer 都没有带过来
//   ItemActionULM_Zoom.OnScreenOverlay :100974 / :100978-100999（黑框贴图分支，PIP 时不走）
//   ScreenEffect.Render :514482-514486（NightVision 是全屏 blit 材质，挂在某台相机上）
//   ScreenEffects.Init :514545（材质来自 Resources.LoadAll<Material>("ScreenEffects/")，名字即 effect_name）
//
// 本插件做的事（v2.9.0 起，全部可在 XinScopeNV.cfg 里单开关）：
//   1) 把 ScopeCamera 的 clearFlags/背景色/near/far/renderingPath/allowHDR 与主相机对齐；
//   2) 把主相机的 CommandBuffer 复制到 ScopeCamera（7DTD 的世界渲染/阴影 pass 挂在相机上，
//      副相机没有这些 pass 时会出现「墙不画、直接看穿」的画面）；
//   3) 非夜视镜：隐藏 ScopeGlass 叠加层 → 镜片内只剩放大画面；
//   4) 夜视镜：只在「开镜 + 圆内」给夜视 —— 用游戏自带 NightVision 材质做全屏副本，
//      再按 128/256 段圆扇只贴进圆内；圈外与关镜状态一律是原画面（零全局渲染改动）。
//   v2.9.0 已删除：灰色除雾（RenderSettings 全局）、透雾（全局 fog）、全屏夜视 blit、红色描边、常驻夜视。
// ============================================================================

[BepInPlugin("xin.scope.nv", "XinScopeNV", ScopeNvDriver.Version)]
public class XinScopeNVPlugin : BaseUnityPlugin
{
    void Awake()
    {
        ScopeNvDriver.Log = Logger;
            XinLog.Bind(Logger);
        try
        {
            ScopeNvDriver.LoadConfig();
            ScopeNvDriver.Create();
            Logger.LogInfo("[" + ScopeNvDriver.ModTag + "] v" + ScopeNvDriver.Version + " 已加载 " + ScopeNvDriver.CfgSummary());
            // R1/R2/R3 生效判据行：格式固定，改完是否生效看这一行
            Logger.LogInfo("[" + ScopeNvDriver.ModTag + "] " + ScopeNvDriver.NvLogLine());
        }
        catch (Exception e)
        {
            Logger.LogError("[" + ScopeNvDriver.ModTag + "] 加载失败: " + e);
        }
    }
}

public class ScopeNvDriver : MonoBehaviour
{
    public const string ModTag = "XinScopeNV";
    public const string Version = "2.9.0";
    public const string NvScopeMod = "modGunXinThermalScope";
    // 2026-11-11 C1：默认白名单（cfg Scopes 为空时使用）= 实测「有 Zoom 且真放大」的 6 件。
    // 依据：UnDeadLegacy XmlCache\item_modifiers.xml 全量扫描，只有 8 件 item_modifier 带 Zoom_max_out：
    //   modGunScopeSmall(40/40) / modGunScopeMedium(30/20) / modGunScopeLarge(20/10)  ← 放大
    //   modGunXinSkullScope(14/7) / modGunXinTorsoScope(18/18) / modGunXinThermalScope(14/14) ← 放大
    //   modGunReflexSight(55/55) / modGunXinLimbScope(55/55) ← 1x 红点，显式排除
    //   modGunLaserSight ← 无 Zoom 属性，自然排除
    public static readonly string[] PipScopes = {
        "modGunXinSkullScope", "modGunXinTorsoScope", "modGunXinThermalScope",
        "modGunScopeSmall", "modGunScopeMedium", "modGunScopeLarge"
    };
    internal static string[] ActiveScopes;          // C1：实际生效的白名单（cfg 优先，否则 PipScopes）
    internal static int CfgScopeCount;              // C1：cfg 里给出的件数（0 = 走默认集合）
    internal static string CfgScopesRaw = "";       // C1：cfg Scopes 原始字符串（逗号分隔）

    internal static ManualLogSource Log;
    internal static bool NvActive;          // 开镜 + 装的是夜视镜
    internal static bool PipActive;         // 开镜 + 装的是任一画中画镜

    // cfg 开关
    internal static bool Enabled = true;
    internal static bool SyncCameraParams = true;
    internal static bool CopyCommandBuffers = true;
    internal static bool HideGlassOnNonNv = true;
    internal static bool IdleDisableScopeCam = true;   // 非开镜时停掉 PIP 相机渲染（掐掉"海市蜃楼式"实时画面复制）
    internal static bool HidePipScopeWhenIdle = true;
    internal static bool DisablePlayerOcclusion = true; // 关主相机 Umbra：防止玩家自建结构被误剔除（方块整块消失/看穿）

    // 2026-11-09：不再用 UL 的画中画开镜，只借它的眸具模型；开镜画面改为「主相机原生 FOV 放大 + 自绘圆形镜片遮罩」。
    internal static bool MaskEnabled = true;          // 圆形遮罩总开关
    internal static float CircleRadiusPct = 0.34f;    // 圆盘半径 = 屏幕高度的百分比（C5：0.36→0.34）
    internal static float OutsideDarkness = 0.9f;     // 圈外压暗强度 0..1（0=不压暗，纯圆形干净视野）
    internal static float SoftEdge = 0.05f;           // 圆边渐变宽度（占半径比例）
    internal static bool HideWeaponModel = true;
    internal static bool ReticleEnabled = true;     // 镜内十字标线 + 下坠刻度
    internal static float RimPx = 9f;               // C2：外环厚度（像素 @720p，按屏高缩放）；0 = 不画圆
    internal static float RimInnerGradPx = 6f;      // C2：外环内侧径向渐变环厚度（像素 @720p）
    internal static float RimInnerAlpha = 0.55f;    // C2：渐变环靠镜片一侧的最大不透明度 0..1
    // C3/C4：十字与刻度参数
    internal static float ReticleThickness = 0.8f;  // 十字线宽系数（乘 t，t=max(1,屏高/720)）；下限 1px
    internal static bool ReticleCenterDot = false; // 中心实心点开关（默认关 = 不画）
    internal static int ReticleHorizTicks = 6;      // 水平线左右各画几档刻度
    internal static float ReticleTickLenPct = 0.035f; // 刻度半长 = R * 该比例（C4：原 0.05→0.035 更短更密）
    // 唯一物品名字面量在下面这一处常量；运行时可被 cfg 键 NvScopeItem 覆盖（禁止散落硬编码）
    internal static string NvScopeItem = NvScopeMod;   // 由 cfg NvScopeItem 覆盖

    // 夜视观感参数（全部可在 cfg 里调，不需要重编译）
    internal static float NvIntensity = 1.50f;      // 原版夜视材质强度：0.2~2.0，越大越亮（v2.9.0 起默认 1.5）
    internal static float NvTintR = 0.55f;          // 叠色（圈内）：灰 0.55/0.55/0.55 = 中性灰；偏绿 G 调高
    internal static float NvTintG = 0.58f;
    internal static float NvTintB = 0.55f;
    internal static float NvTintAlpha = 0.15f;      // 叠色不透明度 0~1；0=不叠色
    internal static bool NvInsideMask = true;      // 圈内合成开关：为 1 时原版全屏夜视被压成 0，夜视只由 ScopeNvComposite 在圆内做（不做任何回退全屏）
    static Texture2D circleMaskTex;

    internal static int MilTicks = 12;              // C4：向下刻度的档数（6→12，clamp 上限仍 20）

    // 每件倍镜独立参数（屏幕高度占比 / 每档刻度的角间距，单位度）
    // C5：0.40/0.38/0.40 → 0.34/0.33/0.34；cfg 显式覆盖优先于自动夹取值
    internal static float SkullRadiusPct = 0.34f, TorsoRadiusPct = 0.33f, ThermalRadiusPct = 0.34f;
    internal static float SkullMilDeg = 0.50f, TorsoMilDeg = 0.50f, ThermalMilDeg = 0.50f;
    static bool skullRadCfg, torsoRadCfg, thermalRadCfg;   // C5：cfg 是否显式给过该镜半径
    internal static float ActiveRadiusPct = 0.34f;
    internal static float ActiveMilDeg = 0.50f;

    static int lastState = -1;
    bool insideLogged;
    float nextScan;
    ScopeNvApplier applier;
    ScopeNvComposite composite;
    bool compositeMissingLogged;

    public static string CfgSummary()
    {
        return "Enabled=" + Enabled + " SyncCam=" + SyncCameraParams + " CmdBuf=" + CopyCommandBuffers
             + " HideGlass=" + HideGlassOnNonNv + " IdleOff=" + IdleDisableScopeCam
             + " HidePip=" + HidePipScopeWhenIdle + " NoOcclusion=" + DisablePlayerOcclusion;
    }

    public static void LoadConfig()
    {
        try
        {
            string path = Path.Combine(Paths.GameRootPath, "Mods", "ZZZ_XinMod_UL", "XinScopeNV.cfg");
            if (!File.Exists(path)) return;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                bool b = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
                if (k == "Enabled") Enabled = b;
                else if (k == "SyncCameraParams") SyncCameraParams = b;
                else if (k == "CopyCommandBuffers") CopyCommandBuffers = b;
                else if (k == "HideGlassOnNonNv") HideGlassOnNonNv = b;
                else if (k == "IdleDisableScopeCam") IdleDisableScopeCam = b;
                else if (k == "HidePipScopeWhenIdle") HidePipScopeWhenIdle = b;
                else if (k == "DisablePlayerOcclusion") DisablePlayerOcclusion = b;
                else if (k == "MaskEnabled") MaskEnabled = b;
                else if (k == "HideWeaponModel") HideWeaponModel = b;
                else if (k == "ReticleEnabled") ReticleEnabled = b;
                else if (k == "NvInsideMask") NvInsideMask = b;
                else if (k == "RimPx") RimPx = ParseF(v, RimPx);
                else if (k == "RimInnerGradPx") RimInnerGradPx = ParseF(v, RimInnerGradPx);
                else if (k == "RimInnerAlpha") RimInnerAlpha = ParseF(v, RimInnerAlpha);
                else if (k == "ReticleThickness") ReticleThickness = ParseF(v, ReticleThickness);
                else if (k == "ReticleTickLen") ReticleTickLenPct = ParseF(v, ReticleTickLenPct);
                else if (k == "ReticleHorizTicks") { try { ReticleHorizTicks = int.Parse(v.Trim()); } catch { } }
                else if (k == "ReticleCenterDot") ReticleCenterDot = b;
                else if (k == "Scopes") CfgScopesRaw = v;
                else if (k == "NvIntensity") NvIntensity = ParseF(v, NvIntensity);
                else if (k == "NvTintR") NvTintR = ParseF(v, NvTintR);
                else if (k == "NvTintG") NvTintG = ParseF(v, NvTintG);
                else if (k == "NvTintB") NvTintB = ParseF(v, NvTintB);
                else if (k == "NvTintAlpha") NvTintAlpha = ParseF(v, NvTintAlpha);
                else if (k == "MilTicks") { try { MilTicks = int.Parse(v.Trim()); } catch { } }
                else if (k == "Skull_CircleRadiusPct") { SkullRadiusPct = ParseF(v, SkullRadiusPct); skullRadCfg = true; }
                else if (k == "Torso_CircleRadiusPct") { TorsoRadiusPct = ParseF(v, TorsoRadiusPct); torsoRadCfg = true; }
                else if (k == "Thermal_CircleRadiusPct") { ThermalRadiusPct = ParseF(v, ThermalRadiusPct); thermalRadCfg = true; }
                else if (k == "Skull_MilDeg") SkullMilDeg = ParseF(v, SkullMilDeg);
                else if (k == "Torso_MilDeg") TorsoMilDeg = ParseF(v, TorsoMilDeg);
                else if (k == "Thermal_MilDeg") ThermalMilDeg = ParseF(v, ThermalMilDeg);
                else if (k == "CircleRadiusPct") CircleRadiusPct = ParseF(v, CircleRadiusPct);
                else if (k == "OutsideDarkness") OutsideDarkness = ParseF(v, OutsideDarkness);
                else if (k == "SoftEdge") SoftEdge = ParseF(v, SoftEdge);
            }
            BuildActiveScopes();
        }
        catch (Exception e)
        {
            if (Log != null) Log.LogWarning("[" + ModTag + "] 读 cfg 失败: " + e.Message);
        }
    }

    // C1：由 cfg 的 Scopes 构建生效白名单。留空 ⇒ 回落内置默认集合（PipScopes 6 件）。
    // 白名单语义 = 「开镜会放大的镜」；1x 红点（modGunReflexSight / modGunXinLimbScope）与无 Zoom 的
    // modGunLaserSight 显式排除，否则会给纯开式红点套上圆形遮罩。
    internal static void BuildActiveScopes()
    {
        List<string> list = new List<string>();
        if (CfgScopesRaw != null && CfgScopesRaw.Trim().Length > 0)
        {
            string[] parts = CfgScopesRaw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string s = parts[i].Trim();
                if (s.Length > 0) list.Add(s);
            }
        }
        CfgScopeCount = list.Count;
        if (CfgScopeCount == 0)
        {
            for (int i = 0; i < PipScopes.Length; i++) list.Add(PipScopes[i]);
        }
        ActiveScopes = list.ToArray();
        if (Log != null)
        {
            Log.LogInfo("[" + ModTag + "] 镜白名单 " + ActiveScopes.Length + " 件 = [" + string.Join(", ", ActiveScopes) + "]"
                + (CfgScopeCount == 0 ? "（cfg Scopes 留空 ⇒ 内置默认集合）" : "（来源 cfg Scopes）"));
        }
    }

    internal static float ParseF(string v, float def)
    {
        try { return float.Parse(v.Trim()); } catch { return def; }
    }

    // 取游戏自带的 NightVision 屏幕效果材质（Resources/ScreenEffects/*，与引擎同源，无需自建 shader）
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

    // 选一个可用的"纯复制"材质：优先常见内置 shader，都缺失时退回游戏自带 NightVision 的 shader（Intensity=0）
    static Material copyMat;
    static bool copyTried;
    internal static Material PickCopyMaterial()
    {
        if (copyMat != null) return copyMat;
        if (copyTried) return null;
        copyTried = true;
        // 顺序按"实际存在概率"排：uGUI 与 Sprite 几乎必然存在，其次 Unlit 系列
        string[] names = { "UI/Default", "Sprites/Default", "Unlit/Texture", "Unlit/Transparent", "Unlit/Transparent Colored", "Hidden/Internal-Colored" };
        for (int i = 0; i < names.Length; i++)
        {
            Shader sh = Shader.Find(names[i]);
            if (sh != null)
            {
                copyMat = new Material(sh);
                if (Log != null) XinLog.Info("使用内置 shader: " + names[i]);
                return copyMat;
            }
        }
        Material nv = VanillaNvMaterial();
        if (nv != null && nv.shader != null)
        {
            copyMat = new Material(nv.shader);
            copyMat.SetFloat("Intensity", 0f);
            if (Log != null) XinLog.Info("内置 shader 都缺失 ⇒ 用游戏自带 NightVision shader（Intensity=0 纯复制）");
            return copyMat;
        }
        if (Log != null) XinLog.Warn("找不到可用的复制材质：圆圈与圈内合成不可用");
        return null;
    }

    // 需要 alpha 混合的材质（叠色/降饱和用）：优先 UI/Default、Sprites/Default 这类必然存在的透明 shader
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
                if (Log != null) XinLog.Info("叠色用 shader: " + names[i]);
                return blendMat;
            }
        }
        if (Log != null) XinLog.Warn("无 alpha 混合 shader ⇒ 叠色（偏灰/色调）不可用，只保留提亮");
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

    // 圆形边界（细圆环）：只画一圈线把"圆"显出来，圈外仍不填色。
    // 走 OnGUI + GUI.DrawTexture（GUI 自带着色器必存在）⇒ 不依赖 Shader.Find，任何构建都能画出来。
    static Texture2D ringTex;
    static int ringDiamPx, ringRimPx;
    static int ringGradPx;          // C2：缓存键扩展（渐变环厚度，已按屏高缩放）
    static byte ringGradAlpha;      // C2：缓存键扩展（渐变环不透明度）

    internal static void EnsureRing()
    {
        // C2：厚度按 720p 基准折算到当前分辨率（RimPx/RimInnerGradPx 都是 @720p 的像素值）
        float sc = Mathf.Max(0.5f, Screen.height / 720f);
        int diam = Mathf.RoundToInt(2f * Mathf.Clamp(ActiveRadiusPct, 0.05f, 0.5f) * Screen.height);
        int rim = Mathf.Max(1, Mathf.RoundToInt(RimPx * sc));
        int grad = Mathf.Max(0, Mathf.RoundToInt(RimInnerGradPx * sc));
        byte ga = (byte)(Mathf.Clamp01(RimInnerAlpha) * 255f);
        // 缓存键必须包含渐变参数，否则改了 RimInnerGradPx/RimInnerAlpha 会命中旧图不更新
        if (ringTex != null && ringDiamPx == diam && ringRimPx == rim && ringGradPx == grad && ringGradAlpha == ga) return;
        int size = Mathf.Clamp(diam + (rim + grad) * 2, 256, 2048);
        float half = size * 0.5f;
        float pxPerScreen = size / (float)Mathf.Max(1, diam);   // 贴图像素 / 屏幕像素
        float rimT = Mathf.Max(1f, rim * pxPerScreen);
        float gradT = Mathf.Max(0f, grad * pxPerScreen);
        Color32[] px = new Color32[size * size];
        int idx = 0;
        for (int y = 0; y < size; y++)
        {
            float dy = y + 0.5f - half;
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 外环内缘 = 镜片半径（贴图半径 half - rimT - gradT 对应屏幕半径 diam/2）
                float edge = half - rimT - gradT;
                byte alpha = 0;
                if (d >= edge + gradT && d <= edge + gradT + rimT)
                {
                    alpha = 255;                                  // 外环：厚壁实体
                }
                else if (gradT > 0f && d >= edge && d < edge + gradT)
                {
                    // 内壁渐变：靠外环最不透明（ga），向镜片方向线性淡出到 0
                    float k = (d - edge) / gradT;
                    alpha = (byte)(ga * Mathf.Clamp01(k));
                }
                px[idx++] = new Color32(0, 0, 0, alpha);
            }
        }
        if (ringTex == null) ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        else if (ringTex.width != size) { UnityEngine.Object.Destroy(ringTex); ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false); }
        ringTex.wrapMode = TextureWrapMode.Clamp;
        ringTex.SetPixels32(px);
        ringTex.Apply();
        ringDiamPx = diam; ringRimPx = rim; ringGradPx = grad; ringGradAlpha = ga;
    }

    internal static void DrawRingGui()
    {
        // 早退顺序保持不变：RimPx<=0 一律不画（回归项 4）
        if (!PipActive || RimPx <= 0f) return;
        EnsureRing();
        if (ringTex == null) return;
        float sc = Mathf.Max(0.5f, Screen.height / 720f);
        float side = 2f * Mathf.Clamp(ActiveRadiusPct, 0.05f, 0.5f) * Screen.height
                   + 2f * Mathf.Max(1f, RimPx * sc) + 2f * Mathf.Max(0f, RimInnerGradPx * sc);
        Rect r = new Rect((Screen.width - side) * 0.5f, (Screen.height - side) * 0.5f, side, side);
        int old = GUI.depth;
        GUI.depth = 100;
        GUI.color = Color.white;
        GUI.DrawTexture(r, ringTex, ScaleMode.StretchToFill, true);
        GUI.depth = old;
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

    public static void Create()
    {
        GameObject go = new GameObject("XinScopeNVDriver");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<ScopeNvDriver>();
    }

    void Update()
    {
        if (!Enabled) { NvActive = PipActive = false; return; }

        EntityPlayerLocal player = GameManager.Instance == null || GameManager.Instance.World == null
            ? null : GameManager.Instance.World.GetPrimaryPlayer();
        if (player == null) { NvActive = PipActive = false; return; }

        bool aiming = player.AimingGun;
        // R1：判定集中到单个方法，不再散落在 Update/OnGUI
        bool nvScope = IsNvScopeEquipped(player);
        // C5：按「当前相机 FOV」自动夹取半径，使不同倍率镜的镜内可见张角一致；
        //     R_pct = clamp(0.34 * (55 / FOV), 0.30, 0.42)。cfg 里逐件覆盖（Skull_/Torso_/Thermal_）优先于自动值。
        float fovNow = 55f;
        Camera camNow = player.cameraTransform == null ? null : player.cameraTransform.GetComponent<Camera>();
        if (camNow != null && camNow.fieldOfView > 1f) fovNow = camNow.fieldOfView;
        float autoRad = Mathf.Clamp(CircleRadiusPct * (55f / fovNow), 0.30f, 0.42f);
        float rad = autoRad, mil = 0.50f;
        if (HoldingHas(player, "modGunXinSkullScope")) { rad = skullRadCfg ? SkullRadiusPct : autoRad; mil = SkullMilDeg; }
        else if (HoldingHas(player, "modGunXinTorsoScope")) { rad = torsoRadCfg ? TorsoRadiusPct : autoRad; mil = TorsoMilDeg; }
        else if (nvScope) { rad = thermalRadCfg ? ThermalRadiusPct : autoRad; mil = ThermalMilDeg; }
        ActiveRadiusPct = rad; ActiveMilDeg = mil;
        // C1：白名单由 cfg 驱动（ActiveScopes 在 LoadConfig 里构建，为空则回落内置 6 件）
        bool pipScope = nvScope || HoldingHasAny(player, ActiveScopes == null ? PipScopes : ActiveScopes);
        // R1 唯一判定：只在「开镜 + 装的是夜视镜」时成立；关镜 ⇒ 全屏零夜视（需求 2）
        NvActive = aiming && nvScope;
        PipActive = aiming && pipScope;

        // R3 硬保证：NvActive 成立时 ScopeNvComposite 必须存在且启用 —— 否则原版全屏夜视会泄漏到圆外（需求 3）。
        // 组件缺失 ⇒ 直接关掉夜视（宁可不显示，也不泄漏），只报一次错。
        if (player.cameraTransform != null)
        {
            if (composite == null) composite = player.cameraTransform.GetComponent<ScopeNvComposite>();
            if (NvActive && composite == null)
            {
                if (!compositeMissingLogged)
                {
                    compositeMissingLogged = true;
                    Log.LogError("[" + ModTag + "] 圈内合成组件不可用（ScopeNvComposite 缺失）⇒ 强制关闭夜视，避免夜视泄漏到圆外");
                }
                NvActive = false;
            }
            bool compositing = NvActive && PipActive;
            if (composite != null && composite.enabled != compositing) composite.enabled = compositing;
        }

        int state = (NvActive ? 1 : 0) | (PipActive ? 2 : 0);
        if (state != lastState)
        {
            lastState = state;
            // 开镜/收镜会改变夜视开关，必须重算一次屏幕效果，否则状态会卡在旧值
            DriveNv(player, NvActive);
            Log.LogInfo("[" + ModTag + "] 开镜状态 夜视=" + (NvActive ? "开" : "关") + " PIP=" + (PipActive ? "开" : "关"));
        }

        if (applier != null)
        {
            Camera sc = applier.ScopeCamera;
            if (sc != null && IdleDisableScopeCam && sc.enabled != PipActive) sc.enabled = PipActive;
        }
        if (HidePipScopeWhenIdle && !PipActive) HidePipScope(player, false);
        SetWeaponHidden(player, PipActive);

        if (applier != null && PipActive) ToggleGlass(player);
        if (nextScan > Time.time) return;
        nextScan = Time.time + 1f;
        EnsureApplier(player);
        if (DisablePlayerOcclusion)
        {
            Camera pc = player.cameraTransform == null ? null : player.cameraTransform.GetComponent<Camera>();
            if (pc != null && pc.useOcclusionCulling)
            {
                pc.useOcclusionCulling = false;
                Log.LogInfo("[" + ModTag + "] 已关闭主相机 Umbra 遮挡剔除（防玩家自建结构被误剔 ⇒ 方块整块消失/看穿）");
            }
        }
    }

    static Material maskMat;
    static bool maskMatTried;
    internal static Texture2D maskTex;
    internal static Texture2D blackTex;
    static int maskW, maskH;
    static float maskRadiusPct, maskDark, maskSoft;

    // 全屏圆形遮罩：纹理按“屏幕像素/2”生成，并按屏幕宽高比校正，所以铺满全屏后仍是正圆。
    // 圆内 alpha=0（看到放大画面），圆外 alpha=OutsideDarkness（默认 1 = 全黑不可见）。
    internal static void EnsureMask()
    {
        int w = Mathf.Max(16, Screen.width / 2);
        int h = Mathf.Max(16, Screen.height / 2);
        if (maskTex != null && maskW == w && maskH == h && Mathf.Approximately(maskRadiusPct, ActiveRadiusPct)
            && Mathf.Approximately(maskDark, OutsideDarkness) && Mathf.Approximately(maskSoft, SoftEdge))
            return;

        if (maskTex != null) { UnityEngine.Object.Destroy(maskTex); maskTex = null; }
        maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        maskTex.wrapMode = TextureWrapMode.Clamp;

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float R = Mathf.Max(8f, Screen.height * ActiveRadiusPct);
        float pxPerTexX = (float)Screen.width / w;
        float pxPerTexY = (float)Screen.height / h;
        float soft = Mathf.Max(0.002f, SoftEdge);
        float dark = Mathf.Clamp01(OutsideDarkness);

        Color32[] px = new Color32[w * h];
        int i = 0;
        for (int y = 0; y < h; y++)
        {
            float py = (y + 0.5f) * pxPerTexY;
            for (int x = 0; x < w; x++)
            {
                float pxx = (x + 0.5f) * pxPerTexX;
                float dx = pxx - cx, dy = py - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / R;
                float a = Mathf.Clamp01((d - (1f - soft)) / soft) * dark;
                px[i++] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        maskTex.SetPixels32(px);
        maskTex.Apply();
        maskW = w; maskH = h; maskRadiusPct = ActiveRadiusPct; maskDark = OutsideDarkness; maskSoft = SoftEdge;
    }

    internal static void EnsureBlackTex()
    {
        if (blackTex != null) return;
        blackTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        blackTex.SetPixel(0, 0, Color.black);
        blackTex.Apply();
    }

    // postRender=true：玩家相机 OnPostRender 阶段画（画面已出、UI 未画 ⇒ HUD 不受影响）
    internal static void DrawMask(bool postRender)
    {
        if (!MaskEnabled || !PipActive) return;
        if (!maskMatTried)
        {
            maskMatTried = true;
            Shader sh = Shader.Find("Unlit/Transparent");
            if (sh != null) maskMat = new Material(sh);
            if (Log != null) XinLog.Info("遮罩绘制方式: " + (maskMat != null ? "PostRender(Unlit/Transparent)" : "OnGUI 回退"));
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

    // 镜内准星：水平/垂直两条基准线 + 中心向下的等距刻度（下坠刻度），全部限制在圆内
    static void DrawReticle()
    {
        float R = Mathf.Max(8f, Screen.height * ActiveRadiusPct);
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        float t = Mathf.Max(1f, Screen.height / 720f);
        // C3：线宽 = t × ReticleThickness（默认 0.8 = 比原来细 20%），下限仍 1px
        float w = Mathf.Max(1f, t * Mathf.Max(0.2f, ReticleThickness));
        // 十字贯通全镜片（±R），长度不变
        DrawLine(new Rect(cx - R, cy - w * 0.5f, R * 2f, w));
        DrawLine(new Rect(cx - w * 0.5f, cy - R, w, R * 2f));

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
        float step = Mathf.Max(t * 2f, Screen.height * ActiveMilDeg / fov);
        // C4：刻度半长 = R × ReticleTickLenPct（0.05→0.035，更短更密）
        float halfW = Mathf.Max(w, R * Mathf.Max(0.005f, ReticleTickLenPct));
        // 垂直：仍只向下（保持力法测距语义，不改上下对称）
        for (int i = 1; i <= ticks; i++)
        {
            float y = cy + step * i;
            if (y > cy + R - w) break;
            DrawLine(new Rect(cx - halfW, y - w * 0.5f, halfW * 2f, w));
        }
        // C4 新增：水平线左右各 ReticleHorizTicks 档等距刻度（同一 step 换算、同一线宽；竖线居中于水平线）
        int hticks = Mathf.Clamp(ReticleHorizTicks, 0, 20);
        for (int i = 1; i <= hticks; i++)
        {
            float xl = cx - step * i;
            if (xl < cx - R + w) break;
            DrawLine(new Rect(xl - w * 0.5f, cy - halfW, w, halfW * 2f));
        }
        for (int i = 1; i <= hticks; i++)
        {
            float xr = cx + step * i;
            if (xr > cx + R - w) break;
            DrawLine(new Rect(xr - w * 0.5f, cy - halfW, w, halfW * 2f));
        }
        // C3：中心实心方块已删除；仅当 ReticleCenterDot=1 时画 1 个线宽见方的交点
        if (ReticleCenterDot) DrawLine(new Rect(cx - w * 0.5f, cy - w * 0.5f, w, w));
    }

    static void DrawLine(Rect r)
    {
        EnsureBlackTex();
        if (maskMat != null)
        {
            maskMat.mainTexture = blackTex;
            Graphics.DrawTexture(r, blackTex, maskMat);
        }
        else
        {
            GUI.color = Color.black;
            GUI.DrawTexture(r, blackTex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
    }

    void OnGUI()
    {
        ScopeNvDriver.DrawRingGui();        // 圆（细圆环）：零 shader 依赖
        ScopeNvDriver.DrawMask(false);      // 圈外填充 + 准星（仅 PipActive）
    }

    // 圈内合成成立时：原版全屏夜视必须置 0，夜视只由 ScopeNvComposite 在圆内做（需求 3）
    void DriveNv(EntityPlayerLocal p, bool on)
    {
        if (p == null || p.ScreenEffectManager == null) return;
        try
        {
            bool insideMode = NvInsideMask && PipActive
                && composite != null && composite.enabled
                && VanillaNvMaterial() != null && PickCopyMaterial() != null;
            float v = (insideMode || !on) ? 0f : 1f;
            p.ScreenEffectManager.SetScreenEffect("NightVision", v, 0f);
            // 生效判据（只播一次）：圈内合成真正接管夜视的那一刻
            if (insideMode && !insideLogged)
            {
                insideLogged = true;
                Log.LogInfo("[" + ModTag + "] 夜视模式: 圈内合成生效（圆外不做任何处理）");
            }
        }
        catch (Exception e) { Log.LogWarning("[" + ModTag + "] 夜视切换失败: " + e.Message); }
    }

    void EnsureApplier(EntityPlayerLocal player)
    {
        if (player.cameraTransform != null && player.cameraTransform.GetComponent<ScopeMaskOverlay>() == null)
        {
            player.cameraTransform.gameObject.AddComponent<ScopeMaskOverlay>();
            Log.LogInfo("[" + ModTag + "] 已挂载圆形镜片遮罩到玩家相机");
        }
        if (player.cameraTransform != null && player.cameraTransform.GetComponent<ScopeNvComposite>() == null)
        {
            player.cameraTransform.gameObject.AddComponent<ScopeNvComposite>();
            composite = player.cameraTransform.GetComponent<ScopeNvComposite>();
            if (composite != null) composite.enabled = false;
        }
        Transform t = FindDeep(player.cameraTransform, "WeaponScopeCamera");
        if (t == null) return;
        applier = t.GetComponent<ScopeNvApplier>();
        if (applier == null)
        {
            applier = t.gameObject.AddComponent<ScopeNvApplier>();
            Log.LogInfo("[" + ModTag + "] 已挂载到 WeaponScopeCamera");
        }
    }

    static int savedLayer = -1;

    // 开镜时把武器模型切到 layer 10（主相机不渲染该层），收镜恢复
    // （这本来是原版 Zoom_overlay 分支干的事；我们把 Zoom_overlay 去掉后由插件自己做）
    static int savedCulling = 0;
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
                if (p.bFirstPersonView == false) return;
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

    // 镜片叠加层：非夜视镜隐藏，夜视镜保留
    static void ToggleGlass(EntityPlayerLocal player)
    {
        if (!HideGlassOnNonNv) return;
        Transform pip = FindDeep(player.inventory.GetHoldingItemTransform(), "PipScope");
        if (pip == null) return;
        Transform glass = FindDeep(pip, "ScopeGlass");
        if (glass == null) return;
        bool want = IsNvScopeEquipped(player);
        if (glass.gameObject.activeSelf != want) glass.gameObject.SetActive(want);
    }

    // 非开镜时把 PipScope 预置体整体关掉（ScopeView 上贴的是镜头相机 RT，ScopeBlur 是模糊拷贝，
    // 它们在持枪非开镜状态下若仍可见，表现就是"眼前画面被透明复制一份"）。开镜时 ULM 自己会把 PipScope 重新打开。
    static void HidePipScope(EntityPlayerLocal player, bool show)
    {
        Transform pip = FindDeep(player.inventory.GetHoldingItemTransform(), "PipScope");
        if (pip != null && pip.gameObject.activeSelf != show) pip.gameObject.SetActive(show);
    }

    internal static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindDeep(root.GetChild(i), name);
            if (hit != null) return hit;
        }
        return null;
    }

    // 夜视镜判定的唯一入口（集中于此，Update/OnGUI 不得重复实现）。
    //     只判「当前手持枪上装的是不是这台夜视镜」，与 AimingGun 无关；是否真的出夜视由 Update 里 NvActive = aiming && nvScope 决定。
    internal static bool IsNvScopeEquipped(EntityPlayerLocal player)
    {
        if (player == null) return false;
        return HoldingHas(player, NvScopeItem);
    }

    internal static bool HoldingHas(EntityPlayerLocal player, string modName)
    {
        if (player.inventory == null) return false;
        ItemValue held = player.inventory.holdingItemItemValue;
        if (held == null || held.IsEmpty() || held.Modifications == null) return false;
        for (int i = 0; i < held.Modifications.Length; i++)
        {
            ItemValue m = held.Modifications[i];
            if (m != null && m.ItemClass != null && m.ItemClass.GetItemName() == modName) return true;
        }
        return false;
    }

    static bool HoldingHasAny(EntityPlayerLocal player, string[] names)
    {
        for (int i = 0; i < names.Length; i++) if (HoldingHas(player, names[i])) return true;
        return false;
    }

    // 生效日志（固定格式，供"改完是否生效"判定）
    internal static string NvLogLine()
    {
        return "v" + Version + " nvScope=" + NvScopeItem + " insideMask=" + (NvInsideMask ? "1" : "0")
             + " nvIntensity=" + Fv(NvIntensity) + " tint=" + Fv(NvTintR) + "," + Fv(NvTintG) + "," + Fv(NvTintB) + "@" + Fv(NvTintAlpha);
    }

    // 浮点写日志固定用不变文化：避免系统区域设置的小数点被写成逗号，破坏日志判据
    static string Fv(float v) { return v.ToString(System.Globalization.CultureInfo.InvariantCulture); }
}

public class ScopeNvApplier : MonoBehaviour
{
    Camera cam;
    Camera playerCam;
    bool buffersCopied;

    void Awake() { cam = GetComponent<Camera>(); }
    public Camera ScopeCamera { get { return cam; } }

    void OnPreRender()
    {
        ResolveCameras();
        if (cam == null || playerCam == null) return;
        if (ScopeNvDriver.SyncCameraParams) SyncParams();
        if (ScopeNvDriver.CopyCommandBuffers && !buffersCopied) CopyCommandBuffers();
    }
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        Graphics.Blit(src, dst);
    }


    void ResolveCameras()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (playerCam != null) return;
        EntityPlayerLocal p = GameManager.Instance == null || GameManager.Instance.World == null
            ? null : GameManager.Instance.World.GetPrimaryPlayer();
        if (p == null || p.cameraTransform == null) return;
        playerCam = p.cameraTransform.GetComponent<Camera>();
    }

    // 1) 与主相机对齐（不动 cullingMask，避免把武器层拉进镜内）
    void SyncParams()
    {
        cam.clearFlags = playerCam.clearFlags;
        cam.backgroundColor = playerCam.backgroundColor;
        cam.nearClipPlane = playerCam.nearClipPlane;
        cam.farClipPlane = playerCam.farClipPlane;
        cam.renderingPath = playerCam.renderingPath;
        cam.allowHDR = playerCam.allowHDR;
        // 关键：副相机不要沿用 Umbra 遮挡剔除 —— 遮挡数据是按主相机的视点算的，
        // 副相机复用它会把本该画出来的方块判成"被遮挡"⇒ 墙整块消失、看穿建筑。
        cam.useOcclusionCulling = false;
    }

    // 2) 把主相机的 CommandBuffer 复制到 ScopeCamera（7DTD 的光照/阴影 pass 挂在相机上）
    void CopyCommandBuffers()
    {
        buffersCopied = true;
        int copied = 0;
        foreach (CameraEvent ev in Enum.GetValues(typeof(CameraEvent)))
        {
            CommandBuffer[] bufs = playerCam.GetCommandBuffers(ev);
            if (bufs == null) continue;
            for (int i = 0; i < bufs.Length; i++)
            {
                if (bufs[i] == null) continue;
                cam.AddCommandBuffer(ev, bufs[i]);
                copied++;
            }
        }
        XinLog.Info("已复制主相机 CommandBuffer " + copied + " 个到 ScopeCamera");
    }


}

// 挂在玩家主相机上：只在相机绘制完成后、UI 之前画圆形镜片遮罩，因此 HUD 亮度不受影响
public class ScopeMaskOverlay : MonoBehaviour
{
    void OnPostRender()
    {
        ScopeNvDriver.DrawMask(true);  // 可选的圈外填充/准星路径（圆环走 OnGUI）
    }
}

// 玩家相机上的合成组件：圈内用「游戏自带的 NightVision 材质」画一遍，然后用 128 段圆扇形
// 只把圆内的那一份贴回屏幕（圈外保持原画面）。全程只用引擎内置 shader（Unlit/Transparent），
// 不需要 Unity 编辑器、不需要自定义 shader 资产。
public class ScopeNvComposite : MonoBehaviour
{
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        // 兜底：组件被 enabled 时才会进来；非夜视场景应已在外层被置为 disabled
        if (!ScopeNvDriver.NvActive || !ScopeNvDriver.NvInsideMask)
        {
            Graphics.Blit(src, dst);
            return;
        }
        Material nv = ScopeNvDriver.VanillaNvMaterial();
        if (nv == null) { Graphics.Blit(src, dst); return; }
        Material fan = ScopeNvDriver.PickCopyMaterial();
        if (fan == null) { Graphics.Blit(src, dst); return; }

        RenderTexture tmp = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
        try
        {
            nv.SetFloat("Intensity", ScopeNvDriver.NvIntensity);
            Graphics.Blit(src, tmp, nv);          // 圈内那份：夜视（提亮/去饱和由原版材质负责）
            Graphics.Blit(src, dst);              // 圈外：原画面，不做任何处理
            Graphics.SetRenderTarget(dst);
            fan.mainTexture = tmp;
            DrawFan(fan);

            // 叠色层：把圈内推向"偏灰/偏绿"的夜视观感（alpha 控制强度，0 = 不叠）
            if (ScopeNvDriver.NvTintAlpha > 0.001f)
            {
                Material tint = ScopeNvDriver.PickBlendMaterial();
                if (tint != null)
                {
                    tint.mainTexture = ScopeNvDriver.TintTexture();
                    tint.SetPass(0);
                    DrawFan(tint);
                }
            }
        }
        finally
        {
            if (tmp != null) { RenderTexture.ReleaseTemporary(tmp); }
        }
    }

    // 128 段圆扇：在 LoadOrtho 的 0..1 屏幕坐标里画，UV 直接用屏幕坐标 ⇒ 与圈内画面完全对齐
    static void DrawFan(Material fan)
    {
        const int SEG = 256;   // 分段提升：2K 下弧线误差 <0.25px，顶点数仅 +384
        float rY = Mathf.Clamp(ScopeNvDriver.ActiveRadiusPct, 0.05f, 0.5f);
        float rX = rY * (float)Screen.height / Mathf.Max(1f, Screen.width);
        float cx = 0.5f, cy = 0.5f;
        GL.PushMatrix();
        GL.LoadOrtho();
        fan.SetPass(0);
        // Unity 2022 的 GL 只支持 TRIANGLES（TRIANGLEFAN 已移除）⇒ 手工展开成逐三角形
        GL.Begin(GL.TRIANGLES);
        for (int i = 0; i < SEG; i++)
        {
            float a0 = (i * 2f * Mathf.PI) / SEG;
            float a1 = ((i + 1) * 2f * Mathf.PI) / SEG;
            float x0 = cx + Mathf.Cos(a0) * rX, y0 = cy + Mathf.Sin(a0) * rY;
            float x1 = cx + Mathf.Cos(a1) * rX, y1 = cy + Mathf.Sin(a1) * rY;
            GL.TexCoord2(cx, cy); GL.Vertex3(cx, cy, 0f);
            GL.TexCoord2(x0, y0); GL.Vertex3(x0, y0, 0f);
            GL.TexCoord2(x1, y1); GL.Vertex3(x1, y1, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "SCOPENV";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;
    private static BepInEx.Logging.ManualLogSource s_log;
    internal static void Bind(BepInEx.Logging.ManualLogSource log) { s_log = log; }

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { if (s_log != null) s_log.LogInfo(Prefix + msg); }
    internal static void Warn(string msg) { if (s_log != null) s_log.LogWarning(Prefix + msg); }
    internal static void Err(string msg) { if (s_log != null) s_log.LogError(Prefix + msg); }

    private static string ResolveVersion()
    {
        try
        {
            foreach (Mod m in ModManager.GetLoadedMods())
            {
                if (m == null) continue;
                if (m.FolderName == "ZZZ_XinMod_UL" || m.Name == "ZZZ_XinMod_UL")
                    if (!string.IsNullOrEmpty(m.VersionString)) return m.VersionString;
            }
        }
        catch (Exception) { }
        try
        {
            string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string p = System.IO.Path.Combine(root, "Mods", "ZZZ_XinMod_UL", "ModInfo.xml");
            if (System.IO.File.Exists(p))
            {
                string text = System.IO.File.ReadAllText(p);
                int i = text.IndexOf("<Version", StringComparison.Ordinal);
                if (i >= 0)
                {
                    int v = text.IndexOf("value=\"", i, StringComparison.Ordinal);
                    if (v >= 0)
                    {
                        v += 7;
                        int e = text.IndexOf('"', v);
                        if (e > v) return text.Substring(v, e - v);
                    }
                }
            }
        }
        catch (Exception) { }
        if (s_log != null) s_log.LogWarning("「XinMod_SCOPENV_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

