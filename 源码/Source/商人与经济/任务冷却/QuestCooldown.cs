// ============================================================================
//  商人任务冷却器（XinQuestCooldown）—— 已完成任务附近的 POI 短期内不再被商人派单
//  作者：Xinyu莘禹
//  形态：原生 mod DLL（IModApi），部署为 <模组根>\6_XinQuestCooldown.dll
//  配置：<模组根>\QuestCooldown.cfg（UTF-8 带 BOM，改完重启游戏生效）
//  数据：<存档目录>\QuestCooldown.json（与 Pets.json 同目录、同写入策略）
//
//  ┌─ 三个功能维度 = 4 个 Harmony patch 方法 ────────────────────────────────┐
//  │  登记：QuestJournal.AddPOIToTraderData —— 引擎有两个重载，挂 2 条   │
//  │  拒绝：DynamicPrefabDecorator.ValidPrefabForQuest —— 1 条 Prefix        │
//  │  汇总：EntityTrader.PopulateActiveQuests —— 1 条 Postfix                 │
//  └──────────────────────────────────────────────────────────────────────────┘
//
//  ① 登记为什么必须挂两条重载（反编译实证，见 DecompileCache\Assembly-CSharp.decompiled.cs）：
//     AC:264387  public void AddPOIToTraderData(int tier, Vector3 questGiver, Vector3 poiPosition)
//     AC:264393  public void AddPOIToTraderData(int tier, Vector2 questGiver, Vector2 poiPosition)
//     真实调用点 AC:57545 / AC:217794 / AC:256692 传的都是 quest.PositionData[...]，而
//     Quest.PositionData 的类型是 Dictionary<PositionDataTypes, Vector3>（AC:259784）
//     ⇒ 引擎实际走的是 Vector3 重载；只挂 Vector2 会变成死代码。两条都挂才全覆盖。
//
//  ② 拒绝为什么挂在 DynamicPrefabDecorator 而不是 Quest：
//     AC:239032  ValidPrefabForQuest(EntityTrader trader, PrefabInstance prefab,
//               FastTags<TagGroup.Global> questTag, List<Vector2> usedPOILocations = null,
//               int entityIDforQuests = -1, BiomeFilterTypes biomeFilterType = BiomeFilterTypes.SameBiome,
//               string biomeFilter = "")
//     是 POI 候选的唯一筛选闸门，唯一调用点 AC:239110 在 POI 搜索循环里逐个候选调用。
//     Prefix 里置 __result = false 就等于"这个候选 POI 不合规"，引擎自动试下一个候选 ——
//     我们不需要自己选点，也不需要改 Quest 的任何逻辑。
//     候选的平面坐标 = new Vector2(prefab.boundingBoxPosition.x, prefab.boundingBoxPosition.z)，
//     这正是引擎自己在 AC:239038 用的同一写法（boundingBoxPosition 的类型是 Vector3i）。
//
//  时间基准：GameManager.Instance.World.worldTime（ulong 型，24000 tick = 1 游戏日）。
//     天数取 (int)(worldTime / 24000) —— 与引擎写法逐字一致（AC:71497 校验任务完成天数用的就是它）。
//     worldTime = 0 对应第 1 天，所以日志里的 D = 该值 + 1。
//     冷却判定用 worldTime 差值（游戏内时间），不用真实时间：世界停摆/退到主菜单时
//     worldTime 不走，冷却就不会被"熬"过去，行为与玩家的天数体感一致。
//
//  容错原则：任何一条路径出错都只记日志，绝不把异常抛回引擎（宁可这次不生效，也不中断游戏）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using HarmonyLib;
using UnityEngine;

// ---- 配置（<模组根>\QuestCooldown.cfg，UTF-8 带 BOM） ----------------------

public static class QuestCooldownCfg
{
    public const string FileName = "QuestCooldown.cfg";

    /// <summary>模组根目录（由 InitMod 注入）。</summary>
    public static string ModPath;

    /// <summary>总开关。false ⇒ 4 个 patch 方法全部首行早退（不读盘 / 不写盘 / 不打日志）。</summary>
    public static bool Enabled = true;

    /// <summary>冷却半径（米，平面距离）。候选 POI 与任一已完成记录的平面距离小于它 ⇒ 拒绝。</summary>
    public static float RadiusMeters = 150f;

    /// <summary>
    /// 冷却天数（游戏内天数）。超过该天数的记录自动失效。
    /// v1.2.0：默认 2 → 30。原版 QuestJournal.UpdateLocations（AC:139978）在「已用 POI 数 >= 该 tier 全部可用 POI 数」
    /// 时会整体重置（调用方 traderData.ClearTier），等级 VI 可用 POI 少、一轮就触发；2 天的冷却网必漏，
    /// 30 天对齐社区做法（原版自身只保 5 天）。可用 0-365 调。
    /// </summary>
    public static int CooldownDays = 30;

    /// <summary>
    /// v1.2.0 防清空回退。true = 商人本次生成的任务数少于 AutoRelaxMinQuests 时，自动删掉最久未用的一批记录。
    /// false = 严格按 CooldownDays，可能出现「等级 VI 那批 POI 全在冷却 ⇒ 商人给不出任务」。
    /// </summary>
    public static bool AutoRelax = true;

    /// <summary>AutoRelax 的触发阈值：本次生成任务数小于它（默认 3）才放宽。</summary>
    public const int AutoRelaxMinQuests = 3;

    /// <summary>落盘节流间隔（真实秒）。0 = 每次登记立刻写盘。</summary>
    public static int SaveIntervalSeconds = 60;

    /// <summary>任务奖励数量倍率。<1 或 =1 视为关闭（保持引擎原数量）。</summary>
    public static int RewardQuantityMultiplier = 4;

    public static string RadiusText()
    {
        return RadiusMeters.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        v = v.Trim();
        if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "开" || v == "是") return true;
        if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "关" || v == "否") return false;
        return def;
    }

    private static int ParseInt(string v, int def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        int i;
        if (int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) return i;
        return def;
    }

    private static float ParseFloat(string v, float def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        float f;
        if (float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
        return def;
    }

    /// <summary>读配置：缺文件或坏行一律回落默认值，键名大小写不敏感，未知键忽略。</summary>
    public static void Load()
    {
        try
        {
            if (!string.IsNullOrEmpty(ModPath))
            {
                string p = Path.Combine(ModPath, FileName);
                if (File.Exists(p))
                {
                    // File.ReadAllLines + Encoding.UTF8 会自动吃掉 BOM
                    foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (k.Equals("Enabled", StringComparison.OrdinalIgnoreCase)) Enabled = ParseBool(v, Enabled);
                        else if (k.Equals("CooldownRadiusMeters", StringComparison.OrdinalIgnoreCase)) RadiusMeters = ParseFloat(v, RadiusMeters);
                        else if (k.Equals("CooldownDays", StringComparison.OrdinalIgnoreCase)) CooldownDays = ParseInt(v, CooldownDays);
                        else if (k.Equals("AutoRelax", StringComparison.OrdinalIgnoreCase)) AutoRelax = ParseBool(v, AutoRelax);
                        else if (k.Equals("SaveIntervalSeconds", StringComparison.OrdinalIgnoreCase)) SaveIntervalSeconds = ParseInt(v, SaveIntervalSeconds);
                        else if (k.Equals("RewardQuantityMultiplier", StringComparison.OrdinalIgnoreCase)) RewardQuantityMultiplier = ParseInt(v, RewardQuantityMultiplier);
                    }
                }
                else
                {
                    Save();   // 首次运行：把带注释的默认配置落成一个文件，方便用户改
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Warn("读取配置失败（改用默认值）: " + e.Message);
        }

        RadiusMeters = Mathf.Clamp(RadiusMeters, 0f, 2000f);
        CooldownDays = Mathf.Clamp(CooldownDays, 0, 365);
        SaveIntervalSeconds = Mathf.Clamp(SaveIntervalSeconds, 0, 3600);
        RewardQuantityMultiplier = Mathf.Clamp(RewardQuantityMultiplier, 1, 50);
    }

    public static void Save()
    {
        try
        {
            if (string.IsNullOrEmpty(ModPath)) return;
            var sb = new StringBuilder();
            sb.AppendLine("# ZZZ_XinMod_UL / 商人任务冷却器（XinQuestCooldown）配置 —— 改完重启游戏生效");
            sb.AppendLine("# 作用：完成过任务的 POI，在冷却期内不再被商人派单（同一片 POI 不反复刷同一地点）。");
            sb.AppendLine("#");
            sb.AppendLine("# Enabled：冷却总开关。false = 冷却相关的 4 个补丁方法首行早退（不读盘 / 不写盘 / 不打日志）");
            sb.AppendLine("# CooldownRadiusMeters：冷却半径（米，平面距离）。候选 POI 与任一条记录的平面距离小于它 ⇒ 拒绝");
            sb.AppendLine("# CooldownDays：冷却天数（游戏内天数）。超过该天数的记录自动失效（加载与写盘时清理）");
            sb.AppendLine("#   默认 30（对齐社区做法；原版自身只保 5 天）。等级 VI 可用 POI 少、原版一轮就会整体重置，");
            sb.AppendLine("#   冷却只设 2 天必然漏（实测：记录 2 天就过期，重置后同一批 POI 又回来了）。");
            sb.AppendLine("# AutoRelax：防清空回退。true = 某次商人生成的任务少于 3 个时，自动删掉最久未用的一批记录（");
            sb.AppendLine("#   每次最多删最老的 20%），避免「冷却太严 ⇒ 商人没任务可派」；false = 严格 30 天，可能无任务。");
            sb.AppendLine("# SaveIntervalSeconds：落盘节流间隔（真实秒）。0 = 每次登记立刻写盘");
            sb.AppendLine("# RewardQuantityMultiplier：任务奖励数量倍率（只放大商人任务奖励，不动箱子与商人库存）。1 = 关闭");
            sb.AppendLine("#");
            sb.AppendLine("# 数据文件：<存档目录>\\QuestCooldown.json（只落在存档目录里，不写 XmlCache）");
            sb.AppendLine();
            sb.AppendLine("Enabled=" + (Enabled ? "true" : "false"));
            sb.AppendLine("CooldownRadiusMeters=" + RadiusText());
            sb.AppendLine("CooldownDays=" + CooldownDays.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("AutoRelax=" + (AutoRelax ? "true" : "false"));
            sb.AppendLine("SaveIntervalSeconds=" + SaveIntervalSeconds.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("RewardQuantityMultiplier=" + RewardQuantityMultiplier.ToString(CultureInfo.InvariantCulture));
            // UTF-8 带 BOM：Windows 记事本打开中文注释不乱码
            File.WriteAllText(Path.Combine(ModPath, FileName), sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception e)
        {
            XinLog.Warn("写配置失败: " + e.Message);
        }
    }
}

// ---- 记录表 + 极简 JSON 读写 ------------------------------------------------

/// <summary>一条"已完成"记录：POI 平面坐标 + 完成时的 worldTime。</summary>
public sealed class QuestCooldownEntry
{
    public float X;
    public float Z;
    public ulong Time;
}

public static class QuestCooldownStore
{
    public const string DataFileName = "QuestCooldown.json";

    /// <summary>24000 tick = 1 游戏日（AC:71497 的 (int)(worldTime / 24000) 用的是同一个常数）。</summary>
    private const ulong TicksPerDay = 24000UL;

    private static readonly List<QuestCooldownEntry> entries = new List<QuestCooldownEntry>();

    /// <summary>当前表对应的存档目录；null = 还没定位到存档（此时只在内存里跑，不报警）。</summary>
    private static string loadedPath;

    /// <summary>缓存的存档目录（GetSaveGameDir 每次调用都会拼字符串，热路径上不能每候选调一次）。</summary>
    private static string cachedDir;
    private static long lastDirCheck;

    /// <summary>存了还没写盘的标记。</summary>
    private static bool dirty;

    private static long lastFlushTicks;

    /// <summary>距离 WorldTime 之后多久重新确认一次存档目录。</summary>
    private static readonly long DirRecheckInterval = Stopwatch.Frequency * 2L;

    /// <summary>本次交易里被拒绝的候选次数（汇总后清零）。</summary>
    private static int rejectCount;

    /// <summary>同一条日志只报一次，避免坏文件/坏数据刷屏。</summary>
    private static readonly HashSet<string> warnedKeys = new HashSet<string>();

    public static void WarnOnce(string key, string msg)
    {
        try
        {
            if (warnedKeys.Contains(key)) return;
            warnedKeys.Add(key);
            XinLog.Warn(msg);
        }
        catch { }
    }

    private static ulong Now()
    {
        try
        {
            World w = GameManager.Instance.World;
            if (w != null) return w.worldTime;
        }
        catch { }
        return 0UL;
    }

    private static ulong Window()
    {
        int days = QuestCooldownCfg.CooldownDays;
        if (days <= 0) return 0UL;
        return (ulong)days * TicksPerDay;
    }

    private static string SaveDir()
    {
        try
        {
            string d = GameIO.GetSaveGameDir();
            return string.IsNullOrEmpty(d) ? null : d;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 确保记录表已经对得上当前存档。换存档（读档）时会先把旧存档的脏数据写盘再读新表。
    /// 存档目录为空 ⇒ 什么都不做（只在内存里跑，不刷屏报警）。
    /// </summary>
    public static void EnsureLoaded()
    {
        try
        {
            long ts = Stopwatch.GetTimestamp();
            bool needCheck = cachedDir == null || ts - lastDirCheck >= DirRecheckInterval;
            if (!needCheck) return;

            lastDirCheck = ts;
            string dir = SaveDir();
            if (dir == null) return;
            cachedDir = dir;
            if (string.Equals(dir, loadedPath, StringComparison.OrdinalIgnoreCase)) return;

            if (dirty) Flush();   // 旧存档还没写完的条目，换档前先落一次盘
            loadedPath = dir;
            entries.Clear();
            LoadFile(Path.Combine(dir, DataFileName));
        }
        catch (Exception e)
        {
            WarnOnce("ensure:" + e.GetType().Name, "读取记录表失败（按空表继续）: " + e.Message);
        }
    }

    // ---- 读 ----------------------------------------------------------------

    private static void LoadFile(string path)
    {
        string text;
        try
        {
            if (!File.Exists(path)) return;   // 文件不存在 ⇒ 空表，静默继续
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception e)
        {
            WarnOnce("read", "记录表读取失败（按空表继续）: " + e.Message);
            return;
        }

        int bad = 0;
        bool truncated = false;
        ParseJson(text, ref bad, ref truncated);

        dirty = false;
        Prune(Now());
        if (entries.Count > 0)
            XinLog.Info("记录表已载入：有效 " + entries.Count + " 条");
        if (bad > 0 || truncated)
            WarnOnce("parse", "记录表解析：丢弃坏条目 " + bad + " 条"
                + (truncated ? " + 文件尾部被截断" : "") + "，其余 " + entries.Count + " 条继续使用");
    }

    /// <summary>
    /// 最小 JSON 扫描器：只认 [ { "x":<num>, "z":<num>, "t":<num> }, ... ]。
    /// 不引 Newtonsoft（本 DLL 只依赖 Assembly-CSharp + Harmony + Unity 基础库）。
    /// </summary>
    private static void ParseJson(string text, ref int bad, ref bool truncated)
    {
        int i = 0;
        while (true)
        {
            int open = text.IndexOf('{', i);
            if (open < 0) break;
            int close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                truncated = true;   // 尾部截断：最后一个条目只有半截
                break;
            }
            string block = text.Substring(open, close - open + 1);
            i = close + 1;

            float x, z;
            ulong t;
            if (TryNum(block, "x", out x) && TryNum(block, "z", out z) && TryTime(block, "t", out t))
            {
                entries.Add(new QuestCooldownEntry { X = x, Z = z, Time = t });
            }
            else
            {
                bad++;   // 坏条目：丢弃，不影响其余
            }
        }
    }

    /// <summary>取 "key": 后面的数字词。只用 Substring + TryParse，不构造 JSON 对象。</summary>
    private static string Token(string block, string key)
    {
        int k = block.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
        if (k < 0) return null;
        int colon = block.IndexOf(':', k + key.Length + 2);
        if (colon < 0) return null;
        int p = colon + 1;
        while (p < block.Length && (block[p] == ' ' || block[p] == '\t' || block[p] == '\r' || block[p] == '\n')) p++;
        int start = p;
        if (p < block.Length && (block[p] == '-' || block[p] == '+')) p++;
        while (p < block.Length && (char.IsDigit(block[p]) || block[p] == '.' || block[p] == 'e' || block[p] == 'E'
               || block[p] == '-' || block[p] == '+')) p++;
        if (p <= start) return null;
        return block.Substring(start, p - start);
    }

    private static bool TryNum(string block, string key, out float val)
    {
        val = 0f;
        string tok = Token(block, key);
        if (tok == null) return false;
        double d;
        if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return false;
        val = (float)d;
        return true;
    }

    private static bool TryTime(string block, string key, out ulong val)
    {
        val = 0UL;
        string tok = Token(block, key);
        if (tok == null) return false;
        return ulong.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
    }

    // ---- 写 ----------------------------------------------------------------

    private static string Serialize()
    {
        var sb = new StringBuilder(entries.Count * 48 + 16);
        sb.Append("[\n");
        for (int n = 0; n < entries.Count; n++)
        {
            QuestCooldownEntry e = entries[n];
            sb.Append("  {\"x\":").Append(e.X.ToString("0.########", CultureInfo.InvariantCulture))
              .Append(",\"z\":").Append(e.Z.ToString("0.########", CultureInfo.InvariantCulture))
              .Append(",\"t\":").Append(e.Time.ToString(CultureInfo.InvariantCulture)).Append('}');
            if (n < entries.Count - 1) sb.Append(',');
            sb.Append('\n');
        }
        sb.Append("]\n");
        return sb.ToString();
    }

    /// <summary>先写 .tmp 再 File.Replace（失败回退 .bak），与 Pets.json 同一套策略。</summary>
    private static void WriteAtomic(string path, string body)
    {
        string temp = path + ".tmp";
        string backup = path + ".bak";
        File.WriteAllText(temp, body, new UTF8Encoding(false));
        if (File.Exists(path))
        {
            try
            {
                File.Replace(temp, path, backup);
            }
            catch
            {
                File.Copy(path, backup, true);
                File.Copy(temp, path, true);
                File.Delete(temp);
            }
        }
        else
        {
            File.Move(temp, path);
        }
    }

    /// <summary>清掉超期条目。加载时与写盘时各调一次。</summary>
    private static void Prune(ulong now)
    {
        ulong window = Window();
        for (int n = entries.Count - 1; n >= 0; n--)
        {
            QuestCooldownEntry e = entries[n];
            bool expired = window == 0UL || now < e.Time || now - e.Time >= window;
            if (expired) entries.RemoveAt(n);
        }
    }

    private static void Flush()
    {
        lastFlushTicks = Stopwatch.GetTimestamp();
        try
        {
            string dir = loadedPath;
            if (string.IsNullOrEmpty(dir)) dir = cachedDir;
            if (string.IsNullOrEmpty(dir)) return;   // 没有存档目录 ⇒ 只在内存里跑，不报警

            Prune(Now());
            WriteAtomic(Path.Combine(dir, DataFileName), Serialize());
            dirty = false;
        }
        catch (Exception e)
        {
            WarnOnce("write:" + e.GetType().Name, "记录表写盘失败: " + e.Message);
        }
    }

    /// <summary>
    /// 落盘节流用 Stopwatch（真实时间）而不是 worldTime 差值：
    /// worldTime 在暂停、读档、多人等待时都不走，用它做节流会让"已经登记的数据"永远等不到落盘时机。
    /// </summary>
    public static void FlushIfDue()
    {
        if (!dirty) return;
        long interval = (long)(Stopwatch.Frequency * (double)QuestCooldownCfg.SaveIntervalSeconds);
        if (Stopwatch.GetTimestamp() - lastFlushTicks >= interval) Flush();
    }

    // ---- 登记 / 判定 --------------------------------------------------------

    /// <summary>登记一条"刚完成"的 POI：1 米内视为同一条目，只更新时间戳（防止两个重载重复登记）。</summary>
    public static void Register(Vector2 poi)
    {
        EnsureLoaded();
        ulong now = Now();

        int same = FindWithin(poi, 1f);
        if (same >= 0)
        {
            entries[same].Time = now;
        }
        else
        {
            entries.Add(new QuestCooldownEntry { X = poi.x, Z = poi.y, Time = now });
        }
        dirty = true;

        int day = (int)(now / TicksPerDay) + 1;   // worldTime = 0 ⇒ 第 1 天
        XinLog.Info("登记完成 POI ("
            + poi.x.ToString("0.#", CultureInfo.InvariantCulture) + ","
            + poi.y.ToString("0.#", CultureInfo.InvariantCulture) + ") 于第 " + day + " 天");

        FlushIfDue();
    }

    private static int FindWithin(Vector2 poi, float meters)
    {
        float m2 = meters * meters;
        for (int n = 0; n < entries.Count; n++)
        {
            QuestCooldownEntry e = entries[n];
            float dx = e.X - poi.x;
            float dz = e.Z - poi.y;
            if (dx * dx + dz * dz < m2) return n;
        }
        return -1;
    }

    /// <summary>
    /// 候选 POI 是否落在冷却区内：与任一条记录的平面欧氏距离 &lt; 半径，且
    /// (worldTime - 记录时间) &lt; 冷却天数 × 24000 ⇒ 拒绝。
    /// 纯字段访问的线性扫表，不分配任何对象。
    /// </summary>
    public static bool IsCoolingDown(Vector2 poi)
    {
        ulong now = Now();
        ulong window = Window();
        if (window == 0UL) return false;

        float r = QuestCooldownCfg.RadiusMeters;
        if (r <= 0f) return false;
        float r2 = r * r;

        for (int n = 0; n < entries.Count; n++)
        {
            QuestCooldownEntry e = entries[n];
            float dx = e.X - poi.x;
            float dz = e.Z - poi.y;
            if (dx * dx + dz * dz >= r2) continue;
            if (now >= e.Time && now - e.Time < window) return true;
        }
        return false;
    }

    public static void CountReject()
    {
        rejectCount++;
    }

    public static int TakeRejectCount()
    {
        int n = rejectCount;
        rejectCount = 0;
        return n;
    }

    /// <summary>
    /// v1.2.0 防清空回退：任务太少时，按登记时间升序删掉最久未用的一批记录，返回删除条数（0 = 没删）。
    /// 为什么需要：CooldownDays 抬到 30 后，等级 VI 那批可用 POI 会很快全部进冷却 ⇒ 商人可能给不出任务；
    /// 宁可放宽最老的记录，也不能让商人空着。只在「任务数过少」时才调用，平时绝不干预。
    /// 删除策略：删最老的 20%（至少 1 条）；写盘标记置脏并立刻 FlushIfDue，保证回退立即生效。
    /// </summary>
    public static int RelaxOldest(int questCount)
    {
        try
        {
            EnsureLoaded();
            if (entries.Count == 0) return 0;

            // QuestCooldownEntry.Time 是登记时刻的 worldTime（单调递增）⇒ 升序即「最久未用在前」
            entries.Sort(delegate (QuestCooldownEntry a, QuestCooldownEntry b)
            {
                return a.Time.CompareTo(b.Time);
            });

            int remove = (int)Math.Ceiling(entries.Count * 0.2);
            if (remove < 1) remove = 1;
            if (remove > entries.Count) remove = entries.Count;

            int removed = 0;
            for (int i = 0; i < remove && entries.Count > 0; i++)
            {
                entries.RemoveAt(0);
                removed++;
            }
            if (removed > 0)
            {
                dirty = true;
                FlushIfDue();
            }
            return removed;
        }
        catch (Exception e)
        {
            WarnOnce("relax:" + e.GetType().Name, "自动回退失败: " + e.Message);
            return 0;
        }
    }
}

// ---- Harmony 补丁：登记（Vector3 重载 —— 引擎真实完成路径） -----------------

[HarmonyPatch(typeof(QuestJournal), "AddPOIToTraderData",
    new Type[] { typeof(int), typeof(Vector3), typeof(Vector3) })]
internal static class Patch_QuestCooldown_RegisterV3
{
    private static void Postfix(int tier, Vector3 questGiver, Vector3 poiPosition)
    {
        if (!QuestCooldownCfg.Enabled) return;
        try
        {
            QuestCooldownStore.Register(new Vector2(poiPosition.x, poiPosition.z));
        }
        catch (Exception e)
        {
            QuestCooldownStore.WarnOnce("reg3:" + e.GetType().Name, "登记失败( Vector3 重载 ): " + e.Message);
        }
    }
}

// ---- Harmony 补丁：登记（Vector2 重载 —— 兜底，别的调用方/模组可能走这条） --

[HarmonyPatch(typeof(QuestJournal), "AddPOIToTraderData",
    new Type[] { typeof(int), typeof(Vector2), typeof(Vector2) })]
internal static class Patch_QuestCooldown_RegisterV2
{
    private static void Postfix(int tier, Vector2 questGiver, Vector2 poiPosition)
    {
        if (!QuestCooldownCfg.Enabled) return;
        try
        {
            QuestCooldownStore.Register(poiPosition);
        }
        catch (Exception e)
        {
            QuestCooldownStore.WarnOnce("reg2:" + e.GetType().Name, "登记失败( Vector2 重载 ): " + e.Message);
        }
    }
}

// ---- Harmony 补丁：拒绝候选 POI --------------------------------------------

[HarmonyPatch(typeof(DynamicPrefabDecorator), "ValidPrefabForQuest",
    new Type[] { typeof(EntityTrader), typeof(PrefabInstance), typeof(FastTags<TagGroup.Global>),
                 typeof(List<Vector2>), typeof(int), typeof(BiomeFilterTypes), typeof(string) })]
internal static class Patch_QuestCooldown_Reject
{
    // 参数与 AC:239032 逐字一致（含 FastTags<TagGroup.Global> 与 BiomeFilterTypes），
    // 多出来的只有 Harmony 的 __result。名字必须与原参数一一对应，否则 Harmony 静默失配。
    private static bool Prefix(EntityTrader trader, PrefabInstance prefab,
        FastTags<TagGroup.Global> questTag, List<Vector2> usedPOILocations, int entityIDforQuests,
        BiomeFilterTypes biomeFilterType, string biomeFilter,
        ref bool __result)
    {
        if (!QuestCooldownCfg.Enabled) return true;
        try
        {
            QuestCooldownStore.FlushIfDue();
            if (prefab == null) return true;

            // 与引擎 AC:239038 同一写法（boundingBoxPosition 是 Vector3i）
            Vector2 poi = new Vector2(prefab.boundingBoxPosition.x, prefab.boundingBoxPosition.z);
            QuestCooldownStore.EnsureLoaded();
            if (!QuestCooldownStore.IsCoolingDown(poi)) return true;

            __result = false;   // 等同引擎自己的 return false ⇒ 它会自动试下一个候选 POI
        }
        catch (Exception e)
        {
            QuestCooldownStore.WarnOnce("rej:" + e.GetType().Name, "候选判定失败（放行该候选）: " + e.Message);
            return true;
        }
        QuestCooldownStore.CountReject();
        return false;   // 跳过原方法：结果已经由 __result 指定
    }
}

// ---- Harmony 补丁：汇总（本次交易拒绝了多少） -------------------------------

[HarmonyPatch(typeof(EntityTrader), "PopulateActiveQuests",
    new Type[] { typeof(EntityPlayer), typeof(int), typeof(int) })]
internal static class Patch_QuestCooldown_Summary
{
    private static void Postfix(EntityTrader __instance, ref List<Quest> __result)
    {
        if (!QuestCooldownCfg.Enabled) return;
        try
        {
            int n = QuestCooldownStore.TakeRejectCount();
            if (n > 0) XinLog.Info("本次拒绝近区 POI " + n + " 次");

            // v1.2.0 防清空回退：只在「本次生成的任务数过少」时放宽最久未用的记录，平时绝不干预。
            // 注意用 __result 读本次结果：调用方是 `activeQuests = PopulateActiveQuests(...)`，
            // Postfix 阶段 __instance.activeQuests 还是旧值，读它没有意义。
            int quests = (__result != null) ? __result.Count : 0;
            if (QuestCooldownCfg.AutoRelax && quests < QuestCooldownCfg.AutoRelaxMinQuests)
            {
                int removed = QuestCooldownStore.RelaxOldest(quests);
                if (removed > 0)
                    XinLog.Info("冷却过紧，已回退 " + removed
                        + " 条最久未用记录以避免任务为空（本次生成任务数 " + quests
                        + " < " + QuestCooldownCfg.AutoRelaxMinQuests + "）");
            }

            QuestCooldownStore.FlushIfDue();
        }
        catch (Exception e)
        {
            QuestCooldownStore.WarnOnce("sum:" + e.GetType().Name, "汇总失败: " + e.Message);
        }
    }
}

// ---- Harmony 补丁：任务奖励数量放大 ×N --------------------------------------

[HarmonyPatch(typeof(LootContainer), "GetRewardItem", new Type[] { typeof(string), typeof(float) })]
internal static class Patch_QuestCooldown_RewardQuantity
{
    // 为什么挂在这里：LootContainer.GetRewardItem 全代码库只有 2 个调用点
    //   （AC:265926 多组随机取一 / AC:265930 单组），都在 RewardLootItem.SetupItem 里
    //   ⇒ 这条补丁只影响商人任务奖励，箱子掉落、商人库存完全不受影响。
    // 为什么要改结果而不是改数据：数量来自 loot 组条目自己的 count（AC:183315 RandomSpawnCount），
    //   而任务奖励只有 1 个槽位（AC:183036 slotsLeft = 1），所以直接把掷出来的栈数量放大最省事。
    // 上限：不能超过物品自身的堆叠数（AC:183054 引擎自己也是这样夹的），否则会变成溢出状态。
    private static void Postfix(ref ItemStack __result)
    {
        try
        {
            int mult = QuestCooldownCfg.RewardQuantityMultiplier;
            if (mult <= 1) return;
            if (__result == null || __result.IsEmpty()) return;   // 未知组 ⇒ 引擎给的是空栈

            int stack = 1;
            try
            {
                ItemClass ic = __result.itemValue.ItemClass;
                if (ic != null) stack = ic.Stacknumber.Value;
            }
            catch
            {
                stack = 1;   // 拿不到堆叠上限就按 1 处理，宁可少给也不给出溢出栈
            }

            long want = (long)__result.count * mult;
            if (want > stack) want = stack;
            if (want > __result.count) __result.count = (int)want;
        }
        catch (Exception e)
        {
            QuestCooldownStore.WarnOnce("qty:" + e.GetType().Name,
                "奖励数量放大失败（保持原数量）: " + e.Message);
        }
    }
}

// ---- 入口 ------------------------------------------------------------------

public class QuestCooldownInit : IModApi
{
    public const string Version = "1.2.0";

    public void InitMod(Mod _modInstance)
    {
        try
        {
            string dir = null;
            if (_modInstance != null && !string.IsNullOrEmpty(_modInstance.Path)
                && File.Exists(Path.Combine(_modInstance.Path, "ModInfo.xml")))
            {
                dir = _modInstance.Path;
            }
            if (string.IsNullOrEmpty(dir))
            {
                string b = ModManager.ModsBasePath;
                string f = _modInstance != null ? _modInstance.FolderName : null;
                if (!string.IsNullOrEmpty(b) && !string.IsNullOrEmpty(f))
                {
                    string c = Path.Combine(b, f);
                    if (Directory.Exists(c)) dir = c;
                }
            }
            QuestCooldownCfg.ModPath = dir;
            QuestCooldownCfg.Load();

            XinLog.Info("v" + Version + " 已加载（半径=" + QuestCooldownCfg.RadiusText()
                + "m 天数=" + QuestCooldownCfg.CooldownDays.ToString(CultureInfo.InvariantCulture)
                + " 奖励数量倍率=" + QuestCooldownCfg.RewardQuantityMultiplier.ToString(CultureInfo.InvariantCulture)
                + " 自动回退=" + (QuestCooldownCfg.AutoRelax ? "on" : "off") + "）");
            if (!QuestCooldownCfg.Enabled)
            {
                XinLog.Info("冷却配置为关闭状态：冷却相关的 4 个补丁方法都会在首行早退。");
            }

            Harmony harmony = new Harmony("com.zzz.questcooldown");
            TryPatch(harmony, typeof(Patch_QuestCooldown_RegisterV3), "登记 QuestJournal.AddPOIToTraderData(int,Vector3,Vector3)");
            TryPatch(harmony, typeof(Patch_QuestCooldown_RegisterV2), "登记 QuestJournal.AddPOIToTraderData(int,Vector2,Vector2)");
            TryPatch(harmony, typeof(Patch_QuestCooldown_Reject), "拒绝 DynamicPrefabDecorator.ValidPrefabForQuest");
            TryPatch(harmony, typeof(Patch_QuestCooldown_Summary), "汇总 EntityTrader.PopulateActiveQuests");
            TryPatch(harmony, typeof(Patch_QuestCooldown_RewardQuantity), "奖励数量 LootContainer.GetRewardItem ×" + QuestCooldownCfg.RewardQuantityMultiplier.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception e)
        {
            XinLog.Err("初始化失败: " + e.Message);
        }
    }

    /// <summary>逐个挂载：某一条失配也不拖累其余三条。</summary>
    private static void TryPatch(Harmony harmony, Type type, string what)
    {
        try
        {
            harmony.PatchAll(type);
            XinLog.Info("补丁已挂载：" + what);
        }
        catch (Exception e)
        {
            XinLog.Err("补丁挂载失败：" + what + " —— " + e.Message);
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "QUESTCOOLDOWN";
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
        Log.Warning("「XinMod_QUESTCOOLDOWN_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

