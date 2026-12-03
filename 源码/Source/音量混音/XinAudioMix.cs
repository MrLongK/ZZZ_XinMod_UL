// 音量混音接线 · XinAudioMix v1.1.0 · Author: Xinyu莘禹
//
// 作用：把 Hub「音量」页签（9_audio_mix.cfg，模组根目录，UTF-8 兼容有/无 BOM）的滑条真正接到声音。
//       本轮起是「大类 + 小类」两级：7 个大类各一条 0~100 滑条，爆炸/枪声/丧尸/载具 4 大类再分小类。
//
// 两条路（照原版已有机制走，铁律 1j）：
//   ① 环境 / 音乐 → 记录插件加载那一刻的 GamePrefs 基准值，按 基准 × (v/100) 写
//      EnumGamePrefs.OptionsAmbientVolumeLevel / OptionsMusicVolumeLevel。
//      实证：GamePrefs 变更会通知 AmbientAudioController.OnGamePrefChanged → SetAmbientVolume（AC 10992-10994）；
//            OptionsMusicVolumeLevel 会通知 MixerController / TransitionManager 改 dmsVol（AC 12603-12605）。
//      v == 100 时直接写回基准，保证「100% 等于完全不改」。
//   ② 爆炸 / 枪声 / 丧尸 / 载具 → Harmony Postfix Audio.Manager.PlaySource(AudioSource)（AC 696191，方法体就是 src.Play()），
//      按 src.outputAudioMixerGroup?.name 的分组名前缀映射到通道（大类），再按 src.gameObject.name（prefab 名）
//      与 src.clip.name（wav 名）映射到小类，src.volume *= 有效倍数（见 FactorOfChannel）。
//      UI → Prefix Audio.Manager.PlayXUiSound(AudioClip, float)（AC 696174）改第 2 参 __1（UI 不细分）。
//      分组名来自资产实证：SFX_Explosions / SFX_WeaponFire / SFX_Weapons / SFX_Melee /
//      SFX_Zombies / SFX_Creatures / SFX_Animals / SFX_Vehicles / SFX_MotorizedIdle / SFX_MotorizedFire / SFX_UI。
//      分部名（SFX_*）在反编译全量检索命中 0 次 ⇒ 小类只能按 prefab 名 / clip 名判，规则表见 SubclassRules。
//
// 刻意不做的三件事：
//   · 不走 AudioMixer 参数（dmsVol / AllCbtVol 被 MixerController.Update 每帧重写，且资产里查不到暴露名）。
//   · 不跨程序集引用 Hub（Hub 只写同一个 cfg 文件，本插件独立读盘；没装 Hub 也能用同一份配置）。
//   · 不改 9_audio_mix.cfg 的格式（只按「中文键=整数 / 中文键=中文模式」读，注释行跳过；未知键忽略并汇总一条日志）。
//
// 热加载：ModEvents.GameUpdate 里每 0.5 秒比对文件 mtime/长度，变化即重读并重新应用（满足「变化 ≤1s 内生效」）。
// 日志：加载行（版本+两级分类+全部参数）/ 首次生效行（每大类一次，带通道名+倍数+分组名）/
//       小类首命中行（每 (大类,小类) 组合每次启动最多 1 条）/ 重载行（数值或模式变了才打）。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>原生 mod 入口。必须真实现 IModApi（否则日志出现 No ModAPI found in mod DLLs）。</summary>
public class XinAudioMixInit : IModApi
{
    public void InitMod(Mod _modInstance)
    {
        XinAudioMix.Init(_modInstance);
    }
}

public static class XinAudioMix
{
    internal const string Version = "1.1.0";
    public const string FileName = "9_audio_mix.cfg";

    // 通道编号（也是日志里的中文名索引）
    private const int CH_NONE = 0;
    private const int CH_EXPLOSION = 1;
    private const int CH_GUNFIRE = 2;
    private const int CH_ZOMBIE = 3;
    private const int CH_VEHICLE = 4;
    private const int CH_UI = 5;
    private const int CH_COUNT = 6;

    private static readonly string[] CH_NAMES = { "无", "爆炸", "枪声", "丧尸", "载具", "UI" };

    // 大类模式：整类 = 整类用大类值（小类全继承）；细分 = 每个小类各用自己的值，小类没设过就是 100%（不回落到大类值）
    private const int MODE_CLASS = 0;
    private const int MODE_SUB = 1;
    private static readonly string[] MODE_NAMES = { "整类", "细分" };
    private static readonly int[] chMode = { MODE_CLASS, MODE_CLASS, MODE_CLASS, MODE_CLASS, MODE_CLASS, MODE_CLASS };

    // 小类编号表：小类编号 = SUBCLS[大类][下标]，与判定表 SubclassRules 里的编号一一对应
    private const int SUB_OTHER = 0;
    // 爆炸：0 其他 / 1 手雷 / 2 装药 / 3 尸爆 / 4 燃烧瓶 / 5 自爆丧尸
    private static readonly string[][] SUBCLS =
    {
        new string[0],                                                     // 0 无
        new[] { "其他", "手雷", "装药", "尸爆", "燃烧瓶", "自爆丧尸" },       // 1 CH_EXPLOSION
        new[] { "其他", "玩家枪械", "玩家抑制枪械", "炮塔", "丧尸远程" },      // 2 CH_GUNFIRE
        new[] { "其他", "僵尸", "动物" },                                    // 3 CH_ZOMBIE
        new[] { "其他", "载具" },                                            // 4 CH_VEHICLE
        new string[0],                                                     // 5 CH_UI —— 不细分
    };
    private const int SUBCOUNT = 6;   // 每个大类最多 6 个小类（爆炸）
    private const int SUB_HIT_COUNT = CH_COUNT * SUBCOUNT;

    // 小类滑条值（0~100，100 = 原音量）。cfg 里没这个键就不改动它（缺省 = 100）
    private static readonly int[,] vSub = new int[CH_COUNT, SUBCOUNT];
    // 本次读盘暂存：null = cfg 里没有该 (大类,小类) 的键
    private static readonly int?[,] s_pendingSub = new int?[CH_COUNT, SUBCOUNT];
    private static int s_subSetCount;                 // 本次已设值的小类个数（日志用）
    private static readonly bool[] s_subHitLogged = new bool[SUB_HIT_COUNT];

    // 滑条值（0~100，100 = 原音量）
    private static int vExplosion = 100;
    private static int vGunfire = 100;
    private static int vZombie = 100;
    private static int vAmbience = 100;
    private static int vUi = 100;
    private static int vVehicle = 100;
    private static int vMusic = 100;

    // 插件加载时的 GamePrefs 基准（100% 时写回这套值）
    private static float baseAmbience = 1f;
    private static float baseMusic = 0.6f;
    private static bool baseCaptured;

    private static string s_modPath;
    private static string s_cfgPath;
    private static DateTime s_lastWriteUtc = DateTime.MinValue;
    private static long s_lastLen = -1;
    private static float s_nextPollAt;

    // 分组名 → 通道号 的缓存（含「无」的负缓存）
    private static readonly Dictionary<string, int> s_groupCache = new Dictionary<string, int>(16);
    // AudioSource.instanceId → 上一次乘上去的倍数（防止同一个源被重复 Play 时多次相乘）
    private static readonly Dictionary<int, float> s_applied = new Dictionary<int, float>(256);
    private static readonly bool[] s_channelLogged = new bool[CH_COUNT];

    // ── 启动 ────────────────────────────────────────────────────────────────
    public static void Init(Mod _modInstance)
    {
        try
        {
            s_modPath = ResolvePath(_modInstance);
            s_cfgPath = string.IsNullOrEmpty(s_modPath) ? null : Path.Combine(s_modPath, FileName);

            CaptureBasePrefs();
            ReadCfg(true);
            ApplyPrefs("启动");

            ProbeMixer("启动");

            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.GameShutdown.RegisterHandler(OnGameShutdown);

            Harmony harmony = new Harmony("com.zzz.xinaudiomix");
            int ok = 0, total = 0;
            total++;
            try { harmony.PatchAll(typeof(Patch_AudioManager_PlaySource)); ok++; }
            catch (Exception e) { XinLog.Err("挂载 Audio.Manager.PlaySource 失败: " + e.Message); }
            total++;
            try { harmony.PatchAll(typeof(Patch_AudioManager_PlayXUiSound)); ok++; }
            catch (Exception e) { XinLog.Err("挂载 Audio.Manager.PlayXUiSound 失败: " + e.Message); }

            XinLog.Info("v" + Version + " 已加载：配置="
                + (s_cfgPath == null ? "（未定位到模组根目录）" : s_cfgPath)
                + "；基准(插件加载时) 环境=" + F(baseAmbience) + " 音乐=" + F(baseMusic)
                + "；当前滑条 爆炸=" + vExplosion + "% 枪声=" + vGunfire + "% 丧尸=" + vZombie
                + "% 环境=" + vAmbience + "% UI=" + vUi + "% 载具=" + vVehicle + "% 音乐=" + vMusic + "%"
                + "；两级分类：大类 + 小类（prefab/clip 判定）"
                + "；模式 爆炸=" + MODE_NAMES[chMode[CH_EXPLOSION]] + " 枪声=" + MODE_NAMES[chMode[CH_GUNFIRE]]
                + " 丧尸=" + MODE_NAMES[chMode[CH_ZOMBIE]] + " 载具=" + MODE_NAMES[chMode[CH_VEHICLE]]
                + (s_subSetCount == 0 ? "；小类：cfg 未设任何小类值（细分模式下按 100%）" : "；小类已设 " + s_subSetCount + " 个")
                + "；环境/音乐→GamePrefs，爆炸/枪声/丧尸/载具→PlaySource 分组名+小类缩放，UI→PlayXUiSound"
                + "；热加载=轮询 mtime(0.5s)"
                + "；Harmony patch " + ok + "/" + total);
        }
        catch (Exception e)
        {
            XinLog.Err("初始化失败: " + e.Message);
        }
    }

    /// <summary>模组根目录：优先 _modInstance.Path（内含 ModInfo.xml），退回 ModsBasePath+FolderName，最后退回本 DLL 所在目录。</summary>
    private static string ResolvePath(Mod _modInstance)
    {
        try
        {
            if (_modInstance != null && !string.IsNullOrEmpty(_modInstance.Path)
                && File.Exists(Path.Combine(_modInstance.Path, "ModInfo.xml")))
                return _modInstance.Path;
        }
        catch (Exception) { }

        try
        {
            string b = ModManager.ModsBasePath;
            string f = _modInstance == null ? null : _modInstance.FolderName;
            if (!string.IsNullOrEmpty(b) && !string.IsNullOrEmpty(f))
            {
                string c = Path.Combine(b, f);
                if (Directory.Exists(c)) return c;
            }
        }
        catch (Exception) { }

        try
        {
            string loc = typeof(XinAudioMix).Assembly.Location;
            if (!string.IsNullOrEmpty(loc)) return Path.GetDirectoryName(loc);
        }
        catch (Exception) { }

        return null;
    }

    /// <summary>记录基准 GamePrefs。之后的缩放全部基于这一套值 ⇒ 100% 时能精确写回。</summary>
    private static void CaptureBasePrefs()
    {
        try
        {
            baseAmbience = GamePrefs.GetFloat(EnumGamePrefs.OptionsAmbientVolumeLevel);
            baseMusic = GamePrefs.GetFloat(EnumGamePrefs.OptionsMusicVolumeLevel);
            baseCaptured = true;
        }
        catch (Exception e)
        {
            baseCaptured = false;
            XinLog.Err("读 GamePrefs 基准失败（环境/音乐将不生效，其余通道不受影响）: " + e.Message);
        }
    }

    // ── 配置读取 / 热加载 ───────────────────────────────────────────────────
    /// <summary>读 9_audio_mix.cfg。UTF8（detect BOM=true）⇒ 有无 BOM 都能读；只认「中文键=整数」。</summary>
    private static void ReadCfg(bool atStartup)
    {
        if (string.IsNullOrEmpty(s_cfgPath)) return;

        int oE, oG, oZ, oA, oU, oV, oM;
        oE = vExplosion; oG = vGunfire; oZ = vZombie; oA = vAmbience; oU = vUi; oV = vVehicle; oM = vMusic;
        int[] oMode = { chMode[0], chMode[1], chMode[2], chMode[3], chMode[4], chMode[5] };
        for (int n = 0; n < CH_COUNT; n++)
            for (int k = 0; k < SUBCLS[n].Length; k++) s_pendingSub[n, k] = null;
        string[] unknownKeys = null;
        int unknownCount = 0;
        int modeBad = 0;

        try
        {
            if (!File.Exists(s_cfgPath))
            {
                // 文件缺失：保持 100%（不改声音），并发一条提示让玩家知道落点在哪
                if (atStartup) XinLog.Warn("未找到 " + s_cfgPath + "（本次全部按 100% 即不改声音处理）");
                return;
            }

            string[] lines = File.ReadAllLines(s_cfgPath, new UTF8Encoding(false));
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                // ① 大类键：7 条旧键原样保留（爆炸/枪声/丧尸/环境/UI|界面/载具/音乐）
                int n;
                bool isInt = int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                if (isInt) n = Clamp(n);
                if (isInt && k == "爆炸") { vExplosion = n; continue; }
                if (isInt && k == "枪声") { vGunfire = n; continue; }
                if (isInt && k == "丧尸") { vZombie = n; continue; }
                if (isInt && k == "环境") { vAmbience = n; continue; }
                if (isInt && (k == "UI" || k == "界面")) { vUi = n; continue; }
                if (isInt && k == "载具") { vVehicle = n; continue; }
                if (isInt && k == "音乐") { vMusic = n; continue; }

                // ② 模式键 "<大类>_模式" = 整类 | 细分（缺省或无法解析 ⇒ 整类）
                int ch = ChannelIndexOfKey(k, out string rest);
                if (ch > CH_NONE && rest == "_模式")
                {
                    if (val == "细分") chMode[ch] = MODE_SUB;
                    else if (val == "整类") chMode[ch] = MODE_CLASS;
                    else
                    {
                        chMode[ch] = MODE_CLASS;          // 空值或拼错 ⇒ 整类（旧配置零退化）
                        if (val.Length > 0) modeBad++;
                    }
                    continue;
                }

                // ③ 小类键 "<大类>_<小类名>" = 0-100
                if (ch > CH_NONE && rest != null && rest.Length > 1)
                {
                    string[] subs = SUBCLS[ch];
                    for (int i = 0; i < subs.Length; i++)
                    {
                        if (rest.Substring(1) != subs[i]) continue;
                        if (isInt) s_pendingSub[ch, i] = n;      // 非整数 ⇒ 忽略（保持上一次的值）
                        ch = -1;                                  // 命中，不再计入未知键
                        break;
                    }
                    if (ch == -1) continue;
                }

                // ④ 其它：未知键忽略并汇总成一条日志（同一键只记一次）
                if (unknownKeys == null || Array.IndexOf(unknownKeys, k) < 0)
                {
                    if (unknownKeys == null) unknownKeys = new string[8];
                    if (unknownCount == unknownKeys.Length) Array.Resize(ref unknownKeys, unknownCount * 2);
                    unknownKeys[unknownCount++] = k;
                }
            }

            MarkFileState();
        }
        catch (Exception e)
        {
            XinLog.Err("读 " + s_cfgPath + " 失败（沿用上一次的值）: " + e.Message);
            return;
        }

        // 小类值一次性提交（cfg 里没有的键 ⇒ 100%，不回落到大类值）
        int subChanged = 0;
        s_subSetCount = 0;
        for (int n = 0; n < CH_COUNT; n++)
        {
            for (int k = 0; k < SUBCLS[n].Length; k++)
            {
                int newV = s_pendingSub[n, k].HasValue ? s_pendingSub[n, k].Value : 100;
                if (s_pendingSub[n, k].HasValue) s_subSetCount++;   // 本键已设值（日志统计用）
                if (vSub[n, k] != newV) { vSub[n, k] = newV; subChanged++; }
            }
        }

        if (modeBad > 0)
            XinLog.Warn("有 " + modeBad + " 个模式键取值不是「整类/细分」，已按「整类」处理");

        if (unknownCount > 0)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < unknownCount; i++)
            {
                if (i > 0) sb.Append('、');
                sb.Append(unknownKeys[i]);
            }
            XinLog.Warn("配置含 " + unknownCount + " 个未知键（已忽略）: " + sb);
        }

        if (!atStartup)
        {
            string diff = "";
            if (oE != vExplosion) diff += " 爆炸 " + oE + "→" + vExplosion;
            if (oG != vGunfire) diff += " 枪声 " + oG + "→" + vGunfire;
            if (oZ != vZombie) diff += " 丧尸 " + oZ + "→" + vZombie;
            if (oA != vAmbience) diff += " 环境 " + oA + "→" + vAmbience;
            if (oU != vUi) diff += " UI " + oU + "→" + vUi;
            if (oV != vVehicle) diff += " 载具 " + oV + "→" + vVehicle;
            if (oM != vMusic) diff += " 音乐 " + oM + "→" + vMusic;
            for (int n = 1; n < CH_COUNT; n++)
                if (oMode[n] != chMode[n]) diff += " " + CH_NAMES[n] + "模式 " + MODE_NAMES[oMode[n]] + "→" + MODE_NAMES[chMode[n]];
            if (subChanged > 0) diff += " 小类 " + subChanged + " 项";

            if (diff.Length > 0)
                XinLog.Info("配置已重载（文件被改写，0.5s 轮询命中）：" + diff.Trim()
                    + "；环境/音乐已按新倍数写回 GamePrefs，其余通道/小类下一个音效即生效");
            else if (unknownCount > 0 || modeBad > 0)
                XinLog.Info("配置文件有写入：数值未变，仅上述键有问题（已按容错规则处理）");
            else
                XinLog.Info("配置文件有写入但数值未变（跳过）");
        }
    }

    private static void MarkFileState()
    {
        try
        {
            if (!string.IsNullOrEmpty(s_cfgPath) && File.Exists(s_cfgPath))
            {
                s_lastWriteUtc = File.GetLastWriteTimeUtc(s_cfgPath);
                s_lastLen = new FileInfo(s_cfgPath).Length;
            }
        }
        catch (Exception) { s_lastWriteUtc = DateTime.MinValue; s_lastLen = -1; }
    }

    private static bool FileChanged()
    {
        try
        {
            if (string.IsNullOrEmpty(s_cfgPath) || !File.Exists(s_cfgPath)) return false;
            if (File.GetLastWriteTimeUtc(s_cfgPath) != s_lastWriteUtc) return true;
            if (new FileInfo(s_cfgPath).Length != s_lastLen) return true;
        }
        catch (Exception) { }
        return false;
    }

    private static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            float now = Time.realtimeSinceStartup;
            if (now < s_nextPollAt) return;
            s_nextPollAt = now + 0.5f;

            if (FileChanged())
            {
                ReadCfg(false);
                ApplyPrefs("热加载");
            }

            // Master 在启动早期可能还没加载：一旦拿到就补一次探测（只补一次，不刷屏）
            if (!s_probeDone)
            {
                ProbeMixer("迟到");
                s_probeDone = true;
            }
        }
        catch (Exception e)
        {
            XinLog.Err("热加载轮询异常: " + e.Message);
        }
    }

    private static bool s_probeDone;

    // ── 环境 / 音乐：GamePrefs 路线 ─────────────────────────────────────────
    private static void ApplyPrefs(string reason)
    {
        if (!baseCaptured) return;
        try
        {
            float aTarget = (vAmbience >= 100) ? baseAmbience : baseAmbience * (vAmbience / 100f);
            float mTarget = (vMusic >= 100) ? baseMusic : baseMusic * (vMusic / 100f);

            bool aChanged = SetPref(EnumGamePrefs.OptionsAmbientVolumeLevel, aTarget);
            bool mChanged = SetPref(EnumGamePrefs.OptionsMusicVolumeLevel, mTarget);

            if (aChanged || mChanged)
            {
                string msg = "应用（" + reason + "）：";
                if (aChanged) msg += "环境 " + F(baseAmbience) + "→" + F(aTarget) + "（滑条 " + vAmbience + "%） ";
                if (mChanged) msg += "音乐 " + F(baseMusic) + "→" + F(mTarget) + "（滑条 " + vMusic + "%）";
                XinLog.Info(msg.TrimEnd());
            }
        }
        catch (Exception e)
        {
            XinLog.Err("写 GamePrefs 失败（环境/音乐未生效）: " + e.Message);
        }
    }

    /// <summary>值确实变了才 Set（GamePrefs.Set 会通知 AmbientAudioController / MixerController 实时改声）。</summary>
    private static bool SetPref(EnumGamePrefs pref, float value)
    {
        float cur = GamePrefs.GetFloat(pref);
        if (Math.Abs(cur - value) < 0.0001f) return false;
        GamePrefs.Set(pref, value);
        return true;
    }

    // ── 爆炸 / 枪声 / 丧尸 / 载具 / UI：Harmony 路线 ────────────────────────
    internal static void OnPlaySource(AudioSource src)
    {
        if (src == null) return;
        try
        {
            int ch = ChannelOf(src);
            if (ch == CH_NONE) return;

            int sub = SubclassOf(ch, src);
            float f = FactorOfChannel(ch, sub);
            int id = src.GetInstanceID();
            float prev;
            bool had = s_applied.TryGetValue(id, out prev);

            float before = src.volume;
            float orig;
            if (had && prev > 0.0001f) orig = before / prev;   // 先还原上一次的乘法，避免重复 Play 时叠加
            else orig = before;

            float after = orig * f;
            src.volume = after;
            s_applied[id] = f;

            if (!s_channelLogged[ch] && Math.Abs(f - 1f) > 0.001f)
            {
                s_channelLogged[ch] = true;
                AudioMixerGroup g = src.outputAudioMixerGroup;
                XinLog.Info("已生效：通道=" + CH_NAMES[ch] + " 模式=" + MODE_NAMES[chMode[ch]]
                    + " 倍数=" + f.ToString("0.00", CultureInfo.InvariantCulture)
                    + " 分组=" + (g == null ? "(无)" : g.name)
                    + " 音量=" + F(before) + "→" + F(after)
                    + "（音箱 " + src.name + "）");
            }

            // 小类首命中：每 (大类,小类) 组合每次启动最多一条，写清判定依据（prefab 名 + clip 名）
            if (sub >= 0 && sub < SUBCLS[ch].Length)
            {
                int slot = ch * SUBCOUNT + sub;
                if (!s_subHitLogged[slot])
                {
                    s_subHitLogged[slot] = true;
                    string prefab = src.gameObject == null ? "(无)" : src.gameObject.name;
                    string clip = src.clip == null ? "(无)" : src.clip.name;
                    XinLog.Info("audio subclass hit -> " + CH_NAMES[ch] + "/" + SUBCLS[ch][sub]
                        + "; src=" + prefab + "; clip=" + clip);
                }
            }

            if (s_applied.Count > 4096) s_applied.Clear();   // 只是个防无上限增长的兜底
        }
        catch (Exception e)
        {
            XinLog.Err("PlaySource 缩放异常（本次放行原音量）: " + e.Message);
        }
    }

    internal static void OnPlayXUiSound(ref float volume)
    {
        try
        {
            float f = FactorOf(CH_UI);
            if (Math.Abs(f - 1f) < 0.001f) return;
            float before = volume;
            volume = before * f;
            if (!s_channelLogged[CH_UI])
            {
                s_channelLogged[CH_UI] = true;
                XinLog.Info("已生效：通道=UI 倍数=" + f.ToString("0.00", CultureInfo.InvariantCulture)
                    + " 分组=UIAudioSource(PlayXUiSound)" + " 音量=" + F(before) + "→" + F(volume));
            }
        }
        catch (Exception e)
        {
            XinLog.Err("PlayXUiSound 缩放异常（本次放行原音量）: " + e.Message);
        }
    }

    /// <summary>大类滑条值（0~100）。</summary>
    private static int ClassValue(int ch)
    {
        switch (ch)
        {
            case CH_EXPLOSION: return vExplosion;
            case CH_GUNFIRE: return vGunfire;
            case CH_ZOMBIE: return vZombie;
            case CH_VEHICLE: return vVehicle;
            case CH_UI: return vUi;
            default: return 100;
        }
    }

    /// <summary>UI 通道（无小类）的倍数：直接用大类值，不受模式影响。环境/音乐走 GamePrefs，不在此列。</summary>
    private static float FactorOf(int ch)
    {
        return ToFactor(ClassValue(ch));
    }

    /// <summary>
    /// 有效倍数的唯一解析点（两级互斥规则）。三种输入：
    ///   ① 模式「整类」（或该通道没有小类）⇒ 用大类值，小类值一概不看；
    ///   ② 模式「细分」且该 (大类,小类) 在 cfg 里设过值 ⇒ 用该小类值；
    ///   ③ 模式「细分」且该小类从未设过值 ⇒ 100%（按互斥语义不回落到大类值）。
    /// </summary>
    private static float FactorOfChannel(int ch, int sub)
    {
        if (ch <= CH_NONE || ch >= CH_COUNT) return 1f;
        if (chMode[ch] == MODE_SUB && sub >= 0 && sub < SUBCLS[ch].Length)
            return ToFactor(vSub[ch, sub]);
        return ToFactor(ClassValue(ch));
    }

    private static float ToFactor(int v)
    {
        if (v >= 100) return 1f;
        if (v <= 0) return 0f;
        return v / 100f;
    }

    /// <summary>按 outputAudioMixerGroup 的分组名前缀判通道；结果按分组名缓存（含负缓存）。</summary>
    private static int ChannelOf(AudioSource src)
    {
        AudioMixerGroup g = src.outputAudioMixerGroup;
        if (g == null) return CH_NONE;
        string name = g.name;
        if (string.IsNullOrEmpty(name)) return CH_NONE;

        int cached;
        if (s_groupCache.TryGetValue(name, out cached)) return cached;

        int ch = MatchGroup(name);
        s_groupCache[name] = ch;
        return ch;
    }

    /// <summary>分组名 → 大类（分组名表，顺序即优先级）。</summary>
    private static readonly GroupRule[] GroupRules =
    {
        new GroupRule(CH_EXPLOSION, "SFX_Explosions"),
        new GroupRule(CH_GUNFIRE, "SFX_WeaponFire"),
        new GroupRule(CH_GUNFIRE, "SFX_Weapons"),
        new GroupRule(CH_GUNFIRE, "SFX_Melee"),
        new GroupRule(CH_ZOMBIE, "SFX_Zombies"),
        new GroupRule(CH_ZOMBIE, "SFX_Creatures"),
        new GroupRule(CH_ZOMBIE, "SFX_Animals"),
        new GroupRule(CH_VEHICLE, "SFX_Vehicles"),
        new GroupRule(CH_VEHICLE, "SFX_MotorizedIdle"),
        new GroupRule(CH_VEHICLE, "SFX_MotorizedFire"),
    };

    private sealed class GroupRule
    {
        internal readonly int Channel;
        internal readonly string Prefix;
        internal GroupRule(int channel, string prefix) { Channel = channel; Prefix = prefix; }
    }

    private static int MatchGroup(string name)
    {
        for (int i = 0; i < GroupRules.Length; i++)
            if (Starts(name, GroupRules[i].Prefix)) return GroupRules[i].Channel;

        return CH_NONE;   // SFX_Ambient / SFX_Env / SFX_Weather 走 GamePrefs 的环境项；SFX_UI 走 PlayXUiSound
    }

    // ── 小类判定：规则表 + 按表遍历（顺序即优先级，命中即停）──────────────────
    // 仅两段信号：src.gameObject.name（AudioSource prefab 名，sounds.xml 共 97 种）与 src.clip.name（wav 名）。
    // outputAudioMixerGroup 的分部名 SFX_* 在反编译全量检索命中 0 次 ⇒ 小类不能靠分组名判。

    private const int M_GO_EQUALS = 0;        // prefab 名 == A
    private const int M_GO_STARTS = 1;        // prefab 名以 A 开头
    private const int M_GO_IN_SET = 2;        // prefab 名 ∈ 逗号分隔集合 A
    private const int M_CLIP_STARTS = 3;      // clip 名以 A 开头
    private const int M_CLIP_CONTAINS = 4;    // clip 名包含 A（A 里可用 "|" 写多个候选）
    private const int M_CLIP_REGEX = 5;       // clip 名整体匹配正则 A
    private const int M_CLIP_NOT_STARTS = 6;  // clip 名不以 A 开头（A 里可用 "|" 写多个候选）
    private const int M_PREFAB_ANY = 7;       // 无条件（兜底）

    private sealed class SubRule
    {
        internal readonly int Channel;   // 大类通道号（只在该大类上生效）
        internal readonly int Sub;       // 小类编号（= SUBCLS[Channel] 下标）
        internal readonly int Kind;      // A 的判定类型 M_*
        internal readonly string A;      // A 参数
        internal readonly int KindB;     // B 的判定类型（M_PREFAB_ANY = 无附加条件）
        internal readonly string B;      // B 参数
        internal readonly Regex Rx;      // Kind/KindB == M_CLIP_REGEX 时预编译

        internal SubRule(int channel, int sub, int kind, string a, int kindB, string b)
        {
            Channel = channel; Sub = sub; Kind = kind; A = a; KindB = kindB; B = b;
            if (kind == M_CLIP_REGEX) Rx = new Regex(a, RegexOptions.CultureInvariant);
            else if (kindB == M_CLIP_REGEX) Rx = new Regex(b, RegexOptions.CultureInvariant);
        }
    }

    /// <summary>判定表。顺序 = 任务书给的表（先精确后兜底）：枪声 → 爆炸 → 丧尸 → 载具。</summary>
    private static readonly SubRule[] SubclassRules =
    {
        // 枪声（同属枪声大类，玩家枪械与炮塔共用 prefab ⇒ 靠 clip 名分开）
        // 抑制版（clip 含 _s_fire）必须先判，否则会被下面的玩家枪械规则整批吃掉（编号见 SUBCLS[2]）
        new SubRule(CH_GUNFIRE, 2, M_GO_EQUALS, "AudioSource_WeaponFire", M_CLIP_CONTAINS, "_s_fire"),              // 玩家抑制枪械
        new SubRule(CH_GUNFIRE, 1, M_GO_EQUALS, "AudioSource_WeaponFire", M_CLIP_NOT_STARTS, "turret|junkturret"),  // 玩家枪械（兜底：其余 WeaponFire clip）
        new SubRule(CH_GUNFIRE, 3, M_GO_EQUALS, "AudioSource_JunkWeaponFire", M_PREFAB_ANY, null),                  // 炮塔
        new SubRule(CH_GUNFIRE, 3, M_CLIP_CONTAINS, "turret_fire|junkturret_fire", M_PREFAB_ANY, null),             // 炮塔
        new SubRule(CH_GUNFIRE, 4, M_GO_EQUALS, "AudioSource_ZombieMutated", M_CLIP_CONTAINS, "_ranged"),           // 丧尸远程
        new SubRule(CH_GUNFIRE, SUB_OTHER, M_PREFAB_ANY, null, M_PREFAB_ANY, null),                                 // 其他

        // 爆炸
        new SubRule(CH_EXPLOSION, 1, M_CLIP_STARTS, "explosion_grenade", M_PREFAB_ANY, null),                       // 手雷
        new SubRule(CH_EXPLOSION, 2, M_CLIP_STARTS, "explosion_charge", M_PREFAB_ANY, null),                        // 装药
        new SubRule(CH_EXPLOSION, 3, M_CLIP_STARTS, "explosion_body", M_PREFAB_ANY, null),                          // 尸爆
        new SubRule(CH_EXPLOSION, 4, M_CLIP_STARTS, "molotov_explode", M_PREFAB_ANY, null),                         // 燃烧瓶
        new SubRule(CH_EXPLOSION, 5, M_CLIP_STARTS, "hulkexplode", M_PREFAB_ANY, null),                             // 自爆丧尸（含 hulkexplodewarning）
        new SubRule(CH_EXPLOSION, SUB_OTHER, M_GO_EQUALS, "AudioSource_Explosion", M_PREFAB_ANY, null),             // 其他
        new SubRule(CH_EXPLOSION, SUB_OTHER, M_CLIP_REGEX, "^explosion[123]", M_PREFAB_ANY, null),                  // 其他

        // 丧尸
        new SubRule(CH_ZOMBIE, 1, M_GO_STARTS, "AudioSource_Zombie", M_PREFAB_ANY, null),                           // 僵尸
        new SubRule(CH_ZOMBIE, 2, M_GO_IN_SET, "AudioSource_Creatures,AudioSource_CreaturesLG,AudioSource_Creatures100Meter,AudioSource_CreatureSenseAlert", M_PREFAB_ANY, null),  // 动物
        new SubRule(CH_ZOMBIE, SUB_OTHER, M_PREFAB_ANY, null, M_PREFAB_ANY, null),                                  // 其他

        // 载具
        new SubRule(CH_VEHICLE, 1, M_GO_EQUALS, "AudioSource_Vehicle", M_PREFAB_ANY, null),                         // 载具
        new SubRule(CH_VEHICLE, 1, M_CLIP_CONTAINS, "minibike|suv|gyro|vehicle", M_PREFAB_ANY, null),               // 载具
        new SubRule(CH_VEHICLE, SUB_OTHER, M_PREFAB_ANY, null, M_PREFAB_ANY, null),                                 // 其他
    };

    /// <summary>按判定表求小类编号；通道无小类（UI / CH_NONE）返回 -1。</summary>
    private static int SubclassOf(int ch, AudioSource src)
    {
        if (ch <= CH_NONE || ch >= CH_COUNT || SUBCLS[ch].Length == 0) return -1;
        try
        {
            string go = src.gameObject == null ? null : src.gameObject.name;
            string clip = src.clip == null ? null : src.clip.name;

            for (int i = 0; i < SubclassRules.Length; i++)
            {
                SubRule r = SubclassRules[i];
                if (r.Channel != ch) continue;
                if (Hit(r.Kind, r.A, r.Rx, go, clip) && Hit(r.KindB, r.B, r.Rx, go, clip)) return r.Sub;
            }
        }
        catch (Exception e)
        {
            XinLog.Err("小类判定异常（本次按大类值缩放）: " + e.Message);
        }
        return SUB_OTHER;
    }

    private static bool Hit(int kind, string a, Regex rx, string go, string clip)
    {
        switch (kind)
        {
            case M_PREFAB_ANY: return true;
            case M_GO_EQUALS: return go != null && a != null && go.Equals(a, StringComparison.OrdinalIgnoreCase);
            case M_GO_STARTS: return go != null && a != null && Starts(go, a);
            case M_GO_IN_SET:
                if (go == null || a == null) return false;
                foreach (string t in a.Split(','))
                    if (t.Length > 0 && go.Equals(t, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            case M_CLIP_STARTS: return clip != null && a != null && Starts(clip, a);
            case M_CLIP_CONTAINS:
                if (clip == null || a == null) return false;
                foreach (string t in a.Split('|'))
                    if (t.Length > 0 && clip.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                return false;
            case M_CLIP_NOT_STARTS:
                if (clip == null || a == null) return false;
                foreach (string t in a.Split('|'))
                    if (t.Length > 0 && Starts(clip, t)) return false;
                return true;
            case M_CLIP_REGEX: return clip != null && rx != null && rx.IsMatch(clip);
            default: return false;
        }
    }

    /// <summary>大类键前缀（下标 = 通道号）。环境 / 音乐没有小类，不进这张表。</summary>
    private static readonly string[] KEY_PREFIX = { null, "爆炸", "枪声", "丧尸", "载具", "UI" };

    /// <summary>「中文键」→ 大类通道号（用于 "_模式" 与小类键）；rest 为其后的 "_xxx"；不是大类前缀返回 CH_NONE。</summary>
    private static int ChannelIndexOfKey(string k, out string rest)
    {
        rest = null;
        for (int ch = 1; ch < CH_COUNT; ch++)
        {
            string nm = KEY_PREFIX[ch];
            if (nm == null || !k.StartsWith(nm, StringComparison.Ordinal)) continue;
            rest = k.Substring(nm.Length);
            return ch;
        }
        if (k.StartsWith("界面", StringComparison.Ordinal)) { rest = k.Substring(2); return CH_UI; }
        return CH_NONE;
    }

    private static bool Starts(string s, string prefix)
    {
        return s.Length >= prefix.Length && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    // ── 混音器硬探测（只打日志，不改任何 mixer 参数）────────────────────────
    private static void ProbeMixer(string when)
    {
        try
        {
            AudioMixer m = DynamicMusic.MixerController.Master;
            if (m == null)
            {
                XinLog.Warn("混音器探测（" + when + "）：DynamicMusic.MixerController.Master = null"
                    + "（该字段在音频初始化时由 DataLoader.LoadAsset(\"@:Sound_Mixers/MasterAudioMixer.mixer\") 赋值，"
                    + "此刻尚未就绪；本插件不用 mixer 参数，缩放不受影响）");
                return;
            }

            bool bDms = m.GetFloat("dmsVol", out float fDms);
            bool bCbt = m.GetFloat("AllCbtVol", out float fCbt);
            bool bAmb = m.GetFloat("ambVol", out float fAmb);
            bool bCut = m.GetFloat("dmsCutOff", out float fCut);

            XinLog.Info("混音器探测（" + when + "）：Master=" + m.name
                + "；dmsVol=" + bDms + "(" + F(fDms) + ")"
                + " AllCbtVol=" + bCbt + "(" + F(fCbt) + ")"
                + " ambVol=" + bAmb + "(" + F(fAmb) + ")"
                + " dmsCutOff=" + bCut + "(" + F(fCut) + ")"
                + "（true=参数名在资产里存在；本插件不写这些参数，仅记录证据）");
        }
        catch (Exception e)
        {
            XinLog.Warn("混音器探测（" + when + "）异常：" + e.GetType().Name + " " + e.Message);
        }
    }

    // ── 退出：把 GamePrefs 还原成基准，避免把缩放值留在设置里 ────────────────
    private static void OnGameShutdown(ref ModEvents.SGameShutdownData _data)
    {
        try
        {
            if (!baseCaptured) return;
            bool a = SetPref(EnumGamePrefs.OptionsAmbientVolumeLevel, baseAmbience);
            bool m = SetPref(EnumGamePrefs.OptionsMusicVolumeLevel, baseMusic);
            if (a || m)
                XinLog.Info("退出还原：环境/音乐音量已写回插件加载时的基准（"
                    + F(baseAmbience) + " / " + F(baseMusic) + "），不把缩放值留在设置里");
        }
        catch (Exception e)
        {
            XinLog.Err("退出还原失败: " + e.Message);
        }
    }

    // ── 工具 ────────────────────────────────────────────────────────────────
    private static int Clamp(int v)
    {
        if (v < 0) return 0;
        if (v > 100) return 100;
        return v;
    }

    private static string F(float v)
    {
        return v.ToString("0.000", CultureInfo.InvariantCulture);
    }
}

/// <summary>Audio.Manager.PlaySource(AudioSource)（AC 696191）—— 非 UI 音效的统一播放入口。</summary>
[HarmonyPatch(typeof(global::Audio.Manager), "PlaySource")]
public static class Patch_AudioManager_PlaySource
{
    private static void Postfix(AudioSource __0)
    {
        XinAudioMix.OnPlaySource(__0);
    }
}

/// <summary>Audio.Manager.PlayXUiSound(AudioClip, float)（AC 696174）—— PlayOneShot 到 GameManager.UIAudioSource。</summary>
[HarmonyPatch(typeof(global::Audio.Manager), "PlayXUiSound")]
public static class Patch_AudioManager_PlayXUiSound
{
    private static void Prefix(ref float __1)
    {
        XinAudioMix.OnPlayXUiSound(ref __1);
    }
}

/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。
/// 放在已有源文件里（该插件构建脚本用固定源清单/单文件，新建 .cs 不会被编译）。</summary>
internal static class XinLog
{
    internal const string Key = "AUDIO";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { Log.Out(Prefix + msg); }
    internal static void Warn(string msg) { Log.Warning(Prefix + msg); }
    internal static void Err(string msg) { Log.Error(Prefix + msg); }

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
        Log.Warning("「XinMod_" + Key + "_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

