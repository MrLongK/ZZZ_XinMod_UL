using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

// XinRandomEvents —— 事件实现（E6~E10）

// ============ E6 浓雾之夜（A2 中档可弃：默认 Enabled=false 暂缓） ============
// 卡点说明：V2.6 雾由 WeatherManager/SkyManager 每帧驱动（stormFog/fogDensity 会被天气系统重算），
// 无干净的「单晚覆盖」公开接口；可靠实现需每帧强制写值 = 挂钩天气系统底层，违反 A2「禁硬补丁天气管理器」红线。
// 故本事件默认暂缓（Config 里 fog.Enabled=false）。下方为尝试性实现，仅供将来启用作参考。
public class EventFogNight : IRandomEvent
{
    public string Id => "fog";
    long endTime;

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        endTime = (long)mgr.WorldRef().GetWorldTime() + 24000L;
        rec.endDayTime = endTime;
        TrySetFog(0.85f);
        RandomEventsManager.ToastKey(player, "xin_event_fog_toast", "今夜将起大雾，视线会很差");
        mgr.PublishEventNotice(Id, "全地图夜间生效（无需前往）", mgr.NoticeTime(endTime));
    }

    public bool Update(RandomEventsManager mgr)
    {
        var t = (long)mgr.WorldRef().GetWorldTime();
        bool active = t < endTime;
        if (active)
            TrySetFog(0.85f); // 每帧保持（即挂钩底层的风险点）
        else
            TrySetFog(0f);    // 次日恢复
        return active;
    }

    public void Terminate(RandomEventsManager mgr) => TrySetFog(0f);

    void TrySetFog(float v)
    {
        try { SkyManager.fogDensity = v; }
        catch { }
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L }); endTime = o.endTime; }
        catch { }
    }
}

// ============ E7 商人特卖日（XML buff buffXinTraderSale + 触发） ============
public class EventTraderSale : IRandomEvent
{
    public string Id => "sale";
    public const string DiscountCVar = "$xinTraderSaleDiscount";
    long endTime;
    bool applied;
    float nextEnsure;

    void EnsureApplied(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        if (player == null) return;
        float multiplier = mgr.EventCfg(Id)?.GetFloat("SaleMultiplier", 0.85f) ?? 0.85f;
        multiplier = Math.Max(0.01f, Math.Min(2f, multiplier));
        player.Buffs.SetCustomVar(DiscountCVar, 1f - multiplier, false);
        if (!player.Buffs.HasBuff("buffXinTraderSale"))
            player.Buffs.AddBuff("buffXinTraderSale", player.entityId, true, false, 0f);
        applied = true;
    }

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        EnsureApplied(mgr, player);
        endTime = (long)mgr.WorldRef().GetWorldTime() + 24000L;
        rec.endDayTime = endTime;
        RandomEventsManager.ToastKey(player, "xin_event_sale_toast", "今天商人们心情不错，全线特价！");
        mgr.PublishEventNotice(Id, "任意商人处交易时自动生效（无需前往）", mgr.NoticeTime(endTime));
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        if (Time.realtimeSinceStartup >= nextEnsure)
        {
            nextEnsure = Time.realtimeSinceStartup + 1f;
            EnsureApplied(mgr, REHelper.PrimaryPlayer(world));
        }
        return (long)world.GetWorldTime() < endTime;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        var p = REHelper.PrimaryPlayer(mgr.WorldRef());
        if (p == null) return;
        if (p.Buffs.HasBuff("buffXinTraderSale")) p.Buffs.RemoveBuff("buffXinTraderSale");
        p.Buffs.RemoveCustomVar(DiscountCVar);
        applied = false;
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, applied });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, applied = false }); endTime = o.endTime; applied = o.applied; }
        catch { }
    }
}

// ============ E8 埋藏宝藏（复用原版埋藏补给方块 cntBuriedLootStashChest） ============
public class EventBuriedTreasure : IRandomEvent, IRandomEventCleanupStatus, IRandomEventGoal
{
    public string Id => "treasure";
    long endTime;
    Vector3i pos = Vector3i.zero;
    bool placed;

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        if (REHelper.FindPosAround(world, player, 100f, 300f, false, out Vector3 p))
        {
            pos = new Vector3i((int)p.x, (int)p.y, (int)p.z);
            // 旧写法 world.GetHeight 在区块未加载时返回 0 ⇒ 埋藏宝箱落到地下；改用统一的地面高度（含地形生成器回退）
            pos.y = (int)REHelper.GroundHeight(world, pos.x, pos.z);
            try
            {
                BlockValue bv = Block.GetBlockValue("cntBuriedLootStashChest");
                placed = REHelper.SetBlockLocal(world, pos, bv);
                if (placed) FillTreasureLoot(mgr, world);
            }
            catch (Exception e) { XinLog.Warn($"埋藏宝藏放置失败: {e.Message}"); }
        }
        endTime = placed ? mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L) : (long)world.GetWorldTime();
        rec.endDayTime = endTime;
        if (placed)
        {
            string dir = RandomEventsManager.DirectionText(player.position, new Vector3(pos.x, pos.y, pos.z));
            RandomEventsManager.ToastKey(player, "xin_event_treasure_toast", "地下埋着一份宝藏，{0}——留意地面的标记", dir);
        }
        else
        {
            RandomEventsManager.ToastKey(player, "xin_event_treasure_failed", "一份宝藏的线索遗失在了荒野中……");
        }
        string treasurePlace = placed && player != null
            ? REHelper.CoarsePlace(world, player.position, new Vector3(pos.x, pos.y, pos.z)) + "（留意地面标记）"
            : "本次未能选点（没有埋下宝藏）";
        mgr.PublishEventNotice(Id, treasurePlace, placed ? mgr.NoticeTime(endTime) : "立即结束");
    }

    void FillTreasureLoot(RandomEventsManager mgr, World world)
    {
        var loot = world.GetTileEntity(pos) as TileEntityLootContainer;
        if (loot == null) return; // 方块已放下，仍保留 placed 以便到期回收
        string manifest = mgr.EventCfg(Id)?.Get("Loot", "resourceMechanicalParts:4,resourceForgedIron:8,ammo9mmBulletAP:30,medicalFirstAidKit:1")
            ?? "resourceMechanicalParts:4,resourceForgedIron:8,ammo9mmBulletAP:30,medicalFirstAidKit:1";
        loot.SetEmpty();
        int slot = 0;
        foreach (var part in manifest.Split(','))
        {
            if (slot >= loot.items.Length) break;
            var pair = part.Split(':');
            string itemName = pair[0].Trim();
            int count = pair.Length > 1 && int.TryParse(pair[1], out int n) ? Math.Max(1, n) : 1;
            ItemValue item = ItemClass.GetItem(itemName);
            if (item != null && !item.IsEmpty()) loot.items[slot++] = new ItemStack(item, count);
        }
        loot.lootListName = null;
        loot.bTouched = true;
        loot.bWasTouched = true;
        loot.worldTimeTouched = world.GetWorldTime();
        loot.SetModified();
    }

    public bool Update(RandomEventsManager mgr)
    {
        return (long)mgr.WorldRef().GetWorldTime() < endTime;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        // 超时回收：移除宝藏方块
        if (placed && pos != Vector3i.zero)
        {
            try
            {
                var world = mgr.WorldRef();
                BlockValue bv = world.GetBlock(pos);
                string name = bv.Block.GetBlockName();
                if (name == "cntBuriedLootStashChest" || name == "cntBuriedLootStashChestInsecure")
                    REHelper.SetBlockLocal(world, pos, BlockValue.Air);
            }
            catch { }
        }
    }

    // 完成目标：宝藏箱被取空
    public bool IsGoalCompleted(RandomEventsManager mgr)
    {
        if (!placed) return false;
        var world = mgr.WorldRef();
        if (world == null) return false;
        var loot = world.GetTileEntity(pos) as TileEntityLootContainer;
        if (loot == null) return false;
        foreach (var stack in loot.items) if (!stack.IsEmpty()) return false;
        return true;
    }

    public bool IsCleanupComplete(RandomEventsManager mgr)
    {
        if (!placed || pos == Vector3i.zero) return true;
        var world = mgr.WorldRef();
        if (world == null) return false;
        if (world.GetChunkFromWorldPos(pos) as Chunk == null) return false;
        string name = world.GetBlock(pos).Block.GetBlockName();
        return name != "cntBuriedLootStashChest" && name != "cntBuriedLootStashChestInsecure";
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, x = pos.x, y = pos.y, z = pos.z, placed });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, x = 0, y = 0, z = 0, placed = false }); endTime = o.endTime; pos = new Vector3i(o.x, o.y, o.z); placed = o.placed; }
        catch { }
    }
}

// ============ E9 夜袭警报（自研波次：22:00 起 LCB 外进攻，天亮停） ============
public class EventNightRaid : IRandomEvent, IRandomEventCleanupStatus
{
    public string Id => "raid";
    long startTime;   // 当晚 22:00
    long endTime;     // 次日 4:00
    int totalSpawned;
    int waveCount;
    int targetWaves;
    int targetTotal;
    long nextWaveTime;
    bool warnedDone;
    Vector3 raidCenter;
    bool hasCenter;
    float nextOrderRefresh;
    readonly List<REHelper.TrackedEntity> spawned = new List<REHelper.TrackedEntity>();

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        ulong now = world.GetWorldTime();
        int day = GameUtils.WorldTimeToDays(now);
        startTime = (long)GameUtils.DayTimeToWorldTime(day, 22, 0);
        endTime = (long)GameUtils.DayTimeToWorldTime(day + 1, 4, 0);
        nextWaveTime = startTime;
        totalSpawned = 0;
        waveCount = 0;
        targetWaves = mgr.Rng.RandomRange(2, 4);
        targetTotal = Math.Min(30, 15 + REHelper.GameStage(player) / 8 + mgr.Rng.RandomRange(0, 4));
        warnedDone = false;
        raidCenter = player != null ? player.position : Vector3.zero;
        hasCenter = player != null;
        spawned.Clear();
        nextOrderRefresh = 0f;
        rec.endDayTime = endTime;
        RandomEventsManager.ToastKey(player, "xin_event_raid_toast", "今夜似乎不太平静……");
        mgr.PublishEventNotice(Id, "你当前据点（领地石）外围 50~150 米，尸群会朝基地方向寻路", mgr.NoticeTime(endTime));
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        long now = (long)world.GetWorldTime();
        var player = REHelper.PrimaryPlayer(world);
        if (player == null) return true;

        if (now >= endTime)
        {
            if (!warnedDone)
            {
                RandomEventsManager.ToastKey(player, "xin_event_raid_end", "夜袭结束");
                warnedDone = true;
            }
            return false; // 天亮，结束
        }

        if (Time.realtimeSinceStartup >= nextOrderRefresh)
        {
            nextOrderRefresh = Time.realtimeSinceStartup + 5f;
            foreach (var track in spawned)
            {
                var e = world.GetEntity(track.id);
                if (e == null) continue;
                track.Refresh(e);
                if (e is EntityAlive alive && !alive.IsDead()) alive.SetInvestigatePosition(raidCenter, 6000, true);
            }
        }

        if (now >= nextWaveTime && waveCount < targetWaves)
        {
            int wavesLeft = targetWaves - waveCount;
            int remaining = Math.Max(1, targetTotal - totalSpawned);
            int per = wavesLeft <= 1 ? remaining : Math.Max(1, remaining / wavesLeft);
            int before = totalSpawned;
            for (int i = 0; i < per; i++)
            {
                if (REHelper.FindPosAround(world, player, 50f, 150f, true, out Vector3 pos))
                {
                    string name = REHelper.Horde[mgr.Rng.RandomRange(0, REHelper.Horde.Length)];
                    var e = REHelper.SpawnEntity(world, name, pos);
                    if (e != null)
                    {
                        totalSpawned++;
                        spawned.Add(new REHelper.TrackedEntity(e));
                        if (e is EntityAlive alive) alive.SetInvestigatePosition(raidCenter, 6000, true);
                    }
                }
            }
            if (totalSpawned > before)
            {
                waveCount++;
                nextWaveTime = now + 2000L; // 间隔 2 游戏小时；2~3 波均在 04:00 前结束
                if (player != null && waveCount == 1)
                    RandomEventsManager.ToastKey(player, "xin_event_raid_wave", "尸群正在逼近基地！");
            }
            else nextWaveTime = now + 300L; // 选点全失败不把空波计入三波，18 游戏分钟后重试
        }

        return true;
    }

    public void Terminate(RandomEventsManager mgr) { REHelper.RemoveTrackedEntities(mgr.WorldRef(), spawned); }
    public bool IsCleanupComplete(RandomEventsManager mgr) => REHelper.TrackedCleanupComplete(mgr.WorldRef(), spawned);

    public string SerializeData() => JsonConvert.SerializeObject(new { startTime, endTime, totalSpawned, waveCount, targetWaves, targetTotal, nextWaveTime, warnedDone, hasCenter, rx = raidCenter.x, ry = raidCenter.y, rz = raidCenter.z, spawned });
    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new { startTime = 0L, endTime = 0L, totalSpawned = 0, waveCount = 0, targetWaves = 0, targetTotal = 0, nextWaveTime = 0L, warnedDone = false, hasCenter = false, rx = 0f, ry = 0f, rz = 0f, spawned = new List<REHelper.TrackedEntity>() });
            startTime = o.startTime; endTime = o.endTime; totalSpawned = o.totalSpawned; waveCount = o.waveCount; nextWaveTime = o.nextWaveTime; warnedDone = o.warnedDone;
            targetWaves = o.targetWaves > 0 ? o.targetWaves : 3;
            targetTotal = o.targetTotal > 0 ? o.targetTotal : Math.Max(15, totalSpawned);
            hasCenter = o.hasCenter;
            raidCenter = new Vector3(o.rx, o.ry, o.rz);
            if (!hasCenter)
            {
                var p = GameManager.Instance.World?.GetPrimaryPlayer();
                if (p != null) { raidCenter = p.position; hasCenter = true; }
            }
            spawned.Clear();
            if (o.spawned != null) foreach (var t in o.spawned) if (t != null) spawned.Add(t);
        }
        catch { }
    }
}

// ============ E10 废弃车辆（A3 限时试验：运行时生成车辆实体，兜底残骸物资） ============
public class EventAbandonedVehicle : IRandomEvent
{
    public string Id => "vehicle";
    long endTime;
    int vehicleId = -1;
    Vector3 pos = Vector3.zero;

    static readonly string[] Vehicles = { "vehicleMinibike", "vehicleMotorcycle", "vehicleBicycle", "vehicleGyrocopter" };

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        endTime = mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L); // 目标型：铺到当天结束
        rec.endDayTime = endTime;
        vehicleId = -1;
        if (REHelper.FindRoadPosAround(world, player, 80f, 200f, out Vector3 p))
        {
            pos = p;
            string vname = Vehicles[mgr.Rng.RandomRange(0, Vehicles.Length)];
            try
            {
                Entity e = REHelper.SpawnEntity(world, vname, p);
                if (e is EntityVehicle ev)
                {
                    vehicleId = ev.entityId;
                    ev.Health = (int)(ev.GetMaxHealth() * 0.15f);
                }
                else if (e != null) { e.bWillRespawn = false; e.MarkToUnload(); }
            }
            catch (Exception ex)
            {
                XinLog.Warn($"车辆生成失败，走残骸物资兜底: {ex.Message}");
            }
        }
        else XinLog.Warn($"车辆选点失败，走残骸物资兜底");

        if (vehicleId <= 0)
        {
            if (pos == Vector3.zero) pos = player != null ? player.position + player.transform.forward * 3f : Vector3.zero;
            DropScrap(world, pos, mgr); // 选点、类型或生成任一失败都只兜底一次
            RandomEventsManager.ToastKey(player, "xin_event_vehicle_scrap_toast", "发现一堆车辆残骸——也许还能拆出点什么");
        }
        else RandomEventsManager.ToastKey(player, "xin_event_vehicle_toast", "路边停着一辆废弃的车——也许还能搜出点什么");
        string vehiclePlace = vehicleId > 0 && player != null && pos != Vector3.zero
            ? REHelper.CoarsePlace(world, player.position, pos) + "（沥青/碎石路段旁）"
            : "你周围 80~200 米（本次走残骸物资兜底）";
        mgr.PublishEventNotice(Id, vehiclePlace, mgr.NoticeTime(endTime));
    }

    void DropScrap(World world, Vector3 p, RandomEventsManager mgr)
    {
        try
        {
            // v2.1.0：禁止任何落地路径（原 ItemDropServer 已移除）—— 残骸物资直入背包，满包进 pendingRewards
            var player = REHelper.PrimaryPlayer(world);
            var list = new List<ItemStack>();
            foreach (var item in new[] { "resourceMechanicalParts", "resourceForgedIron", "resourceScrapIron" })
            {
                ItemValue iv = ItemClass.GetItem(item);
                if (iv != null && !iv.IsEmpty()) list.Add(new ItemStack(iv, 2));
            }
            if (player != null && mgr != null) mgr.SettleRewards(player, Id, list);
        }
        catch { }
    }

    public bool Update(RandomEventsManager mgr)
    {
        return (long)mgr.WorldRef().GetWorldTime() < endTime;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        if (vehicleId > 0)
        {
            var world = mgr.WorldRef();
            var e = world?.GetEntity(vehicleId);
            if (e != null) e.bWillRespawn = false;
            world?.RemoveEntity(vehicleId, EnumRemoveEntityReason.Despawned);
            VehicleManager.Instance?.RemoveUnloadedVehicle(vehicleId); // 已卸载车辆也要从台账删除
        }
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, vehicleId, x = pos.x, y = pos.y, z = pos.z });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, vehicleId = -1, x = 0f, y = 0f, z = 0f }); endTime = o.endTime; vehicleId = o.vehicleId; pos = new Vector3(o.x, o.y, o.z); }
        catch { }
    }
}