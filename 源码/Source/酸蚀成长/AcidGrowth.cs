using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;

// ZZZ_XinMod_UL · XinAcidGrowth v1.1.1. Author: Xinyu莘禹.
// No UndeadLegacy reference. The XML hit event supplies a damage marker only.
// Actual growth uses DamageResponse.ModStrength from damageEntityLocal, which
// is the FINAL net damage already folding in:
//   (1) weapon damage + stealth/crouch/backstab bonus, computed at the
//       ItemActionAttack damage-calc stage (before DamageEntity is called);
//   (2) head/limb hit-location multiplier, applied inside EntityAlive.DamageEntity
//       BEFORE damageEntityLocal is invoked;
//   (3) armor / resistance reduction, applied INSIDE damageEntityLocal itself.
// Therefore reading ModStrength already includes headshot AND stealth bonuses
// net of armor — no separate multiplier is required. See XinAcidDamagePatch.
// This module does not alter other ammo effects.
public sealed class XinAcidGrowthInit : IModApi
{
    public const string Version = "1.3.1";

    public void InitMod(Mod _modInstance)
    {
        XinAcidGrowthConfig.Load(_modInstance.Path);
        Harmony harmony = new Harmony("ZZZ_XinMod_UL.XinAcidGrowth");
        Type[] patches = { typeof(XinAcidDamagePatch), typeof(XinAcidTickPatch), typeof(XinAcidDeathCleanupPatch), typeof(XinAcidUnloadCleanupPatch), typeof(XinTurretAmmoHitPatch) };
        int applied = 0;
        for (int i = 0; i < patches.Length; i++)
        {
            try { harmony.PatchAll(patches[i]); applied++; }
            catch (Exception e)
            {
                XinLog.Err("补丁挂载失败：" + patches[i].Name + "：" + e.Message);
                Log.Exception(e);
            }
        }
        XinLog.Info("v" + Version + " 已加载：补丁 " + applied + "/" + patches.Length
            + "；满级需 600 实命伤害，单发最多累积 25%（杜绝一枪打满），0~100%。"
            + " 普通 5 DPS/25% 减速，净化 8 DPS/30% 减速，12 秒刷新窗口。"
            + " 等级**只涨不落**（累积语义：打得越久占比越高、伤害越高），停手 12 秒后清零；"
            + " 目标身上显示百分比（原生 duration 归零以走 CVar 显示分支），图标沿用 UL 的 symbol_poison。"
            + " 成长采用 damageEntityLocal 的 ModStrength（已含爆头/潜行/护甲净值）。");
    }
}

public static class XinAcidGrowthConfig
{
    public static bool Enabled = true;
    public static bool DamageGrowth = true;
    public static bool Tick = true;
    public static bool MarkRemove = true;
    private static string path;
    public static void Load(string modPath)
    {
        path = Path.Combine(modPath, "4_acid_growth.cfg");
        try
        {
            if (!File.Exists(path)) { Save(); return; }
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] pair = lines[i].Split(new[] { '=' }, 2);
                if (pair.Length != 2) continue;
                bool value;
                if (!bool.TryParse(pair[1].Trim(), out value)) continue;
                switch (pair[0].Trim())
                {
                    case "enabled": Enabled = value; break;
                    case "damageGrowth": DamageGrowth = value; break;
                    case "tick": Tick = value; break;
                    case "markRemove": MarkRemove = value; break;
                }
            }
        }
        catch (Exception ex) { XinLog.Warn("开关读取失败：" + ex.Message); }
    }
    public static void Save()
    {
        if (path == null) return;
        try
        {
            File.WriteAllLines(path, new[] { "enabled=" + Enabled, "damageGrowth=" + DamageGrowth,
                "tick=" + Tick, "markRemove=" + MarkRemove });
        }
        catch (Exception ex) { XinLog.Warn("开关保存失败：" + ex.Message); }
    }
}

public static class HubSwitchApi
{
    public static bool IsEnabled(string id)
    {
        switch (id)
        {
            case "acidGrowth.enabled": return XinAcidGrowthConfig.Enabled;
            case "acidGrowth.damage": return XinAcidGrowthConfig.DamageGrowth;
            case "acidGrowth.tick": return XinAcidGrowthConfig.Tick;
            case "acidGrowth.markRemove": return XinAcidGrowthConfig.MarkRemove;
            default: return false;
        }
    }
    public static void SetEnabled(string id, bool value)
    {
        if (IsEnabled(id) == value) return;
        switch (id)
        {
            case "acidGrowth.enabled": XinAcidGrowthConfig.Enabled = value; break;
            case "acidGrowth.damage": XinAcidGrowthConfig.DamageGrowth = value; break;
            case "acidGrowth.tick": XinAcidGrowthConfig.Tick = value; break;
            case "acidGrowth.markRemove": XinAcidGrowthConfig.MarkRemove = value; break;
            default: return;
        }
        XinAcidGrowthConfig.Save();
        XinLog.Info("运行时开关：" + id + "=" + value + "；死亡/卸载清理保持启用");
    }
}

public static class XinAcidGrowthLogic
{
    public const string NormalBuff = "buffXinAcidGrowth";
    public const string PurifierBuff = "buffXinPurifierAcidGrowth";
    public const string LevelCVar = "$xinAcidGrowthLevel";
    public const string TimerCVar = "$xinAcidGrowthSeconds";
    public const string DotCVar = "$xinAcidGrowthDot";
    public const string SlowCVar = "$xinAcidGrowthSlow";
    public const string HitMarkerCVar = "$xinAcidGrowthHitMarker";
    public const float DurationSeconds = 12f;
    private static readonly HashSet<int> clearedEntities = new HashSet<int>();

    // actualDamage is DamageResponse.ModStrength (final net HP lost, already
    // including headshot + stealth bonuses and armor reduction — see header).
    // headshot/stealth are best-effort context flags used only for the evidence
    // log; they do NOT change the growth value, which is driven solely by
    // ModStrength so it stays consistent with the damage the entity actually took.
    public static void ApplyHit(EntityAlive attacker, EntityAlive target, int actualDamage, bool headshot, bool stealth)
    {
        if (!XinAcidGrowthConfig.Enabled || !XinAcidGrowthConfig.DamageGrowth) return;
        if (attacker == null || target == null || target.IsDead() || actualDamage <= 0) return;
        bool purifier;
        if (!IsAcidAttack(attacker, out purifier)) return;
        EntityBuffs buffs = target.Buffs;
        if (buffs == null || BuffManager.GetBuff(purifier ? PurifierBuff : NormalBuff) == null) return;

        string buff = purifier ? PurifierBuff : NormalBuff;
        string other = purifier ? NormalBuff : PurifierBuff;
        float oldLevel = buffs.GetCustomVar(LevelCVar);
        float level = XinAcidGrowthModel.AddLevel(oldLevel, actualDamage);
        float increment = level - oldLevel;
        bool hadBuff = buffs.HasBuff(buff);
        clearedEntities.Remove(target.entityId);

        // One acid state per target. Switching ammo never leaves two DoT/slow states.
        if (buffs.HasBuff(other)) buffs.RemoveBuff(other, false);
        buffs.SetCustomVar(LevelCVar, level, false);
        buffs.SetCustomVar(TimerCVar, DurationSeconds, false);
        buffs.SetCustomVar(DotCVar, XinAcidGrowthModel.DotPerSecond(level, purifier), false);
        buffs.SetCustomVar(SlowCVar, XinAcidGrowthModel.SlowFraction(level, purifier), false);
        // AddBuff resets the native duration. Subsequent hits keep one buff but
        // refresh our timer and the native duration through the same call.
        // v1.3.0：原生 duration 传 0 —— 引擎里 duration≠0 时 UI 优先显示**剩余时间**，
        // 目标身上就只会看到倒计时；归零后 DurationMax=0，UI 才走 CVar 分支显示**百分比**。
        // 实际过期由我们自己的 $xinAcidGrowthSeconds（12 秒刷新窗口）管理，见 Tick。
        buffs.AddBuff(buff, Vector3i.zero, attacker.entityId, false, false, 0f);

        if (!XinAcidDiagnostics.FirstHitLogged)
        {
            XinAcidDiagnostics.FirstHitLogged = true;
            XinLog.Info("首次生效：弹种=" + (purifier ? "净化" : "酸蚀")
                + " 爆头=" + (headshot ? "是" : "否") + " 潜行=" + (stealth ? "是" : "否")
                + " 实命(含爆头/潜行/护甲净值)=" + actualDamage
                + " 成长增量=" + increment.ToString("0.0", CultureInfo.InvariantCulture)
                + "% 总等级=" + level.ToString("0.0", CultureInfo.InvariantCulture)
                + "% DoT=" + XinAcidGrowthModel.DotPerSecond(level, purifier).ToString("0.0", CultureInfo.InvariantCulture));
        }
        XinAcidDiagnostics.RecordHit(actualDamage, level, purifier, headshot, stealth);
        if (!hadBuff) XinLog.Info("减速已生效：等级 " + level.ToString("0.0", CultureInfo.InvariantCulture) + "%");
    }

    // Best-effort, fully guarded runtime detection. It never affects the growth
    // value; it only produces evidence that ModStrength already carries the
    // headshot/stealth multipliers. Reflection is used so the build does not
    // depend on exact game-API member names across versions.
    public static void DetectContext(DamageSource ds, EntityAlive attacker, out bool headshot, out bool stealth)
    {
        headshot = false; stealth = false;
        try
        {
            if (ds != null)
            {
                var hl = ds.GetType().GetProperty("HitLocation",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (hl != null)
                {
                    var v = hl.GetValue(ds, null);
                    if (v != null && v.ToString().IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0) headshot = true;
                }
            }
            if (attacker != null)
            {
                var ic = attacker.GetType().GetProperty("IsCrouching",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (ic != null)
                {
                    var cv = ic.GetValue(attacker, null);
                    if (cv is bool b && b) stealth = true;
                }
            }
        }
        catch { }
    }

    public static bool IsAcidAttack(EntityAlive attacker, out bool purifier)
    {
        purifier = false;
        if (attacker == null) return false;

        // 炮塔（EntityTurret）不是玩家手持武器，走独立分支：从炮塔物品的
        // OriginalItemValue 上按 SelectedAmmoTypeIndex 取当前弹种。炮塔自动射击
        // 的伤害由 MiniTurretFireController 用 OriginalItemValue 结算，不读弹药
        // 的 effect_group，所以这里必须自己认弹种，否则成长酸蚀在炮塔上永不生效。
        if (attacker is EntityTurret turret)
        {
            string turretAmmo = GetTurretAmmoName(turret.OriginalItemValue);
            return turretAmmo != null && IsAcidAmmoName(turretAmmo, out purifier);
        }

        // 便携机器人（垃圾无人机 EntityDrone）同样不是玩家手持武器：它没有
        // inventory，射击走 DroneWeapons.MachineGunWeapon，伤害与弹种都只读
        // OriginalItemValue。原版不给它 Action0，所以旧版这里直接 return false，
        // 机器人打酸蚀弹永远不成长。与炮塔同法按 SelectedAmmoTypeIndex 取弹种。
        EntityDrone drone = attacker as EntityDrone;
        if (drone != null)
        {
            string droneAmmo = GetTurretAmmoName(drone.OriginalItemValue);
            return droneAmmo != null && IsAcidAmmoName(droneAmmo, out purifier);
        }

        if (attacker.inventory == null) return false;
        ItemValue weapon = attacker.inventory.holdingItemItemValue;
        ItemActionAttack action = attacker.inventory.GetHoldingGun();
        if (weapon == null || action == null || action.MagazineItemNames == null) return false;
        int index = weapon.SelectedAmmoTypeIndex;
        if (index < 0 || index >= action.MagazineItemNames.Length) return false;
        string ammo = action.MagazineItemNames[index];
        return IsAcidAmmoName(ammo, out purifier);
    }

    // 炮塔物品里第一个带 MagazineItemNames 的攻击 Action（gunBotT2JunkTurret 的 Action0
    // 是 Ranged），按 SelectedAmmoTypeIndex 返回当前弹种名；取不到返回 null。
    public static string GetTurretAmmoName(ItemValue turretItem)
    {
        if (turretItem == null || turretItem.ItemClass == null) return null;
        ItemAction[] actions = turretItem.ItemClass.Actions;
        if (actions == null) return null;
        int idx = turretItem.SelectedAmmoTypeIndex;
        for (int i = 0; i < actions.Length; i++)
        {
            ItemActionAttack atk = actions[i] as ItemActionAttack;
            if (atk == null || atk.MagazineItemNames == null) continue;
            if (idx >= 0 && idx < atk.MagazineItemNames.Length) return atk.MagazineItemNames[idx];
            return atk.MagazineItemNames.Length > 0 ? atk.MagazineItemNames[0] : null;
        }
        return null;
    }

    public static bool IsAcidAmmoName(string ammo, out bool purifier)
    {
        purifier = ammo == "ammoXin762Purifier";
        return purifier || ammo == "ammoXin9mmAcid" || ammo == "ammoXin10mmAcid"
            || ammo == "ammoXin44Acid" || ammo == "ammoXin762Acid"
            || ammo == "ammoXin12GaugeAcid" || ammo == "ammoXinArrowAcid"
            || ammo == "ammoXinJunkTurretAcid";
    }

    public static void Tick(EntityAlive target)
    {
        if (!XinAcidGrowthConfig.Enabled || !XinAcidGrowthConfig.Tick) return;
        if (target == null || target.Buffs == null) return;
        EntityBuffs buffs = target.Buffs;
        bool normal = buffs.HasBuff(NormalBuff);
        bool purifier = buffs.HasBuff(PurifierBuff);
        if (!normal && !purifier)
        {
            if (buffs.GetCustomVar(LevelCVar) != 0f || buffs.GetCustomVar(TimerCVar) != 0f
                || buffs.GetCustomVar(DotCVar) != 0f || buffs.GetCustomVar(SlowCVar) != 0f)
                ClearState(target, "效果已移除");
            return;
        }
        if (target.IsDead() || target.Health <= 0)
        {
            ClearState(target, "目标死亡");
            return;
        }
        float seconds = buffs.GetCustomVar(TimerCVar);
        if (XinAcidGrowthModel.Tick(ref seconds, 0.05f) == 0)
        {
            ClearState(target, "持续时间结束");
            return;
        }
        buffs.SetCustomVar(TimerCVar, seconds, false);

        // ===== v1.3.0：等级只涨不落（累积）=====
        // 旧版按秒线性衰减 ⇒ 伤害随时间下降，与「时间越长伤害越高」相反，已移除。
        // 现在等级完全由累计伤害填充（AddLevel），只涨不落；
        // 停手的唯一出口是上面的 12 秒刷新窗口到期 → ClearState 清零。
        // DoT 与减速在每次命中时按等级写入 CVar（ApplyHit），此处无需每帧重算。
    }

    public static void Clear(EntityAlive target)
    {
        ClearState(target, "状态清理");
    }

    private static void ClearState(EntityAlive target, string reason)
    {
        if (target == null || target.Buffs == null || !clearedEntities.Add(target.entityId)) return;
        EntityBuffs buffs = target.Buffs;
        buffs.RemoveBuff(NormalBuff, false);
        buffs.RemoveBuff(PurifierBuff, false);
        buffs.RemoveCustomVar(LevelCVar);
        buffs.RemoveCustomVar(TimerCVar);
        buffs.RemoveCustomVar(DotCVar);
        buffs.RemoveCustomVar(SlowCVar);
        buffs.RemoveCustomVar(HitMarkerCVar);
        XinAcidDiagnostics.RecordClear(reason);
    }
}

public static class XinAcidDiagnostics
{
    public static bool FirstHitLogged;
    private static int hits;
    private static int clears;
    private static float damage;
    private static int headshots;
    private static int stealths;
    private static int lastSummary;

    public static void RecordHit(int actualDamage, float level, bool purifier, bool headshot, bool stealth)
    {
        hits++;
        damage += actualDamage;
        if (headshot) headshots++;
        if (stealth) stealths++;
        if (hits <= 4 || level >= 100f)
            XinLog.Info("命中累计：" + (purifier ? "净化" : "酸蚀")
                + " 爆头=" + (headshot ? "是" : "否") + " 潜行=" + (stealth ? "是" : "否")
                + " 实命(含爆头/潜行/护甲净值)=" + actualDamage
                + " 等级=" + level.ToString("0.0", CultureInfo.InvariantCulture) + "%");
        Summary();
    }

    public static void RecordClear(string reason)
    {
        clears++;
        XinLog.Info("已清除（" + reason + "）：停止持续伤害、移除减速并清理状态。");
    }

    private static void Summary()
    {
        int now = Environment.TickCount;
        if (now - lastSummary < 60000) return;
        lastSummary = now;
        if (hits > 0) XinLog.Info("活动汇总：命中=" + hits + " 实命合计=" + damage
            + " 其中爆头=" + headshots + " 潜行=" + stealths + " 清理=" + clears);
    }
}

// Postfix receives ModStrength: the FINAL net damage. The headshot multiplier is
// applied inside EntityAlive.DamageEntity (before this call) and the stealth /
// crouch bonus is applied at the ItemActionAttack damage-calc stage, so both are
// already folded into ModStrength here. We read ONLY ModStrength, which guarantees
// the acid growth ratio matches the damage the entity actually lost (headshot +
// stealth + armor net). Context flags are for the evidence log only.
[HarmonyPatch(typeof(EntityAlive), "damageEntityLocal")]
public static class XinAcidDamagePatch
{
    private static void Postfix(EntityAlive __instance, DamageSource _damageSource, DamageResponse __result)
    {
        try
        {
            if (__instance == null || __instance.isEntityRemote || _damageSource == null || __result.ModStrength <= 0) return;
            EntityAlive attacker = __instance.world.GetEntity(_damageSource.getEntityId()) as EntityAlive;
            XinAcidGrowthLogic.DetectContext(_damageSource, attacker, out bool headshot, out bool stealth);
            XinAcidGrowthLogic.ApplyHit(attacker, __instance, __result.ModStrength, headshot, stealth);
        }
        catch (Exception e) { XinLog.Err("实伤成长处理异常：" + e.Message); }
    }
}

// OnUpdateLive is called by the 20 Hz entity update (same cadence as vanilla DoT).
[HarmonyPatch(typeof(EntityAlive), "OnUpdateLive")]
public static class XinAcidTickPatch
{
    private static void Prefix(EntityAlive __instance)
    {
        try { if (!__instance.isEntityRemote) XinAcidGrowthLogic.Tick(__instance); }
        catch (Exception e) { XinLog.Err("计时处理异常：" + e.Message); }
    }
}

[HarmonyPatch(typeof(EntityAlive), "SetDead")]
public static class XinAcidDeathCleanupPatch
{
    private static void Postfix(EntityAlive __instance)
    {
        try { XinAcidGrowthLogic.Clear(__instance); }
        catch (Exception e) { XinLog.Err("死亡清理异常：" + e.Message); }
    }
}

[HarmonyPatch(typeof(EntityAlive), "OnEntityUnload")]
public static class XinAcidUnloadCleanupPatch
{
    private static void Postfix(EntityAlive __instance)
    {
        try { XinAcidGrowthLogic.Clear(__instance); }
        catch (Exception e) { XinLog.Err("卸载清理异常：" + e.Message); }
    }
}

// Full class name + assembly is parsed by ReflectionHelpers.GetTypeWithPrefix.
public class MinEventActionXinAcidMark : MinEventActionTargetedBase
{
    public override void Execute(MinEventParams _params)
    {
        if (!XinAcidGrowthConfig.Enabled || !XinAcidGrowthConfig.MarkRemove) return;
        for (int i = 0; i < targets.Count; i++)
        {
            EntityAlive target = targets[i];
            if (target != null) target.Buffs.SetCustomVar(XinAcidGrowthLogic.HitMarkerCVar,
                XinAcidGrowthLogic.DurationSeconds, false);
        }
    }
}

// onSelfBuffRemove supplies Self as its target owner; explicit self prevents a
// missing Other from skipping cleanup. This never touches unrelated buffs/CVars.
public class MinEventActionXinAcidRemove : MinEventActionTargetedBase
{
    public override void Execute(MinEventParams _params)
    {
        if (!XinAcidGrowthConfig.Enabled || !XinAcidGrowthConfig.MarkRemove) return;
        for (int i = 0; i < targets.Count; i++) XinAcidGrowthLogic.Clear(targets[i]);
    }
}

// 炮塔 / 机器人自动射击的命中补丁：两边的开火都用 ItemActionAttack.Hit 直接结算
// 伤害（damagingItemValue = 它们自己的 OriginalItemValue，不读弹药 effect_group），
// 所以弹药里写的 triggered_effect（电击/引燃）永远不会触发，这里按当前弹种手动补。
// 酸蚀不经这里——它由 XinAcidDamagePatch 的 damageEntityLocal 路径按弹种处理。
[HarmonyPatch(typeof(ItemActionAttack), "Hit")]
public static class XinTurretAmmoHitPatch
{
    private static bool firstLogged;

    private static void Postfix(WorldRayHitInfo __0, int __20, ItemValue __21)
    {
        try
        {
            if (__21 == null || __21.ItemClass == null) return;
            if (__20 < 0) return;
            GameManager gm = GameManager.Instance;
            World world = (gm != null) ? gm.World : null;
            if (world == null) return;
            Entity source = world.GetEntity(__20);
            bool isTurret = source is EntityTurret;
            bool isDrone = source is EntityDrone;
            if (!isTurret && !isDrone) return;   // 玩家手持武器的元素效果走弹药 effect_group，不在这里重复加
            string ammo = XinAcidGrowthLogic.GetTurretAmmoName(__21);
            if (ammo == null) return;
            EntityAlive target = ItemActionAttack.GetEntityFromHit(__0) as EntityAlive;
            if (target == null || target.IsDead() || target.Buffs == null) return;

            if (ammo == "ammoXinJunkTurretShock")
            {
                target.Buffs.AddBuff("xin_debuff_shock", Vector3i.zero, -1, false, false, 0f);
                target.Buffs.AddBuff("xin_debuff_stun", Vector3i.zero, -1, false, false, 0f);
            }
            else if (ammo == "ammoXinJunkTurretIncendiary")
            {
                target.Buffs.AddBuff("xin_debuff_burning", Vector3i.zero, -1, false, false, 0f);
            }
            else
            {
                return;  // 普通/AP/酸蚀弹不需要在这里加东西
            }

            if (!firstLogged)
            {
                firstLogged = true;
                XinLog.Info("已生效：自动射击元素弹命中 → 弹种=" + ammo
                    + " 来源=" + (isDrone ? "机器人" : "炮塔")
                    + " 目标=" + target.EntityName);
            }
        }
        catch (Exception e) { XinLog.Err("自动射击元素弹处理异常：" + e.Message); }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "ACID";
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
        Log.Warning("「XinMod_ACID_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

