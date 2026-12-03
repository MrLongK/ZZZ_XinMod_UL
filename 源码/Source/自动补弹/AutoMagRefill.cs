using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · AutoMagRefill v1.0.0（收枪自动补弹）
// 作者：Xinyu莘禹
// 落盘日期：2026-11-08
// ============================================================================
//
// 【需求】
//   枪械不在手持状态时，延迟「与正常换弹时间等长」的一段时间后，自动把弹匣补满，
//   保证下次拿出来就能打。备弹照常从背包/腰带扣，不是凭空变子弹。
//
// 【一、触发时机：不用猜"收枪走哪条代码路径"，改成状态轮询】
//   7DTD 里让枪离开手持的入口不止一个（切槽 SetHoldingItemIdx、收枪 HolsterWeapon、
//   拖动物品、丢出武器……），逐个打补丁容易漏。这里在 GameManager.Update 的 Postfix
//   每帧比对「本地玩家的 holdingItemIdx（Inventory.cs:221 public virtual int）」：
//     · 手持槽从 A 变成 B 的那一帧 → 检查 A 槽里的物品，若是枪且弹匣未满 → 登记计时；
//     · 正在手持的槽永远不参与自动补弹（需求只要求"非手持"时补）。
//   这样"切枪"和"收起枪"天然都覆盖，且不依赖任何内部私有方法。
//
// 【二、延迟时长：优先用「实测的正常换弹时长」】
//   引擎的换弹时长由 FirstPerson/ThirdPerson 换弹动画 clip 决定，
//   XML 里没有 ReloadTime 这类数值属性（ItemActionRanged.ReadFrom 只解析
//   bullet_material / SupportHarvesting / UseMeleeCrosshair / EntityPenetrationCount /
//   BlockPenetrationFactor / AutoReload / SpreadVerticalOffset / RapidTrigger），
//   所以没有静态值可读。
//   这里改成「实测」：ReloadGun（请求换弹，ItemActionRanged.cs:760）记一次时间戳，
//   ReloadSuccess（动画结束回调，ItemActionRanged.cs:531）再取一次，差值就是该枪种
//   的真实换弹耗时（含动画、不含等待）。测到后按 ItemClass 缓存，之后这把枪收起就等这么久。
//   没测过 → 用配置 DefaultReloadSeconds（默认 3.0 秒），下限 MinDelay、上限 MaxDelay 兜底。
//
// 【三、补弹的填充范围：完全照抄原版换弹时的口径】
//   原版真正往弹匣里装弹的不是 loadNewAmmunition（它只置 isChangingAmmoType），
//   而是动画状态 AnimatorRangedReloadState.OnStateExit 里这两行：
//       actionData.reloadAmount = GetAmmoCountToReload(holdingEntity, item, num);
//       actionData.invData.itemValue.Meta = Utils.FastMin(Meta + reloadAmount, num);
//   其中 num = EffectManager.GetValue(PassiveEffects.MagazineSize, itemValue, BulletsPerMagazine, entity)，
//   GetAmmoCountToReload 的顺序是【先 bag（背包）后 inventory】，且 AmmoIsPerMagazine
//   （XML 属性 Single_magazine_usage）为 true 时「1 个弹药物品 = 一整匣」。
//   本模组照这个口径实现：
//     · 弹匣容量 = MagazineSize 被动值（含技能/配件加成），封顶在容量；
//     · 备弹先从 player.bag 扣，不够再从 player.inventory 扣，两处都没有就补 0（不凭空生成）；
//     · Single_magazine_usage 的枪按「1 个弹药物品换一整匣」扣。
//   与 GetAmmoCountToReload 的唯一差别：原版"bag 里有就只从 bag 扣、不跨到 inventory 补足"，
//   自动补弹这里是"两处凑够为止"（更符合"补满"的直觉）。
//
// 【四、数据结构与清理】
//   每个本地玩家 → 每个槽位一条 Track { ItemType, DueTime }。
//   到期时先校验槽位里还是同一件物品（iv.type 相同）、还是枪、弹匣仍未满，
//   任一不满足就取消追踪；玩家手动换了弹或把枪挪走也会自然被取消。
//   备弹为 0 时不让 Track 失效，而是把 DueTime 往后顺延一个延迟周期（等玩家捡到子弹后自然补上）。
// ============================================================================

internal static class AutoRefillCfg
{
    internal static bool Enabled = true;
    internal static bool UseMeasuredDelay = true;
    internal static float DefaultReloadSeconds = 3f;
    internal static float MinDelay = 0.5f;
    internal static float MaxDelay = 30f;
    internal static bool VerboseLog = false;

    private static string _path;

    internal static void Init(string modPath)
    {
        _path = Path.Combine(modPath ?? string.Empty, "4_AutoMagRefill.cfg");
        try
        {
            if (!File.Exists(_path)) return;
            foreach (string raw in File.ReadAllLines(_path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                bool b;
                float f;
                switch (key)
                {
                    case "enabled":
                        if (bool.TryParse(val, out b)) Enabled = b;
                        break;
                    case "usemeasuredreloadtime":
                        if (bool.TryParse(val, out b)) UseMeasuredDelay = b;
                        break;
                    case "defaultreloadseconds":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) DefaultReloadSeconds = f;
                        break;
                    case "mindelay":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) MinDelay = f;
                        break;
                    case "maxdelay":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) MaxDelay = f;
                        break;
                    case "verboselog":
                        if (bool.TryParse(val, out b)) VerboseLog = b;
                        break;
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Warn("读取 4_AutoMagRefill.cfg 失败，按默认值运行：" + e.Message);
        }
        if (MinDelay < 0f) MinDelay = 0f;
        if (MaxDelay < MinDelay) MaxDelay = MinDelay;
        if (DefaultReloadSeconds < MinDelay) DefaultReloadSeconds = MinDelay;
    }
}

internal static class AutoRefillCore
{
    private sealed class Track
    {
        internal int ItemType;
        internal float DueTime;
    }

    // 玩家 entityId → (槽位 → 追踪记录)
    private static readonly Dictionary<int, Dictionary<int, Track>> s_tracks = new Dictionary<int, Dictionary<int, Track>>();
    // 玩家 entityId → 上一帧手持槽位
    private static readonly Dictionary<int, int> s_lastHeld = new Dictionary<int, int>();
    // 枪种 → 实测换弹时长（秒）
    private static readonly Dictionary<ItemClass, float> s_measuredDelay = new Dictionary<ItemClass, float>();
    // 枪种 → 最近一次开始换弹的时间戳
    private static readonly Dictionary<ItemClass, float> s_reloadStart = new Dictionary<ItemClass, float>();

    private static bool s_firstRefillLogged;
    private static float s_lastRefillLog = -999f;
    private static float s_lastNoAmmoLog = -999f;

    // ---------------------------------------------------------------- 每帧主循环
    internal static void Tick()
    {
        try
        {
            if (!AutoRefillCfg.Enabled)
            {
                if (s_tracks.Count > 0) { s_tracks.Clear(); s_lastHeld.Clear(); }
                return;
            }

            GameManager gm = GameManager.Instance;
            World world = gm != null ? gm.World : null;
            if (world == null)
            {
                s_tracks.Clear();
                s_lastHeld.Clear();
                return;
            }

            List<EntityPlayerLocal> players = world.GetLocalPlayers();
            if (players == null) return;
            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayerLocal p = players[i];
                if (p == null) continue;
                try { TickPlayer(p); }
                catch (Exception e) { Log.Exception(e); }
            }
        }
        catch (Exception e)
        {
            Log.Exception(e);
        }
    }

    private static void TickPlayer(EntityPlayerLocal p)
    {
        if (p.IsDead()) return;
        Inventory inv = p.inventory;
        if (inv == null) return;

        int eid = p.entityId;
        Dictionary<int, Track> mine;
        if (!s_tracks.TryGetValue(eid, out mine))
        {
            mine = new Dictionary<int, Track>();
            s_tracks[eid] = mine;
        }

        int held = inv.holdingItemIdx;

        // 1) 手持发生变化 → 把"刚离开手持"的那个槽登记进计时
        int last;
        if (s_lastHeld.TryGetValue(eid, out last) && last != held)
        {
            StartCooldown(p, inv, last, mine);
        }
        s_lastHeld[eid] = held;

        // 2) 正手持的槽永远不补，并从追踪里剔除
        mine.Remove(held);

        if (mine.Count == 0) return;

        // 3) 逐条检查到期
        List<int> finished = null;
        foreach (KeyValuePair<int, Track> kv in mine)
        {
            int slot = kv.Key;
            Track t = kv.Value;

            ItemStack st = inv.GetItem(slot);
            if (st == null || st.count <= 0 || st.itemValue == null || st.itemValue.IsEmpty())
            {
                if (finished == null) finished = new List<int>();
                finished.Add(slot);
                continue;
            }

            ItemValue iv = st.itemValue;
            if (iv.type != t.ItemType)   // 槽里换成别的东西了
            {
                if (finished == null) finished = new List<int>();
                finished.Add(slot);
                continue;
            }

            ItemClass ic = iv.ItemClass;
            ItemActionRanged gun = GetGun(ic);
            if (gun == null)
            {
                if (finished == null) finished = new List<int>();
                finished.Add(slot);
                continue;
            }

            int magSize = GetMagSize(gun, iv, p);
            if (magSize <= 0 || iv.Meta >= magSize)   // 已经满了（含玩家自己手动换过弹）
            {
                if (finished == null) finished = new List<int>();
                finished.Add(slot);
                continue;
            }

            if (Time.time < t.DueTime) continue;      // 还没到时间

            int filled = TryFill(p, inv, iv, gun, magSize);
            if (filled > 0)
            {
                LogRefill(ic, iv, filled, magSize);
                if (finished == null) finished = new List<int>();
                finished.Add(slot);
            }
            else
            {
                // 没备弹：不取消追踪，顺延一个延迟周期，等日后捡到子弹再补
                t.DueTime = Time.time + ResolveDelay(ic);
                LogNoAmmo(ic, iv, magSize);
            }
        }

        if (finished != null)
        {
            for (int i = 0; i < finished.Count; i++) mine.Remove(finished[i]);
        }
    }

    // ---------------------------------------------------------------- 计时登记
    private static void StartCooldown(EntityPlayerLocal p, Inventory inv, int slot, Dictionary<int, Track> mine)
    {
        if (slot < 0) return;

        ItemStack st = inv.GetItem(slot);
        if (st == null || st.count <= 0 || st.itemValue == null || st.itemValue.IsEmpty()) return;

        ItemValue iv = st.itemValue;
        ItemClass ic = iv.ItemClass;
        ItemActionRanged gun = GetGun(ic);
        if (gun == null) return;                       // 不是远程武器

        int magSize = GetMagSize(gun, iv, p);
        if (magSize <= 0 || iv.Meta >= magSize) return; // 弹匣已满，没必要计时

        float delay = ResolveDelay(ic);
        Track t = new Track();
        t.ItemType = iv.type;
        t.DueTime = Time.time + delay;
        mine[slot] = t;

        if (AutoRefillCfg.VerboseLog)
        {
            XinLog.Info("槽位 " + slot + " 的 " + ic.GetItemName() + " 已离开手持（弹匣 " + iv.Meta + "/"
                + magSize + "），" + F1(delay) + " 秒后自动补弹。");
        }
    }

    // ---------------------------------------------------------------- 延迟时长
    private static float ResolveDelay(ItemClass ic)
    {
        float d = AutoRefillCfg.DefaultReloadSeconds;
        if (AutoRefillCfg.UseMeasuredDelay && ic != null)
        {
            float m;
            if (s_measuredDelay.TryGetValue(ic, out m) && m > 0f) d = m;
        }
        if (d < AutoRefillCfg.MinDelay) d = AutoRefillCfg.MinDelay;
        if (d > AutoRefillCfg.MaxDelay) d = AutoRefillCfg.MaxDelay;
        return d;
    }

    // ---------------------------------------------------------------- 换弹时长实测
    internal static void OnReloadGun(ItemActionData ad)
    {
        try
        {
            if (!AutoRefillCfg.Enabled || !AutoRefillCfg.UseMeasuredDelay) return;
            if (ad == null || ad.invData == null || ad.invData.itemValue == null) return;
            ItemClass ic = ad.invData.itemValue.ItemClass;
            if (ic == null) return;
            s_reloadStart[ic] = Time.time;
        }
        catch (Exception e)
        {
            Log.Exception(e);
        }
    }

    internal static void OnReloadSuccess(ItemActionRanged.ItemActionDataRanged adr)
    {
        try
        {
            if (!AutoRefillCfg.Enabled || !AutoRefillCfg.UseMeasuredDelay) return;
            if (adr == null || adr.invData == null || adr.invData.itemValue == null) return;

            ItemClass ic = adr.invData.itemValue.ItemClass;
            if (ic == null) return;

            float start;
            if (!s_reloadStart.TryGetValue(ic, out start)) return;
            s_reloadStart.Remove(ic);

            // reloadAmount <= 0 = 弹匣本来就满，不是一次真实换弹，不计入
            if (adr.reloadAmount <= 0) return;

            float d = Time.time - start;
            if (d < 0.2f || d > AutoRefillCfg.MaxDelay) return;   // 取消换弹等异常值直接丢弃

            float old;
            bool had = s_measuredDelay.TryGetValue(ic, out old);
            if (had && Math.Abs(old - d) < 0.05f) return;          // 没变化就不刷日志

            s_measuredDelay[ic] = d;
            XinLog.Info("实测换弹时长：" + ic.GetItemName() + " = " + F2(d)
                + " 秒（收起后按此时长延迟补弹）。");
        }
        catch (Exception e)
        {
            Log.Exception(e);
        }
    }

    // ---------------------------------------------------------------- 补弹本体
    private static int TryFill(EntityPlayerLocal p, Inventory inv, ItemValue iv, ItemActionRanged gun, int magSize)
    {
        string[] names = gun.MagazineItemNames;
        if (names == null || names.Length == 0) return 0;

        int ai = iv.SelectedAmmoTypeIndex;
        if (ai < 0 || ai >= names.Length) ai = 0;
        string ammoName = names[ai];
        if (string.IsNullOrEmpty(ammoName)) return 0;

        ItemValue ammo = ItemClass.GetItem(ammoName);
        if (ammo == null) return 0;

        int need = magSize - iv.Meta;
        if (need <= 0) return 0;

        int filled;
        if (gun.AmmoIsPerMagazine)
        {
            // Single_magazine_usage：1 个弹药物品 = 一整匣
            int got = 0;
            if (p.bag != null && p.bag.GetItemCount(ammo) > 0) got = p.bag.DecItem(ammo, 1);
            if (got <= 0 && inv.GetItemCount(ammo) > 0) got = inv.DecItem(ammo, 1);
            filled = got > 0 ? need : 0;
        }
        else
        {
            // 原版口径：先 bag 后 inventory，这里两处凑够为止
            int fromBag = p.bag != null ? p.bag.DecItem(ammo, need) : 0;
            int rest = need - fromBag;
            int fromInv = rest > 0 ? inv.DecItem(ammo, rest) : 0;
            filled = fromBag + fromInv;
        }

        if (filled <= 0) return 0;

        iv.Meta = Math.Min(iv.Meta + filled, magSize);
        inv.CallOnToolbeltChangedInternal();   // 与动画换弹结束时同一收尾调用，刷新 HUD/物品栏
        return filled;
    }

    // ---------------------------------------------------------------- 小工具与日志
    private static ItemActionRanged GetGun(ItemClass ic)
    {
        if (ic == null || ic.Actions == null || ic.Actions.Length == 0) return null;
        return ic.Actions[0] as ItemActionRanged;
    }

    private static int GetMagSize(ItemActionRanged gun, ItemValue iv, EntityAlive ent)
    {
        int baseVal = gun.BulletsPerMagazine;
        try
        {
            return (int)EffectManager.GetValue(PassiveEffects.MagazineSize, iv, baseVal, ent);
        }
        catch
        {
            return baseVal;
        }
    }

    private static void LogRefill(ItemClass ic, ItemValue iv, int filled, int magSize)
    {
        float now = Time.time;
        bool first = !s_firstRefillLogged;
        if (!first && now - s_lastRefillLog < 2f) return;
        s_firstRefillLogged = true;
        s_lastRefillLog = now;
        XinLog.Info("" + (first ? "首次生效：" : "") + ic.GetItemName() + " 已补 " + filled
            + " 发（弹匣 " + iv.Meta + "/" + magSize + "）。");
    }

    private static void LogNoAmmo(ItemClass ic, ItemValue iv, int magSize)
    {
        float now = Time.time;
        if (now - s_lastNoAmmoLog < 5f) return;
        s_lastNoAmmoLog = now;
        XinLog.Info("" + ic.GetItemName() + " 弹匣 " + iv.Meta + "/" + magSize
            + "，但背包与腰带都没有对应弹药，暂不补弹（有弹药后会自动重试）。");
    }

    private static string F1(float v) { return v.ToString("F1", CultureInfo.InvariantCulture); }
    private static string F2(float v) { return v.ToString("F2", CultureInfo.InvariantCulture); }
}

// ============================ Harmony 补丁 ============================

// 每帧驱动：比对本地玩家手持槽位变化 + 处理到期补弹
[HarmonyPatch(typeof(GameManager), "Update")]
internal static class Patch_GameManager_Update_AutoMagRefill
{
    private static void Postfix()
    {
        AutoRefillCore.Tick();
    }
}

// 记录换弹开始时刻（用于实测该枪种的正常换弹时长）
[HarmonyPatch(typeof(ItemActionRanged), "ReloadGun")]
internal static class Patch_ReloadGun_RecordStart
{
    private static void Prefix(ItemActionData _actionData)
    {
        AutoRefillCore.OnReloadGun(_actionData);
    }
}

// 换弹动画结束回调：算出本次真实耗时并缓存到该枪种
[HarmonyPatch(typeof(ItemActionRanged), "ReloadSuccess")]
internal static class Patch_ReloadSuccess_RecordEnd
{
    private static void Prefix(ItemActionRanged.ItemActionDataRanged _adr)
    {
        AutoRefillCore.OnReloadSuccess(_adr);
    }
}

public class AutoMagRefillInit : IModApi
{
    public const string Version = "1.0.0";

    public void InitMod(Mod _modInstance)
    {
        AutoRefillCfg.Init(_modInstance == null ? null : _modInstance.Path);

        Log.Out("[ZZZ_XinMod_UL] AutoMagRefill v" + Version + " 开始加载（收枪自动补弹；开关="
            + (AutoRefillCfg.Enabled ? "开启" : "关闭") + "，默认延迟="
            + AutoRefillCfg.DefaultReloadSeconds.ToString("F1", CultureInfo.InvariantCulture)
            + " 秒，实测优先=" + (AutoRefillCfg.UseMeasuredDelay ? "是" : "否") + "）...");

        Harmony harmony = new Harmony("ZZZ_XinMod_UL.AutoMagRefill");

        try
        {
            harmony.PatchAll(typeof(Patch_GameManager_Update_AutoMagRefill));
            Log.Out("[ZZZ_XinMod_UL] AutoMagRefill：已挂载 GameManager.Update 补丁（每帧检测手持变化与到期补弹）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] AutoMagRefill：GameManager.Update 补丁挂载失败！");
            Log.Exception(e);
        }

        try
        {
            harmony.PatchAll(typeof(Patch_ReloadGun_RecordStart));
            Log.Out("[ZZZ_XinMod_UL] AutoMagRefill：已挂载 ReloadGun 补丁（记录换弹开始时刻）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] AutoMagRefill：ReloadGun 补丁挂载失败！");
            Log.Exception(e);
        }

        try
        {
            harmony.PatchAll(typeof(Patch_ReloadSuccess_RecordEnd));
            Log.Out("[ZZZ_XinMod_UL] AutoMagRefill：已挂载 ReloadSuccess 补丁（实测该枪种换弹时长）。");
        }
        catch (Exception e)
        {
            Log.Error("[ZZZ_XinMod_UL] AutoMagRefill：ReloadSuccess 补丁挂载失败！");
            Log.Exception(e);
        }

        Log.Out("[ZZZ_XinMod_UL] AutoMagRefill v" + Version + " 加载完成。");
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "AUTOMAG";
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
        Log.Warning("「XinMod_AUTOMAG_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

