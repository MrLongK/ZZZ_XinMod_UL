using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · 07-001 AutoBackup v1.2.0
// v1.0.0：只有「退出游戏时」备份（ModEvents.GameShutdown）。
// v1.1.0：新增「游戏内周期备份」（ModEvents.GameUpdate + 真实时间计时），外部计划任务因此可以删掉。
// v1.2.0：① 保留份数 5 → 10（周期与退出共用同一套轮转）；
//         ② 新增「土地征用区块单独备份」—— 把玩家领地石（PersistentPlayerData.LPBlocks）覆盖范围内的
//            所有 Region 文件 r.<rx>.<rz>.7rg 复制到独立目录，防止改 mod 导致庇护所/领地区块损坏后无法回滚。
//            为什么用领地石而不是睡袋：睡袋只护一小块“重生点”，不覆盖整块领地；
//            领地石（土地征用块）才是玩家真正要保护的建筑范围。
//   计时用 Time.realtimeSinceStartup（真实时间），不用游戏内时间：用户要的是「每 N 分钟」墙钟。
// ============================================================================

public static class HubSwitchApi
{
    private const string Id = "system.auto_backup";
    private const string FileName = "7_AutoBackup.cfg";

    private static string configPath;
    private static bool enabled = true;

    // 周期备份配置
    internal static int IntervalMinutes = 30;
    internal static int MaxBackups = 10;
    internal static bool OnlyWhilePlaying = true;

    // v1.2.0 土地征用区块单独备份
    internal static bool ClaimRegion = true;

    internal static void Init(string modPath)
    {
        try { configPath = Path.Combine(modPath ?? string.Empty, FileName); }
        catch { configPath = FileName; }

        try
        {
            if (File.Exists(configPath))
            {
                foreach (string raw in File.ReadAllLines(configPath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    bool b;
                    int i;
                    if (k.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(v, out b)) enabled = b;
                    }
                    else if (k.Equals("IntervalMinutes", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(v, out i)) IntervalMinutes = i;
                    }
                    else if (k.Equals("MaxBackups", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(v, out i)) MaxBackups = i;
                    }
                    else if (k.Equals("OnlyWhilePlaying", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(v, out b)) OnlyWhilePlaying = b;
                    }
                    else if (k.Equals("ClaimRegion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(v, out b)) ClaimRegion = b;
                    }
                }
            }
            else
            {
                WriteConfig();   // 首次运行：落一份带注释的默认配置
            }
        }
        catch (Exception e) { XinLog.Warn("读取配置失败（使用默认值）：" + e.Message); }

        // 范围保护（与 cfg 注释一致）
        if (IntervalMinutes < 5) IntervalMinutes = 5;
        if (IntervalMinutes > 240) IntervalMinutes = 240;
        if (MaxBackups < 1) MaxBackups = 1;
        if (MaxBackups > 200) MaxBackups = 200;
    }

    internal static void WriteConfig()
    {
        try
        {
            string[] lines =
            {
                "# ZZZ_XinMod_UL / 存档自动备份（07-001 AutoBackup）v1.2.0 —— 改完重启游戏生效",
                "# 作用：游戏内每 N 分钟自动备份一次当前存档（整档轮转，保留最近 10 次），退出游戏时再备份一次；",
                "#       并把土地征用块（领地石）覆盖范围内的区块文件单独备份一份，防改 mod 把庇护所区块弄坏。",
                "",
                "# Enabled：总开关。false = 周期备份、退出备份、领地区块备份都不做",
                "Enabled=" + (enabled ? "true" : "false"),
                "",
                "# IntervalMinutes：周期备份间隔（真实分钟，范围 5-240）。只在游戏内（世界里）计时，主菜单不计",
                "IntervalMinutes=" + IntervalMinutes,
                "",
                "# MaxBackups：整档备份与领地区块备份各自的保留份数（范围 1-200），默认 10",
                "MaxBackups=" + MaxBackups,
                "",
                "# OnlyWhilePlaying：true = 只在游戏内（世界里）备份；false = 不限制（不推荐）",
                "OnlyWhilePlaying=" + (OnlyWhilePlaying ? "true" : "false"),
                "",
                "# ClaimRegion：单独备份土地征用块范围内的区块（r.<rx>.<rz>.7rg），防改 mod 导致区块损坏；",
                "#   false = 不做这项",
                "ClaimRegion=" + (ClaimRegion ? "true" : "false"),
                ""
            };
            File.WriteAllLines(configPath, lines);
        }
        catch (Exception e) { XinLog.Warn("写配置失败：" + e.Message); }
    }

    public static bool IsEnabled(string id) { return id == Id && enabled; }

    public static void SetEnabled(string id, bool value)
    {
        if (id != Id) return;
        enabled = value;
        WriteConfig();
        XinLog.Info("开关=" + value + "（已保存）");
    }
}

/// <summary>
/// 存档自动备份：游戏内周期备份 + 退出备份 + 土地征用区块单独备份。
/// 作者：Xinyu莘禹
/// 机制：ModEvents.GameUpdate（每帧，真实时间计时到点才备份）与 ModEvents.GameShutdown（退出时）。
/// </summary>
public class AutoBackupMod : IModApi
{
    public const string Version = "1.3.0";

    /// <summary>真实时间（秒）的下一周期备份时刻。</summary>
    private static float nextBackupAt;

    /// <summary>重入门闩：上一次备份未完成时不再触发新的备份。</summary>
    private static bool backupRunning;

    /// <summary>异常只报一次，避免刷屏。</summary>
    private static bool warnedOnce;

    /// <summary>「未放置土地征用块」只提示一次。</summary>
    private static bool claimNoBlockWarned;

    /// <summary>「区块文件不存在」只提示一次。</summary>
    private static bool claimMissingWarned;

    /// <summary>
    /// 一个 Region 的边长（方块）。依据：RegionFileAccessSectorBased.ChunksPerRegionPerDimension = 32（AC:300547）
    /// 且 chunk 边长 16 方块（World.toChunkXZ 用 `_v >> 4`，AC:313043）⇒ 32 × 16 = 512。
    /// </summary>
    private const int RegionBlockSize = 512;

    public void InitMod(Mod _modInstance)
    {
        try
        {
            HubSwitchApi.Init(_modInstance == null ? null : _modInstance.Path);
            ModEvents.GameShutdown.RegisterHandler(OnGameShutdown);
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            nextBackupAt = Time.realtimeSinceStartup + HubSwitchApi.IntervalMinutes * 60f;
            XinLog.Info("v" + Version + " 存档自动备份已启用：每 " + HubSwitchApi.IntervalMinutes
                + " 分钟（仅游戏内）+ 退出时，保留最近 " + HubSwitchApi.MaxBackups
                + " 份；土地征用区块备份=" + (HubSwitchApi.ClaimRegion ? "开" : "关")
                + "；备份位置=存档目录内 _自动备份，命名=MM月dd日HH时mm分的备份");
        }
        catch (Exception e)
        {
            XinLog.Err("注册备份事件失败：" + e.Message);
        }
    }

    // ---- 退出备份（v1.0.0 原有行为，未改）----------------------------------
    private void OnGameShutdown(ref ModEvents.SGameShutdownData _data)
    {
        try
        {
            if (!HubSwitchApi.IsEnabled("system.auto_backup")) return;
            BackupCurrentSave(false);
        }
        catch (Exception e)
        {
            XinLog.Err("备份存档失败：" + e.Message);
        }
    }

    // ---- 周期备份（v1.1.0 新增）--------------------------------------------
    private void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            if (!HubSwitchApi.IsEnabled("system.auto_backup")) return;

            float interval = HubSwitchApi.IntervalMinutes * 60f;
            if (interval <= 0f) return;
            float now = Time.realtimeSinceStartup;

            // 只在游戏内备份：主菜单 / 加载界面不算进间隔（顺延到进游戏后满一个间隔）
            if (HubSwitchApi.OnlyWhilePlaying && !InWorldWithPlayer())
            {
                nextBackupAt = now + interval;
                return;
            }

            if (now < nextBackupAt) return;
            if (backupRunning) return;      // 重入保护

            backupRunning = true;
            try
            {
                BackupCurrentSave(true);
            }
            finally
            {
                backupRunning = false;
                nextBackupAt = Time.realtimeSinceStartup + interval;
            }
        }
        catch (Exception e)
        {
            if (!warnedOnce)
            {
                warnedOnce = true;
                XinLog.Warn("周期备份异常（已跳过本次，后续继续尝试）：" + e.Message);
            }
        }
    }

    private static bool InWorldWithPlayer()
    {
        try
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w == null) return false;
            return w.GetPrimaryPlayer() != null;
        }
        catch { return false; }
    }

    private void BackupCurrentSave(bool periodic)
    {
        // 存档根目录（UL / 原版环境自动识别，UL 通过 UserDataFolder 指向 UndeadLegacy）
        string saveRoot = GameIO.GetSaveGameRootDir();
        if (string.IsNullOrEmpty(saveRoot) || !Directory.Exists(saveRoot))
        {
            XinLog.Warn("存档根目录不存在，跳过备份");
            return;
        }

        string worldName = GamePrefs.GetString(EnumGamePrefs.GameWorld);
        string gameName = GamePrefs.GetString(EnumGamePrefs.GameName);
        if (string.IsNullOrEmpty(worldName) || string.IsNullOrEmpty(gameName))
        {
            XinLog.Warn("未进入过世界，无当前存档，跳过备份");
            return;
        }

        string srcDir = Path.Combine(saveRoot, worldName, gameName);
        if (!Directory.Exists(srcDir))
        {
            XinLog.Warn("当前存档目录不存在：" + srcDir);
            return;
        }

        // 2026-11-14 按用户要求改口径：备份统一放进「存档自己的文件夹」里，
        // 即 Saves\<世界>\<存档>\_自动备份\<M月d日H时m分的备份>。
        // 放存档目录内部（而不是 Saves 根下）是为了避免游戏把它识别成一个"存档世界"。
        string backupBase = Path.Combine(srcDir, "_自动备份");
        Directory.CreateDirectory(backupBase);

        // 命名按用户要求：几月几日什么时候的备份；月/日/时/分补零，保证按名字排序就等于按时间排序
        string stamp = DateTime.Now.ToString("MM月dd日HH时mm分的备份");
        string dstDir = Path.Combine(backupBase, stamp);

        CopyDirectory(srcDir, dstDir);
        CleanupOldBackups(backupBase, "", HubSwitchApi.MaxBackups);

        // v1.2.0：土地征用区块单独备份（与整档备份并列、互不覆盖）
        string claimNote = null;
        if (HubSwitchApi.ClaimRegion)
        {
            try { claimNote = BackupClaimRegions(backupBase, gameName, stamp, periodic); }
            catch (Exception e)
            {
                if (!warnedOnce)
                {
                    warnedOnce = true;
                    XinLog.Warn("领地区块备份异常（已跳过，整档备份不受影响）：" + e.Message);
                }
            }
        }

        if (periodic)
            XinLog.Info("周期备份完成：" + gameName + " -> " + dstDir
                + "（保留 " + HubSwitchApi.MaxBackups + " 份"
                + (claimNote != null ? "；领地区块 " + claimNote : "") + "）");
        else
            XinLog.Info("备份完成：" + gameName + " -> " + dstDir
                + (claimNote != null ? "（领地区块 " + claimNote + "）" : ""));
    }

    // ========================================================================
    // v1.2.0：土地征用块（领地石）覆盖范围内的区块文件单独备份
    //
    // 数据来源（已核实原文出处）：
    //   · PersistentPlayerData.LPBlocks 是 public List<Vector3i>（AC:233676）
    //   · 取数据：GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(entityId)（AC:72486 的用法）
    //   · 领地半径 halfSize = GamePrefs.GetInt(EnumGamePrefs.LandClaimSize) / 2（AC:301916）
    //     （本实现取 (LandClaimSize + 1) / 2，奇数时向上取整：宁可多算一格也别少算，少算就是空洞）
    //
    // Region 覆盖判定（「沾边也算」，AABB 求交，不做单点判定）：
    //   · 领地矩形：[x-half, x+half] × [z-half, z+half]
    //   · Region 矩形：[rx*512, rx*512+511] × [rz*512, rz*512+511]
    //   · 实现上等价于把矩形覆盖的 region 索引范围全部取出来：
    //       rx ∈ [floor(minX/512), floor(maxX/512)]，rz ∈ [floor(minZ/512), floor(maxZ/512)]
    //     （边界恰好相接时 max 落在下一 region 起点，floor 会给到下一 region —— 这正是「沾边也算」的保守方向）
    //   · block → chunk：World.toChunkXZ(int _v) => _v >> 4（AC:313043，算术右移 = floor 除法，负坐标也正确）
    //   · chunk → region：RegionFileAccessSectorBased.GetRegionCoords => floor(chunkX / 32)（AC:300561）
    //   · 文件名：RegionFile.ConstructFullFilePath(dir, rX, rZ, ext) => $"{dir}/r.{rX}.{rZ}.{ext}"（AC:300043）
    //     ext 常量 RegionFileAccess.EXT = "7rg"（AC:300651）
    //   ⇒ 一个 region = 32 chunk × 16 方块 = 512 方块；领地半径只有二十来格，
    //     所以一次典型备份通常只涉及 1~2 个 region 文件。
    //
    // 运行中复制的限制：RegionFileManager 是 saveOnChunkDrop（区块卸载时才落盘），
    // 运行中复制拿到的是「磁盘版本，可能比内存旧」；退出备份（SGameShutdown）之后才保证最新。
    // ========================================================================
    private string BackupClaimRegions(string backupBase, string gameName, string stamp, bool periodic)
    {
        World world = null;
        try { world = GameManager.Instance != null ? GameManager.Instance.World : null; }
        catch { world = null; }
        if (world == null) return null;

        EntityPlayerLocal player = null;
        try { player = world.GetPrimaryPlayer(); }
        catch { player = null; }
        if (player == null) return null;

        PersistentPlayerData ppd = null;
        try
        {
            PersistentPlayerList ppm = GameManager.Instance != null ? GameManager.Instance.persistentPlayers : null;
            if (ppm != null) ppd = ppm.GetPlayerDataFromEntityID(player.entityId);
        }
        catch { ppd = null; }

        if (ppd == null || ppd.LPBlocks == null || ppd.LPBlocks.Count == 0)
        {
            if (!claimNoBlockWarned)
            {
                claimNoBlockWarned = true;
                XinLog.Info("未放置土地征用块，跳过区块备份（放一块领地石后即生效）");
            }
            return null;
        }

        // 领地半径：奇数时向上取整（宁可多算一格也别少算）
        int halfSize = (GamePrefs.GetInt(EnumGamePrefs.LandClaimSize) + 1) / 2;
        if (halfSize < 1) halfSize = 1;

        // 收集所有被覆盖的 Region（多块领地石的结果去重）
        List<int[]> regions = new List<int[]>();
        HashSet<string> seen = new HashSet<string>();
        foreach (Vector3i lp in ppd.LPBlocks)
        {
            int minX = lp.x - halfSize;
            int maxX = lp.x + halfSize;
            int minZ = lp.z - halfSize;
            int maxZ = lp.z + halfSize;

            int rx0 = FloorDiv(minX, RegionBlockSize);
            int rx1 = FloorDiv(maxX, RegionBlockSize);
            int rz0 = FloorDiv(minZ, RegionBlockSize);
            int rz1 = FloorDiv(maxZ, RegionBlockSize);

            for (int rx = rx0; rx <= rx1; rx++)
            {
                for (int rz = rz0; rz <= rz1; rz++)
                {
                    string key = rx + ":" + rz;
                    if (seen.Add(key)) regions.Add(new int[] { rx, rz });
                }
            }
        }

        if (regions.Count == 0) return null;

        string saveDir = GameIO.GetSaveGameDir();
        if (string.IsNullOrEmpty(saveDir) || !Directory.Exists(saveDir)) return null;

        string claimBase = Path.Combine(backupBase, "claim", gameName);
        Directory.CreateDirectory(claimBase);
        string dstDir = Path.Combine(claimBase, stamp);
        Directory.CreateDirectory(dstDir);

        int copied = 0;
        int missing = 0;
        foreach (int[] r in regions)
        {
            string name = "r." + r[0] + "." + r[1] + ".7rg";
            string src = Path.Combine(saveDir, name);
            if (!File.Exists(src))
            {
                missing++;
                if (!claimMissingWarned)
                {
                    claimMissingWarned = true;
                    XinLog.Warn("领地区块文件不存在，跳过：" + src);
                }
                continue;
            }
            string dst = Path.Combine(dstDir, name);
            try
            {
                File.Copy(src, dst, true);
                if (new FileInfo(dst).Length <= 0)
                {
                    XinLog.Warn("领地区块复制后为空（已删除）：" + name);
                    try { File.Delete(dst); } catch { }
                    continue;
                }
                copied++;
            }
            catch (Exception e)
            {
                if (!warnedOnce)
                {
                    warnedOnce = true;
                    XinLog.Warn("领地区块复制失败（已跳过）：" + e.Message);
                }
            }
        }

        if (copied == 0) return null;

        // 只保留最近 MaxBackups 份（与整档备份各自计数）
        CleanupOldBackups(claimBase, "", HubSwitchApi.MaxBackups);

        Vector3i first = ppd.LPBlocks[0];
        XinLog.Info("土地征用区块已备份：领地石 (" + first.x + "," + first.y + "," + first.z
            + ") 半径 " + halfSize + " 格 -> " + copied + " 个区块文件 -> " + dstDir
            + (periodic ? "（磁盘版本，可能比内存旧；改 mod 前请先正常退出一次再备份）"
                        : "（退出时保存后的最新版本）"));
        if (missing > 0)
            XinLog.Info("领地区块：有 " + missing + " 个 Region 文件不存在，已跳过（通常表示该区域从未加载过）");
        return copied + " 个文件";
    }

    /// <summary>向下取整的整数除法（负坐标也正确）。</summary>
    private static int FloorDiv(int v, int d)
    {
        int q = v / d;
        if ((v % d) != 0 && v < 0) q--;
        return q;
    }

    private void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string dir in Directory.GetDirectories(src))
        {
            // 备份目录自身不参与备份，否则下一次备份会把历史备份再复制一份（体积成倍膨胀）
            if (string.Equals(Path.GetFileName(dir), "_自动备份", StringComparison.OrdinalIgnoreCase)) continue;
            CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
        foreach (string file in Directory.GetFiles(src))
        {
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
        }
    }

    private void CleanupOldBackups(string backupBase, string prefix, int keep)
    {
        // 名字里月/日/时/分都补了零，所以名字序 = 时间序，直接按名字排序即可
        string[] dirs = Directory.GetDirectories(backupBase);
        Array.Sort(dirs, StringComparer.Ordinal);
        int removeCount = dirs.Length - keep;
        for (int i = 0; i < removeCount; i++)
        {
            try
            {
                Directory.Delete(dirs[i], true);
                XinLog.Info("清理旧备份：" + dirs[i]);
            }
            catch (Exception e)
            {
                XinLog.Warn("清理旧备份失败：" + e.Message);
            }
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "AUTOBACKUP";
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
        Log.Warning("「XinMod_AUTOBACKUP_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

