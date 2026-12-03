using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · 06-012 XinSleeperPreload v1.0.0
// 任务 POI 刷新后**预生成 sleeper**（让 sleeping 僵尸在玩家进门前就进入生成流程）。
//
// 反编译实证（DecompileCache\Assembly-CSharp.decompiled.cs）：
//   · PrefabInstance.ResetBlocksAndRebuild(World, FastTags<TagGroup.Global>)  :249427 public
//     —— 接任务时只做 LastRefreshType=questTags + CopyIntoWorld(_CopyEntities:false) + TileEntity.Reset，
//        **完全不生成任何 sleeper**。
//   · 真正的生成入口是 SleeperVolume.UpdatePlayerTouched(World, EntityPlayer)   :304447 public，
//     原版是玩家靠近触发区（triggerPaddingMin/Max = 8 / 0.7 / 8）后由 Tick 驱动。
//   · PrefabInstance.sleeperVolumes  :248931 public List<SleeperVolume>
//     PrefabInstance.LastRefreshType  :248940 public FastTags<TagGroup.Global>
//   · QuestEventManager.clearTag / infestedTag / banditTag :262425 / :262435 / :262437 public static
//   · UL 2.7.40 也挂了 ResetBlocksAndRebuild 的 Prefix（UndeadLegacy.utf8.cs:22965），但它是
//     **void Prefix、不 return false** ⇒ 本 Postfix 仍会执行，不冲突。
//
// 本插件只做「提前进入生成流程」这一件事：
//   UpdatePlayerTouched 内部自己处理 isSpawned / wasCleared && worldTime < respawnTime 早退、
//   ResetSpawnsAvailable、AddSpawnCount、isSpawning/isSpawned=true —— 我们**不重复**这些。
//   生成出来的仍是睡姿（IsSleeperPassive=true），玩家进门才唤醒（需求要的就是这个，不额外唤醒）。
// ============================================================================

public class XinSleeperPreloadInit : IModApi
{
    public const string Version = "1.4.0";
    internal const string Tag = "[XinSleeperPreload]";
    internal const string CfgName = "6_sleeper_preload.cfg";

    static bool Enabled = true;
    static bool OnlyQuestPoi = true;      // 只对任务 POI 刷新（否则任何 PrefabInstance 重建都会触发）
    static bool ClearQuests = true;       // 清除任务（clearTag）
    static bool InfestedQuests = true;    // 群聚任务（infestedTag）
    static bool DebugLog = true;

    static bool Informed = false;         // 生效日志只打一次
    static bool WarnedNoPlayer = false;   // 「主玩家未就绪」只提示一次
    static bool ExceptionLogged = false;  // 异常只记一条，不刷屏

    // ── v1.1.0 安全距离闸门（v1.2.0 收窄为贴脸保护；v1.3.0 默认关闭）──
    // 为什么默认关掉：触发发生在玩家「接近」时、生成却是分批执行的，等批次真正跑起来玩家往往已经
    // 站进该 volume（日志实证「volume 盒 … 玩家距离 0m < 3m」每 2 秒刷、一局 63 次），
    // 整批被拦 ⇒ 这块区域永远不生成 ⇒ 整栋楼走穿也空。宁可生成也不要空楼，所以默认 0 = 关闭。
    static float SafeDistance = 0f;       // 米；0 = 关闭该闸门（想恢复贴脸保护再调到 1-10）
    static bool SafeDistanceInformed = false;
    static float SkipLogAt = 0f;          // 跳过日志节流（每 2 秒最多一条）
    const float SkipLogSeconds = 2f;

    // ── v1.2.0 提前触发半径（改 SleeperVolume.triggerPaddingMin/Max，接近即开始生成）──
    // 原版 = (8, 0.7, 8)：玩家要走到离 volume 盒 8 格内才开始生成；
    // 改成 (12, 4, 12)：走到 12 格外就开始生成 ⇒ 到一楼门口时一楼已就位、上楼时楼上已就位。
    static int TriggerRadiusXZ = 12;      // 格（≈米），范围 8-20
    static int TriggerRadiusY = 4;        // 格，范围 1-8（4 大致覆盖上下各一层楼）

    // ── v1.3.0 相邻 chunk 补扫 ──
    // 成因：World.CheckSleeperVolumeTouching（AC:315841）只取「玩家所在 chunk」登记的 volume，
    // 相邻 chunk 里的 volume 完全不会被 CheckTouching ⇒ 玩家站在区块边缘时，建筑里那块永远不刷。
    static readonly Vector3i[] NeighborChunkOffsets = new Vector3i[]
    {
        new Vector3i(-16, 0, -16), new Vector3i(0, 0, -16), new Vector3i(16, 0, -16),
        new Vector3i(-16, 0,   0),                          new Vector3i(16, 0,   0),
        new Vector3i(-16, 0,  16), new Vector3i(0, 0,  16), new Vector3i(16, 0,  16)
    };
    static FieldInfo F_WorldSleeperVolumes;   // World.sleeperVolumes 是 private（带 PublicizedFrom），必须反射
    static bool CrossChunkInformed = false;
    static float CrossChunkLogAt = 0f;

    // ── v1.4.0 整楼触发 ──
    // 判据：DynamicPrefabDecorator.GetPrefabFromWorldPosInsideWithOffset(x, z, offset)（AC:239340）
    // 按「POI 包围盒 + 外扩 offset 格」判定玩家是否接近整栋楼（GetPrefabFromWorldPos 是按 POI 起点精确匹配，不能用）。
    static int WholePoiRadius = 12;           // 格，4-32；玩家进入 POI 包围盒外扩这么多格即触发整楼
    static FieldInfo F_IsSpawned;             // SleeperVolume.isSpawned 是 private ⇒ 反射做「全楼已生成」预筛
    static bool WholePoiInformed = false;
    static float WholePoiLogAt = 0f;

    // ========================================================================
    public void InitMod(Mod _modInstance)
    {
        try
        {
            string cfgPath = null;
            try { cfgPath = Path.Combine(_modInstance.Path, CfgName); }
            catch (Exception e) { Log.Warning(Tag + " 无法解析模组路径，使用内置默认配置：" + e.Message); }
            LoadConfig(cfgPath);

            MethodInfo m = AccessTools.Method(typeof(PrefabInstance), "ResetBlocksAndRebuild",
                new Type[] { typeof(World), typeof(FastTags<TagGroup.Global>) });
            if (m == null)
            {
                Log.Error(Tag + " 未找到 PrefabInstance.ResetBlocksAndRebuild(World, FastTags<TagGroup.Global>)，未挂载");
                return;
            }

            Harmony h = new Harmony("zz.xin.sleeperpreload");
            h.Patch(m, postfix: new HarmonyMethod(typeof(XinSleeperPreloadInit).GetMethod("Postfix", BindingFlags.Public | BindingFlags.Static)));

            // v1.1.0：安全距离闸门（挂 SleeperVolume.UpdateSpawn 的 Prefix，返回 false 即跳过本批）
            // 注意：反编译里 UpdateSpawn 带 [PublicizedFrom(Private)] —— 真实是 private，Harmony 可直接 patch。
            MethodInfo upd = AccessTools.Method(typeof(SleeperVolume), "UpdateSpawn", new Type[] { typeof(World) });
            if (upd == null)
                Log.Error(Tag + " 未找到 SleeperVolume.UpdateSpawn(World)，安全距离闸门未挂载（预生成功能照常，但附近补生成仍可能发生）");
            else
                h.Patch(upd, prefix: new HarmonyMethod(typeof(XinSleeperPreloadInit).GetMethod("UpdateSpawnPrefix", BindingFlags.Public | BindingFlags.Static)));

            // v1.3.0：相邻 chunk 补扫（挂 World.CheckSleeperVolumeTouching 的 Postfix）
            F_WorldSleeperVolumes = AccessTools.Field(typeof(World), "sleeperVolumes");
            if (F_WorldSleeperVolumes == null)
                Log.Error(Tag + " 未找到 World.sleeperVolumes（相邻 chunk 补扫未生效，可能仍出现「区块边缘不刷」）");
            // v1.4.0：isSpawned 预筛（private，反射）。取不到就只打 Warning、退化为不做预筛（功能照常）
            F_IsSpawned = AccessTools.Field(typeof(SleeperVolume), "isSpawned");
            if (F_IsSpawned == null)
                Log.Warning(Tag + " 未找到 SleeperVolume.isSpawned（整楼预生成将不做「已生成」预筛，每帧会多跑几次 update，功能不受影响）");
            MethodInfo touch = AccessTools.Method(typeof(World), "CheckSleeperVolumeTouching", new Type[] { typeof(EntityPlayer) });
            if (touch == null)
                Log.Error(Tag + " 未找到 World.CheckSleeperVolumeTouching(EntityPlayer)，相邻 chunk 补扫未挂载");
            else if (F_WorldSleeperVolumes != null)
                h.Patch(touch, postfix: new HarmonyMethod(typeof(XinSleeperPreloadInit).GetMethod("CheckTouchingPostfix", BindingFlags.Public | BindingFlags.Static)));

            if (!Enabled)
                Log.Warning(Tag + " 开启=false：补丁已挂载但不会做任何预生成，安全距离闸门也放行");

            // v1.2.0：放大「接近即开始生成」的触发范围（挂完补丁、配置读完之后）
            ApplyTriggerPadding();

            Log.Out(Tag + " v" + Version + " 已加载：任务 POI 刷新后预生成 sleeper"
                + "（只对任务POI=" + B(OnlyQuestPoi)
                + " / 仅清除任务=" + B(ClearQuests)
                + " / 仅群聚任务=" + B(InfestedQuests)
                + " / 提前触发=水平" + TriggerRadiusXZ + "格/垂直" + TriggerRadiusY + "格"
                + " / 安全距离=" + SafeDistance.ToString("0.#", CultureInfo.InvariantCulture) + "m"
                + " / 整楼触发=外扩" + WholePoiRadius + "格"
                + " / 调试日志=" + B(DebugLog)
                + "）；把触发范围放大到「接近即生成」，生成后仍是睡姿、玩家走进房间才唤醒；"
                + "玩家接近整栋楼时该 POI 的全部僵尸区一次进入生成队列（全楼层覆盖，保持睡姿）；"
                + "安全距离只做贴脸保护（默认 0 = 关闭）；相邻 chunk 也会补扫（避免站在区块边缘时建筑不刷）");
        }
        catch (Exception e)
        {
            Log.Error(Tag + " 挂载失败：" + e);
        }
    }

    // ========================================================================
    // PrefabInstance.ResetBlocksAndRebuild Postfix
    // ========================================================================
    public static void Postfix(PrefabInstance __instance, World _world, FastTags<TagGroup.Global> questTags)
    {
        if (!Enabled) return;
        try
        {
            if (__instance == null || _world == null) return;

            // 只对任务刷新触发（LastRefreshType 已被原方法写成 questTags）
            if (OnlyQuestPoi)
            {
                FastTags<TagGroup.Global> rt = __instance.LastRefreshType;
                bool hitClear = ClearQuests && rt.Test_AnySet(QuestEventManager.clearTag);
                bool hitInfested = InfestedQuests && rt.Test_AnySet(QuestEventManager.infestedTag);
                if (!hitClear && !hitInfested) return;
            }

            World world = GameManager.Instance != null ? GameManager.Instance.World : null;
            EntityPlayerLocal player = world != null ? world.GetPrimaryPlayer() : null;
            if (player == null)
            {
                if (!WarnedNoPlayer)
                {
                    WarnedNoPlayer = true;
                    Log.Warning(Tag + " 跳过预生成：主玩家尚未就绪（本条只提示一次）");
                }
                return;
            }

            List<SleeperVolume> volumes = __instance.sleeperVolumes;
            if (volumes == null || volumes.Count == 0) return;

            int ok = 0;
            int fail = 0;
            for (int i = 0; i < volumes.Count; i++)
            {
                SleeperVolume sv = volumes[i];
                if (sv == null) continue;
                // 每个 volume 单独 try/catch：一个 volume 出错绝不能中断其余 volume 或污染原方法
                try
                {
                    sv.UpdatePlayerTouched(_world, player);
                    ok++;
                }
                catch (Exception e)
                {
                    fail++;
                    if (!ExceptionLogged)
                    {
                        ExceptionLogged = true;
                        Log.Warning(Tag + " 某个 sleeper volume 预生成失败（已跳过并继续其余 volume）：" + e.Message);
                    }
                }
            }

            string poiName;
            try { poiName = (__instance.prefab != null) ? __instance.prefab.PrefabName : "<no-prefab>"; }
            catch { poiName = "<unknown>"; }

            if (!Informed)
            {
                Informed = true;
                Log.Out(Tag + " 已生效：首次在任务 POI 刷新后预生成 sleeper —— POI " + poiName
                    + "，volume " + volumes.Count + " 个，触发成功 " + ok + " 个"
                    + (fail > 0 ? "，失败 " + fail + " 个" : "") + "（仍为睡姿，玩家进门才唤醒）");
            }
            if (DebugLog)
                Log.Out(Tag + " 预生成：" + poiName + " volume=" + volumes.Count + " 成功=" + ok + " 失败=" + fail);
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Error(Tag + " Postfix 异常（已吞掉，不影响原方法）：" + e.Message);
            }
        }
    }

    // ========================================================================
    // v1.2.0：把「接近即开始生成」的触发范围放大
    //
    // 反编译实证（AC）：
    //   · SleeperVolume.triggerPaddingMin = new Vector3i(8f, 0.7f, 8f)  :304078
    //     SleeperVolume.triggerPaddingMax = new Vector3i(8f, 0.7f, 8f)  :304081
    //     两个都带 [PublicizedFrom(EAccessModifier.Private)] ⇒ **真实是 private static**，只能反射改。
    //   · CheckTrigger 里 `BoxMin - triggerPaddingMin` / `BoxMax + triggerPaddingMax`（:304657-304658）
    //     是「玩家是否接近某 volume」的**唯一判据**。
    //   · WorldInit()（:304244）不重置这两个字段（只建随机数）⇒ 改一次即全局生效。
    //   · UL 2.7.40 没有碰 triggerPadding / UpdateSpawn / CheckTrigger ⇒ 安全。
    // 这是全局静态、对所有 POI 生效（含非任务 POI）—— 用户要的就是「走到哪提前刷到哪」。
    // 唤醒逻辑（CheckTouching 的 -0.1 / -0.3 padding）一个字不改：进入房间才唤醒。
    // ========================================================================
    static void ApplyTriggerPadding()
    {
        try
        {
            Vector3i pad = new Vector3i(TriggerRadiusXZ, TriggerRadiusY, TriggerRadiusXZ);
            FieldInfo fMin = AccessTools.Field(typeof(SleeperVolume), "triggerPaddingMin");
            FieldInfo fMax = AccessTools.Field(typeof(SleeperVolume), "triggerPaddingMax");
            if (fMin == null || fMax == null)
            {
                Log.Error(Tag + " 未找到 SleeperVolume.triggerPaddingMin/Max（提前触发范围未生效，仍按原版 8/0.7/8）");
                return;
            }
            fMin.SetValue(null, pad);
            fMax.SetValue(null, pad);
            Log.Out(Tag + " 提前触发范围已生效：水平 " + TriggerRadiusXZ + " 格 / 垂直 " + TriggerRadiusY
                + " 格（原版 8 / 0.7）；玩家接近该范围即开始生成，唤醒仍要走进房间");
        }
        catch (Exception e)
        {
            Log.Error(Tag + " 设置提前触发范围失败（不影响其它功能，仍按原版触发范围）：" + e.Message);
        }
    }

    // ========================================================================
    // v1.1.0：SleeperVolume.UpdateSpawn Prefix —— 安全距离闸门
    //
    // 动机：预生成只覆盖「任务刷新那一刻玩家在商人处」的理想路径，以下三种情况仍会在玩家附近补出来：
    //   ① UpdatePlayerTouched 内 wasCleared && worldTime < respawnTime 早退（POI 刚清过、仍在冷却）
    //   ② FindFathestSpawnFromPlayers 要求 world.CanSleeperSpawnAtPos(pos)，远处未加载/cull 的点被跳过
    //   ③ cSpawnPerTickMax = 2 让预生成分批，玩家很快进场时后续批次还在身边继续生成
    // 这里在每一批生成前量一次玩家到 volume 包围盒的最近距离：小于安全距离就跳过本批。
    // **只做「本批跳过」**：绝不触碰 isSpawning / isSpawned / numSpawned / spawnDelay 等状态；
    // 玩家离开后 Tick 会继续调度 UpdateSpawn，自然补齐。异常一律 return true（放行原逻辑）。
    // ========================================================================
    public static bool UpdateSpawnPrefix(SleeperVolume __instance, World _world)
    {
        try
        {
            if (!Enabled || SafeDistance <= 0f) return true;
            if (__instance == null) return true;

            World world = (_world != null) ? _world : (GameManager.Instance != null ? GameManager.Instance.World : null);
            if (world == null) return true;

            EntityPlayerLocal player = null;
            try { player = world.GetPrimaryPlayer(); } catch { player = null; }
            if (player == null) return true;

            float dist = DistanceToBox(player.position, __instance.BoxMin, __instance.BoxMax);
            if (dist >= SafeDistance) return true;

            float now = Time.realtimeSinceStartup;
            if (!SafeDistanceInformed)
            {
                SafeDistanceInformed = true;
                Log.Out(Tag + " 已生效：安全距离闸门生效 —— 玩家距 volume 盒 "
                    + dist.ToString("0.#", CultureInfo.InvariantCulture) + "m < 安全距离 "
                    + SafeDistance.ToString("0.#", CultureInfo.InvariantCulture)
                    + "m，本批生成已跳过（不会在玩家身边凭空冒出；玩家离开后自然补齐）");
            }
            if (DebugLog && now >= SkipLogAt)
            {
                SkipLogAt = now + SkipLogSeconds;
                Log.Out(Tag + " 跳过本批生成：volume 盒 min(" + __instance.BoxMin.x + "," + __instance.BoxMin.y + "," + __instance.BoxMin.z
                    + ") max(" + __instance.BoxMax.x + "," + __instance.BoxMax.y + "," + __instance.BoxMax.z
                    + ")，玩家距离 " + dist.ToString("0.#", CultureInfo.InvariantCulture) + "m < "
                    + SafeDistance.ToString("0.#", CultureInfo.InvariantCulture) + "m");
            }
            return false;
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 安全距离判定异常（已放行原逻辑，绝不让沉睡僵尸永远不出）：" + e.Message);
            }
            return true;
        }
    }

    /// <summary>点到 AABB 的最近距离（米）；玩家在盒内时为 0。</summary>
    static float DistanceToBox(Vector3 p, Vector3i min, Vector3i max)
    {
        float dx = p.x < min.x ? (min.x - p.x) : (p.x > max.x ? (p.x - max.x) : 0f);
        float dy = p.y < min.y ? (min.y - p.y) : (p.y > max.y ? (p.y - max.y) : 0f);
        float dz = p.z < min.z ? (min.z - p.z) : (p.z > max.z ? (p.z - max.z) : 0f);
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // ========================================================================
    // World.CheckSleeperVolumeTouching Postfix —— v1.4.0 起是「整楼优先 + chunk 兜底」
    //
    // ① 整楼优先（v1.4.0）：用 GetPrefabFromWorldPosInsideWithOffset 判定玩家是否接近某个 POI 的
    //    包围盒（外扩 WholePoiRadius 格）；是则遍历该 POI 的 sleeperVolumes 调 UpdatePlayerTouched
    //    —— UpdatePlayerTouched 不看垂直高度 ⇒ 全楼层覆盖；**不调** CheckTouching（那会提前唤醒）。
    // ② 兜底（v1.3.0）：玩家不在任何 POI 外扩范围时，补扫玩家所在 chunk 的相邻 8 个 chunk
    //    （原方法只取本 chunk 的索引，AC:315841-315861）⇒ 解决「站在区块边缘时建筑里那块不刷」。
    // 两条路径都在 try/catch 内，异常吞掉只记一条 —— 绝不影响原方法调用方 EntityPlayer.CheckSleeperTriggers。
    // 注：World.sleeperVolumes 与 SleeperVolume.isSpawned 的真实可见性都是 private（带 [PublicizedFrom]）
    // ⇒ 都用 AccessTools.Field 反射并在 InitMod 里缓存 FieldInfo。
    // ========================================================================
    public static void CheckTouchingPostfix(World __instance, EntityPlayer _player)
    {
        try
        {
            if (!Enabled) return;
            if (__instance == null || _player == null) return;

            Vector3i bp = _player.GetBlockPosition();

            // ① 整楼优先（v1.4.0）：玩家进入某个 POI 的包围盒外扩范围 ⇒ 把该 POI 的全部 sleeper volume
            //    一次性推进生成流程。UpdatePlayerTouched 内部不看垂直高度，所以全楼层都被覆盖。
            if (WholePoiAttempt(__instance, _player, bp)) return;

            // ② 兜底（v1.3.0）：相邻 chunk 补扫
            NeighborChunkPass(__instance, _player, bp);
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 相邻 chunk 补扫异常（已吞掉，不影响原方法）：" + e.Message);
            }
        }
    }

    // ========================================================================
    // v1.4.0 整楼预生成：按 POI 包围盒（外扩 WholePoiRadius）判定，不是按距离
    //
    // 为什么用包围盒：GetPrefabFromWorldPos 是按 POI **起点**精确匹配（强等于包围盒左上角），
    // 玩家站在楼里任何非起点位置都匹配不到；GetPrefabFromWorldPosInsideWithOffset(x, z, offset)（AC:239340）
    // 才是「包围盒 + 外扩」判定 —— 这正是「接近整栋楼」的正确判据。
    // 为什么能全高度覆盖：SleeperVolume.UpdatePlayerTouched 只关心玩家是否碰到 volume 的触发盒，
    // 它不读垂直高度上限，所以遍历整楼全部 volume 就等于覆盖所有楼层（含地下室/高层）。
    // 为什么**不能**调 CheckTouching：唤醒只发生在 CheckTouching 的 TouchGroup(setActive:true)，
    // 这里调了就会把沉睡僵尸提前唤醒。生成后 Spawn 里 IsSleeperPassive = true（AC:305008），保持睡姿。
    // 性能边界：先用 SleeperVolume.isSpawned（private，反射）预筛一次，全楼都生成过就直接返回；
    // 每帧最多尝试一个 POI 的 volume 列表（不遍历世界）。
    // ========================================================================
    static bool WholePoiAttempt(World world, EntityPlayer player, Vector3i bp)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            DynamicPrefabDecorator dec = gm.GetDynamicPrefabDecorator();
            if (dec == null) return false;

            PrefabInstance pi = dec.GetPrefabFromWorldPosInsideWithOffset(bp.x, bp.z, WholePoiRadius);
            if (pi == null) return false;      // 玩家不在任何 POI 外扩范围 ⇒ 交给 chunk 兜底

            List<SleeperVolume> vols = pi.sleeperVolumes;
            if (vols == null || vols.Count == 0) return true;

            // isSpawned 预筛：全部已生成就直接跳过本帧（避免每帧空跑几十次）
            if (F_IsSpawned != null)
            {
                bool allSpawned = true;
                for (int i = 0; i < vols.Count; i++)
                {
                    SleeperVolume sv0 = vols[i];
                    if (sv0 == null) continue;
                    object v0 = null;
                    try { v0 = F_IsSpawned.GetValue(sv0); }
                    catch { v0 = null; }
                    if (!(v0 is bool) || !(bool)v0) { allSpawned = false; break; }
                }
                if (allSpawned) return true;
            }

            int ok = 0;
            int fail = 0;
            for (int i = 0; i < vols.Count; i++)
            {
                SleeperVolume sv = vols[i];
                if (sv == null) continue;
                try
                {
                    // ⚠ 只调 UpdatePlayerTouched（推进生成队列）；**绝不**调 CheckTouching / Touch（会提前唤醒）
                    sv.UpdatePlayerTouched(world, player);
                    ok++;
                }
                catch (Exception e2)
                {
                    fail++;
                    if (!ExceptionLogged)
                    {
                        ExceptionLogged = true;
                        Log.Warning(Tag + " 整楼预生成中某个 volume 出错（已跳过继续）：" + e2.Message);
                    }
                }
            }

            string poiName;
            try { poiName = pi.prefab != null ? pi.prefab.PrefabName : "<no-prefab>"; }
            catch { poiName = "<unknown>"; }

            float now = Time.realtimeSinceStartup;
            if (!WholePoiInformed)
            {
                WholePoiInformed = true;
                Log.Out(Tag + " 已生效：整楼预生成 —— POI「" + poiName + "」共 " + vols.Count
                    + " 个僵尸区，已全部进入生成队列（触发成功 " + ok + " 个"
                    + (fail > 0 ? "，失败 " + fail + " 个" : "")
                    + "；保持睡姿，进入房间才唤醒）");
            }
            if (DebugLog && now >= WholePoiLogAt)
            {
                WholePoiLogAt = now + SkipLogSeconds;
                Log.Out(Tag + " 整楼预生成：POI「" + poiName + "」volume=" + vols.Count + " 成功=" + ok + " 失败=" + fail);
            }
            return true;
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 整楼预生成判定异常（本帧交给 chunk 兜底）：" + e.Message);
            }
            return false;
        }
    }

    // ========================================================================
    // v1.3.0 相邻 chunk 补扫（保留为兜底：玩家不在任何 POI 外扩范围内时使用）
    // ========================================================================
    static void NeighborChunkPass(World world, EntityPlayer player, Vector3i bp)
    {
        try
        {
            List<SleeperVolume> vols = null;
            try { vols = F_WorldSleeperVolumes.GetValue(world) as List<SleeperVolume>; }
            catch { vols = null; }
            if (vols == null) return;

            int chunkHit = 0;
            int volHit = 0;
            for (int i = 0; i < NeighborChunkOffsets.Length; i++)
            {
                Vector3i np = new Vector3i(bp.x + NeighborChunkOffsets[i].x, bp.y, bp.z + NeighborChunkOffsets[i].z);
                Chunk ch = null;
                try { ch = world.GetChunkFromWorldPos(np) as Chunk; }
                catch { ch = null; }
                if (ch == null) continue;

                List<int> idx = null;
                try { idx = ch.GetSleeperVolumes(); }
                catch { idx = null; }
                if (idx == null || idx.Count == 0) continue;
                chunkHit++;

                lock (vols)
                {
                    for (int k = 0; k < idx.Count; k++)
                    {
                        int vi = idx[k];
                        if (vi < 0 || vi >= vols.Count) continue;
                        SleeperVolume sv = vols[vi];
                        if (sv == null) continue;
                        try
                        {
                            sv.CheckTouching(world, player);
                            volHit++;
                        }
                        catch (Exception e2)
                        {
                            if (!ExceptionLogged)
                            {
                                ExceptionLogged = true;
                                Log.Warning(Tag + " 单个 volume 的补扫 CheckTouching 异常（已跳过继续）：" + e2.Message);
                            }
                        }
                    }
                }
            }

            float now = Time.realtimeSinceStartup;
            if (!CrossChunkInformed && chunkHit > 0)
            {
                CrossChunkInformed = true;
                Log.Out(Tag + " 已生效：相邻 chunk 补扫已启用 —— 玩家所在 chunk 的 8 个邻居里有 "
                    + chunkHit + " 个登记了 sleeper volume，本次补扫调用 " + volHit
                    + " 个 volume（原方法只扫中心 chunk，站在区块边缘时建筑里那块因此不刷）");
            }
            if (DebugLog && now >= CrossChunkLogAt && chunkHit > 0)
            {
                CrossChunkLogAt = now + SkipLogSeconds;
                Log.Out(Tag + " 相邻 chunk 补扫：邻居带 volume 的 chunk=" + chunkHit + "，补扫 volume=" + volHit);
            }
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 相邻 chunk 补扫异常（已吞掉，不影响原方法）：" + e.Message);
            }
        }
    }

    static string B(bool v) { return v ? "开" : "关"; }

    // ========================================================================
    // 配置
    // ========================================================================
    static void LoadConfig(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            if (!string.IsNullOrEmpty(path)) WriteDefaultConfig(path);
            return;
        }
        try
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Length == 0) continue;

                if (k == "开启") Enabled = ParseBool(v, true);
                else if (k == "只对任务POI") OnlyQuestPoi = ParseBool(v, true);
                else if (k == "仅清除任务") ClearQuests = ParseBool(v, true);
                else if (k == "仅群聚任务") InfestedQuests = ParseBool(v, true);
                else if (k == "提前触发水平") TriggerRadiusXZ = ClampInt(ParseFloat(v, TriggerRadiusXZ), 8, 20);
                else if (k == "提前触发垂直") TriggerRadiusY = ClampInt(ParseFloat(v, TriggerRadiusY), 1, 8);
                else if (k == "安全距离") SafeDistance = ClampFloat(ParseFloat(v, SafeDistance), 0f, 10f);
                else if (k == "整楼触发范围") WholePoiRadius = ClampInt(ParseFloat(v, WholePoiRadius), 4, 32);
                else if (k == "调试日志") DebugLog = ParseBool(v, true);
            }
        }
        catch (Exception e)
        {
            Log.Warning(Tag + " 读取配置失败，使用默认值：" + e.Message);
        }
    }

    static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        string s = v.Trim().ToLowerInvariant();
        if (s == "true" || s == "1" || s == "是" || s == "on" || s == "yes") return true;
        if (s == "false" || s == "0" || s == "否" || s == "off" || s == "no") return false;
        return def;
    }

    static float ParseFloat(string v, float def)
    {
        float f;
        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
        if (float.TryParse(v, out f)) return f;
        return def;
    }

    static float ClampFloat(float v, float lo, float hi)
    {
        if (v < lo) return lo;
        if (v > hi) return hi;
        return v;
    }

    static int ClampInt(float v, int lo, int hi)
    {
        int i = (int)Math.Round(v);
        if (i < lo) return lo;
        if (i > hi) return hi;
        return i;
    }

    static void WriteDefaultConfig(string path)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# ZZZ_XinMod_UL · 任务 POI 预生成 sleeper（06-012 XinSleeperPreload）v" + Version + "\r\n");
            sb.Append("# 接任务把 POI 刷新后，提前把 sleeper volume 推进生成流程：僵尸在主菜单之外就摆好\n");
            sb.Append("# （仍是睡姿 passive，玩家进门才唤醒）。改完保存并重启游戏生效。\r\n");
            sb.Append("\r\n");
            sb.Append("# true=启用（false=补丁挂着但一次都不做）\r\n");
            sb.Append("开启=true\r\n");
            sb.Append("# true=只在任务刷新（清除/群聚）时预生成；false=任何 PrefabInstance 重建都预生成（不推荐）\r\n");
            sb.Append("只对任务POI=true\r\n");
            sb.Append("# 只对「清除僵尸」任务（QuestEventManager.clearTag）生效\r\n");
            sb.Append("仅清除任务=true\r\n");
            sb.Append("# 只对「群聚」任务（QuestEventManager.infestedTag）生效\r\n");
            sb.Append("仅群聚任务=true\r\n");
            sb.Append("# 提前触发半径（v1.2.0）：玩家离某个 sleeper volume 盒进入这个范围就开始生成，\r\n");
            sb.Append("# 于是到一楼门口时一楼僵尸已就位、上楼时楼上已就位（唤醒仍要走进房间）。\r\n");
            sb.Append("# 水平：格（≈米），范围 8-20，默认 12（原版是 8）。\r\n");
            sb.Append("提前触发水平=12\r\n");
            sb.Append("# 垂直：格，范围 1-8，默认 4（原版是 0.7，几乎只算同一层；4 大致覆盖上下各一层楼）。\r\n");
            sb.Append("提前触发垂直=4\r\n");
            sb.Append("# 贴脸保护（v1.1.0 的安全距离；v1.3.0 起默认关闭）：只有玩家真的贴到该 volume 盒这么近，\r\n");
            sb.Append("# 这一批才跳过。但实测它会与「提前触发」打架 —— 批次真正执行时玩家往往已经进到几米内，\r\n");
            sb.Append("# 整批被拦 ⇒ 该区域永远不生成 ⇒ 整栋楼走穿也空。所以默认 0 = 关闭。\r\n");
            sb.Append("# 范围 0-10 米；想恢复贴脸保护再调到 1-10。\r\n");
            sb.Append("安全距离=0\r\n");
            sb.Append("# 整楼触发范围（v1.4.0）：玩家进入某个 POI 的包围盒外扩这么多格内，就把该 POI 的\r\n");
            sb.Append("# 全部 sleeper volume 一次性推进生成队列（整栋楼所有楼层一起就位，仍保持睡姿）。\r\n");
            sb.Append("# 范围 4-32 格，默认 12；调大 = 楼外更远就开始刷，调小 = 要走近才刷。\r\n");
            sb.Append("整楼触发范围=12\r\n");
            sb.Append("# 打逐次预生成日志（排查用；日常可关）\r\n");
            sb.Append("调试日志=true\r\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            Log.Out(Tag + " 未找到配置文件，已写出默认配置：" + CfgName);
        }
        catch (Exception e)
        {
            Log.Warning(Tag + " 写出默认配置失败：" + e.Message);
        }
    }
}
