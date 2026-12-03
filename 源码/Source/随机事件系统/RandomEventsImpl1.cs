using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

// XinRandomEvents —— 事件实现（E1~E5）+ 公共辅助

public static class REHelper
{
    public class TrackedEntity
    {
        public int id = -1;
        public float x;
        public float y;
        public float z;
        public TrackedEntity() { }
        public TrackedEntity(Entity e) { id = e.entityId; Refresh(e); }
        public void Refresh(Entity e) { x = e.position.x; y = e.position.y; z = e.position.z; }
        [JsonIgnore]
        public Vector3i BlockPos => new Vector3i(Utils.Fastfloor(x), Utils.Fastfloor(y), Utils.Fastfloor(z));
    }

    public static readonly string[] Animals =
    {
        "animalRabbit", "animalChicken", "animalDoe", "animalCoyote",
        "animalPig", "animalSnake", "animalBoar"
    };

    public static readonly string[] Elites =
    {
        "zombieBikerRadiated", "zombieArleneRadiated", "zombieBurntInfernal",
        "zombieFatCopRadiated", "zombieDarleneRadiated", "zombieBowlerInfernal"
    };

    public static readonly string[] Horde =
    {
        "zombieJoe", "zombieSteveCrawler", "zombieArlene", "zombieMoe",
        "zombieYo", "zombieBusinessMan", "zombieBiker", "zombieBoe"
    };

    public static bool FindPosAround(World world, EntityPlayerLocal player, float minDist, float maxDist,
        bool avoidLandClaim, out Vector3 pos)
    {
        var rng = GameRandomManager.Instance.CreateGameRandom();
        for (int i = 0; i < 40; i++)
        {
            if (player == null) break;
            float angle = rng.RandomFloat * 360f;
            float dist = minDist + rng.RandomFloat * (maxDist - minDist);
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
            Vector3 p = player.position + dir * dist;
            // 区块未加载时 world.GetHeight 返回 0（312330-312333），会把目标埋到 y=0.5 地下；
            // 改用地形生成器高度（312340-312343，不依赖区块加载），拿不到就换下一个候选点
            float h = GroundHeight(world, p.x, p.z);
            if (h <= 2f || h >= 254f) continue;
            Vector3i bpos = new Vector3i((int)p.x, (int)h, (int)p.z);
            if (avoidLandClaim && IsInAnyLandClaim(world, bpos)) continue;
            Vector3i above = bpos; above.y += 1;
            BlockValue air = world.GetBlock(above);
            if (air.Block.shape.IsTerrain()) continue;
            pos = new Vector3(bpos.x + 0.5f, bpos.y + 0.5f, bpos.z + 0.5f);
            return true;
        }
        pos = player != null ? player.position : Vector3.zero;
        return false;
    }

    // 非 PvP 模式下公开 GetLandClaimOwner 会恒返回 Self，不能用来判空地。
    // 按原版私有实现扫描实际 lpblock、所有者和有效期，单机也能正确避让。
    public static bool IsInAnyLandClaim(World world, Vector3i pos)
    {
        var gm = GameManager.Instance;
        var players = gm != null ? gm.GetPersistentPlayerList() : null;
        if (players == null) return false;
        int size = GameStats.GetInt(EnumGameStats.LandClaimSize);
        int half = (size - 1) / 2;
        int chunks = size / 16 + 1;
        var visited = new HashSet<Chunk>();
        for (int ix = -chunks; ix <= chunks; ix++)
        for (int iz = -chunks; iz <= chunks; iz++)
        {
            var chunk = world.GetChunkFromWorldPos(new Vector3i(pos.x - half + ix * 16, pos.y, pos.z - half + iz * 16)) as Chunk;
            if (chunk == null || !visited.Add(chunk)) continue;
            var blocks = chunk.IndexedBlocks["lpblock"];
            if (blocks == null) continue;
            Vector3i origin = chunk.GetWorldPos();
            foreach (var local in blocks)
            {
                Vector3i claimPos = local + origin;
                if (!BlockLandClaim.IsPrimary(chunk.GetBlock(local))) continue;
                if (Math.Abs(claimPos.x - pos.x) > half || Math.Abs(claimPos.z - pos.z) > half) continue;
                var owner = players.GetLandProtectionBlockOwner(claimPos);
                if (owner != null && world.IsLandProtectionValidForPlayer(owner)) return true;
            }
        }
        return false;
    }

    public static bool FindRoadPosAround(World world, EntityPlayerLocal player, float minDist, float maxDist, out Vector3 pos)
    {
        for (int i = 0; i < 80; i++)
        {
            if (!FindPosAround(world, player, minDist, maxDist, true, out pos)) continue;
            var ground = new Vector3i(Utils.Fastfloor(pos.x), Utils.Fastfloor(pos.y), Utils.Fastfloor(pos.z));
            string name = world.GetBlock(ground).Block.GetBlockName();
            if (name == "terrAsphalt" || name == "terrGravel") return true;
        }
        pos = Vector3.zero;
        return false;
    }

    public static bool SetBlockLocal(World world, Vector3i pos, BlockValue value)
    {
        var chunk = world.GetChunkFromWorldPos(pos) as Chunk;
        if (chunk == null) return false;
        world.SetBlock(chunk.ClrIdx, pos, value, true, true);
        return world.GetBlock(pos).type == value.type;
    }

    public static void RemoveTrackedEntities(World world, List<TrackedEntity> tracks)
    {
        if (world == null || tracks == null) return;
        foreach (var track in tracks)
        {
            var e = world.GetEntity(track.id);
            if (e == null) continue;
            track.Refresh(e);
            if (e.IsDead() || e.IsMarkedForUnload()) continue; // 已死亡尸体走原版自然清理
            e.bWillRespawn = false;
            world.RemoveEntity(track.id, EnumRemoveEntityReason.Despawned);
        }
    }

    public static bool TrackedCleanupComplete(World world, List<TrackedEntity> tracks)
    {
        if (tracks == null || tracks.Count == 0) return true;
        if (world == null) return false;
        foreach (var track in tracks)
        {
            var e = world.GetEntity(track.id);
            if (e != null)
            {
                track.Refresh(e);
                if (!e.IsDead() && !e.IsMarkedForUnload()) return false;
            }
            else if (world.GetChunkFromWorldPos(track.BlockPos) as Chunk == null) return false; // 离线区块下次加载后继续清
        }
        return true;
    }

    // 地面高度：优先地形生成器（World.GetHeightAt，区块未加载也有效，312340-312343），
    // 退化到 World.GetHeight（= GetChunkSync(...)?.GetHeight() ?? 0，312330-312333，区块未加载返回 0 —— 这是「目标埋在地里」的根因）
    public static float GroundHeight(World world, float x, float z)
    {
        // 已加载区块：GetHeight 是真实方块高度（含 prefab 地面），最准
        int h = world.GetHeight(Utils.Fastfloor(x), Utils.Fastfloor(z));
        if (h > 1 && h < 254) return h;
        // 未加载区块：GetHeight 恒为 0，退到地形生成器高度
        float g = 0f;
        try { g = world.GetHeightAt(x, z); } catch { }
        if (g > 1f && g < 254f) return g;
        return 60f;
    }

    // 把明显陷在地下/悬空的目标拉回地表（旧存档里已生成的精英也能就地修好）
    public static bool EnsureOnGround(World world, Entity e, out float groundY)
    {
        groundY = 0f;
        if (e == null || e.IsDead()) return false;
        try
        {
            groundY = GroundHeight(world, e.position.x, e.position.z);
            if (groundY <= 1f) return false;
            float feetY = e.position.y;
            if (feetY < groundY - 2f || feetY > groundY + 6f)
            {
                e.SetPosition(new Vector3(e.position.x, groundY + 0.6f, e.position.z), true);
                return true;
            }
        }
        catch (Exception ex)
        {
            XinLog.Warn($"目标落地校正失败: {ex.Message}");
        }
        return false;
    }

    public static Entity SpawnEntity(World world, string name, Vector3 pos)
    {
        int type = EntityClass.FromString(name);
        Entity e = EntityFactory.CreateEntity(type, pos, new Vector3(0f, UnityEngine.Random.value * 360f, 0f));
        world.SpawnEntityInWorld(e);
        return e;
    }

    // 粗略地点：方位 + 距离档 + 地貌。只给「区域/大致地址」，不给精确坐标。
    public static string CoarsePlace(World world, Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        float dist = d.magnitude;
        float angle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        string[] dirs = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };
        string where = dirs[Mathf.RoundToInt(angle / 45f) % 8] + "方向"
            + (dist < 100f ? "约一百米内" : dist < 300f ? "约两三百米" : dist < 700f ? "约半公里内" : "约一公里外");
        string biome = "";
        try
        {
            var b = world != null ? world.GetBiome((int)to.x, (int)to.z) : null;
            if (b != null) biome = BiomeCn(b.m_sBiomeName);
        }
        catch { }
        return biome.Length > 0 ? where + "的" + biome : where;
    }

    static string BiomeCn(string name)
    {
        switch (name)
        {
            case "forest": return "森林";
            case "pine_forest": return "针叶林";
            case "burnt_forest": return "焚毁林地";
            case "desert": return "沙漠";
            case "snow": return "雪原";
            case "wasteland": return "荒地";
            case "underwater": return "水域";
        }
        return name ?? "";
    }

    public static EntityPlayerLocal PrimaryPlayer(World world) => world?.GetPrimaryPlayer();

    public static int GameStage(EntityPlayerLocal p)
    {
        try { return p.PartyGameStage; }
        catch { return 1; }
    }
}

// ============ E1 加密空投（复用原版空投流程） ============
public class EventAirDrop : IRandomEvent, IRandomEventCleanupStatus, IRandomEventGoal
{
    public string Id => "airdrop";
    long endTime;
    bool started;
    bool directionSent;
    AIAirDrop flight;
    float startRealtime;        // 起飞时刻（现实秒），用于「迟迟没有箱子」的超时兜底
    bool noCrateWarned;
    bool needsFlightRecovery;
    float nextFlightRetry;
    readonly List<int> ignoredCrates = new List<int>();
    readonly List<int> crateIds = new List<int>();
    readonly List<int> filledCrates = new List<int>();
    readonly List<int> constrainedCrates = new List<int>();

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        var ac = world?.GetAIDirector()?.GetComponent<AIDirectorAirDropComponent>();
        // v2.1.1：SpawnAirDrop 只在「没有在飞的空投 + AIDirector 里有存活玩家」时才成功；
        // 失败必须让玩家看得见，否则就是「宣布了空投却什么都没发生」
        started = ac != null && ac.SpawnAirDrop() && ac.activeAirDrop != null;
        startRealtime = Time.realtimeSinceStartup;
        if (started)
        {
            endTime = mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L); // 目标型：铺到当天结束
            flight = ac.activeAirDrop;
            foreach (var crate in ac.supplyCrates) ignoredCrates.Add(crate.entityId);
            RandomEventsManager.ToastKey(player, "xin_event_airdrop_toast", "一架运输机掠过——加密补给正在空投");
            mgr.PublishEventNotice(Id, "落点由运输机决定（一般在你周围数百米内）；箱子一落地，大地图/罗盘会自动出现补给标记，本模组会再报一次方位",
                mgr.NoticeTime(endTime));
            XinLog.Info($"加密空投已起飞：activeAirDrop={ac.activeAirDrop != null}，既有箱 {ac.supplyCrates.Count} 个");
        }
        else
        {
            endTime = world != null ? (long)world.GetWorldTime() : 0L;
            RandomEventsManager.Toast(player, "加密空投未能起飞（空中管制），本次空投取消");
            XinLog.Warn($"加密空投启动失败：AIDirectorAirDropComponent={(ac != null)}，本次不占槽位与冷却");
        }
        rec.endDayTime = endTime;
    }

    public bool Update(RandomEventsManager mgr)
    {
        if (!started) return false;
        var world = mgr.WorldRef();
        var ac = world?.GetAIDirector()?.GetComponent<AIDirectorAirDropComponent>();
        if (ac != null)
        {
            if (needsFlightRecovery && flight == null && crateIds.Count == 0)
            {
                // 先认领可能已经落箱但尚未写进事件台账的实体，避免读档后重复空投。
                foreach (var crate in ac.supplyCrates)
                    if (!ignoredCrates.Contains(crate.entityId)) crateIds.Add(crate.entityId);
                if (crateIds.Count == 0 && ac.activeAirDrop == null && Time.realtimeSinceStartup >= nextFlightRetry)
                {
                    nextFlightRetry = Time.realtimeSinceStartup + 5f;
                    foreach (var crate in ac.supplyCrates)
                        if (!ignoredCrates.Contains(crate.entityId)) ignoredCrates.Add(crate.entityId);
                    if (ac.SpawnAirDrop()) { flight = ac.activeAirDrop; needsFlightRecovery = false; }
                }
            }
            // 只认本事件飞机还在（或刚结束）时出现的新箱，避免误删之后原版空投。
            if (flight != null && (ac.activeAirDrop == flight || ac.activeAirDrop == null))
            {
                foreach (var crate in ac.supplyCrates)
                    if (!ignoredCrates.Contains(crate.entityId) && !crateIds.Contains(crate.entityId)) crateIds.Add(crate.entityId);
            }
            foreach (int id in crateIds)
            {
                if (!constrainedCrates.Contains(id)) ConstrainCrate(world, ac, id);
                if (!filledCrates.Contains(id) && TryFillCrate(mgr, world, id)) filledCrates.Add(id);
            }
            // v2.1.1：方位提示原来还要求 constrainedCrates 命中 —— 而箱子未实体化时 ConstrainCrate 会提前 return，
            // 导致「既不约束、也永远不发方位」。现在只要箱子上了台账就报一次方位（含地图标记提示）。
            if (!directionSent && crateIds.Count > 0)
            {
                var crate = ac.supplyCrates.Find(c => c.entityId == crateIds[0]);
                var p2 = REHelper.PrimaryPlayer(world);
                if (crate != null && p2 != null)
                {
                    string dir = RandomEventsManager.DirectionText(p2.position, crate.blockPos.ToVector3());
                    RandomEventsManager.ToastKey(p2, "xin_event_airdrop_location", "加密补给已投放，{0}（大地图/罗盘自动标记）", dir);
                    directionSent = true;
                    XinLog.Info($"加密空投落点已给出方位：{dir}（箱 {crateIds[0]}）");
                }
            }
            // 超时兜底：起飞 60 现实秒后既没有在飞的飞机、也没有任何箱子 ⇒ 判定失败并明确告知
            if (!noCrateWarned && crateIds.Count == 0 && Time.realtimeSinceStartup - startRealtime > 60f)
            {
                noCrateWarned = true;
                var p3 = REHelper.PrimaryPlayer(world);
                if (p3 != null) RandomEventsManager.Toast(p3, "加密空投未能在本时段落地，本次作废");
                XinLog.Warn($"加密空投超时（60 秒内无箱子入库），本时段作废");
                return false;
            }
        }
        return (long)world.GetWorldTime() < endTime;
    }

    void ConstrainCrate(World world, AIDirectorAirDropComponent ac, int entityId)
    {
        var cache = ac.supplyCrates.Find(c => c.entityId == entityId);
        var player = REHelper.PrimaryPlayer(world);
        if (cache == null || player == null) return;
        var entity = world.GetEntity(entityId);
        Vector3 current = entity != null ? entity.position : cache.blockPos.ToVector3();
        float dx = current.x - player.position.x;
        float dz = current.z - player.position.z;
        if (Mathf.Sqrt(dx * dx + dz * dz) <= 300f)
        {
            constrainedCrates.Add(entityId);
            return;
        }
        // 原版投点可达 700m；落地前把本事件箱转到 150~300m 的可放置位置。
        if (entity == null)
        {
            // 箱子还没实体化（还在机上）：无法搬运，但必须记入 constrained，否则会卡住方位提示
            constrainedCrates.Add(entityId);
            return;
        }
        if (!REHelper.FindPosAround(world, player, 150f, 300f, true, out Vector3 target)) return;
        entity.SetPosition(target + Vector3.up * 3f);
        ac.SetSupplyCratePosition(entityId, World.worldToBlockPos(entity.position));
        constrainedCrates.Add(entityId);
    }

    bool TryFillCrate(RandomEventsManager mgr, World world, int entityId)
    {
        var tile = world.GetTileEntity(entityId);
        var loot = tile?.GetSelfOrFeature<ITileEntityLootable>();
        if (loot == null) return false;
        const string fallback = "ammo9mmBulletAP:40,medicalFirstAidKit:1,foodCanBeef:2,resourceMechanicalParts:4";
        string manifest = mgr.EventCfg(Id)?.Get("Loot", fallback) ?? fallback;
        loot.SetEmpty(); // 防止已生成的原版物资残留在清单之外的槽位
        int slot = 0;
        foreach (var part in manifest.Split(','))
        {
            if (slot >= loot.items.Length) break;
            var pair = part.Split(':');
            int count = pair.Length > 1 && int.TryParse(pair[1], out int n) ? Math.Max(1, n) : 1;
            ItemValue item = ItemClass.GetItem(pair[0].Trim());
            if (item != null && !item.IsEmpty()) loot.items[slot++] = new ItemStack(item, count);
        }
        loot.lootListName = null;
        loot.bTouched = true;
        loot.bWasTouched = true;
        loot.worldTimeTouched = world.GetWorldTime();
        tile.SetModified();
        return true;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        var ac = world?.GetAIDirector()?.GetComponent<AIDirectorAirDropComponent>();
        if (ac != null && flight != null && ac.activeAirDrop == flight) ac.activeAirDrop = null;
        foreach (int id in crateIds)
        {
            var crate = world?.GetEntity(id);
            if (crate is EntitySupplyCrate) { crate.bWillRespawn = false; crate.MarkToUnload(); }
            if (ac != null && ac.supplyCrates.Exists(c => c.entityId == id)) ac.RemoveSupplyCrate(id);
        }
    }

    // 完成目标：本事件投放的补给箱被取空
    public bool IsGoalCompleted(RandomEventsManager mgr)
    {
        if (filledCrates.Count == 0) return false;
        var world = mgr.WorldRef();
        if (world == null) return false;
        bool anyLoaded = false;
        foreach (int id in filledCrates)
        {
            var loot = world.GetTileEntity(id)?.GetSelfOrFeature<ITileEntityLootable>();
            if (loot == null) continue;   // 区块已卸载，无法判定箱内是否取空
            anyLoaded = true;
            foreach (var stack in loot.items) if (!stack.IsEmpty()) return false;
        }
        return anyLoaded;
    }

    public bool IsCleanupComplete(RandomEventsManager mgr)
    {
        if (crateIds.Count == 0) return true;
        var world = mgr.WorldRef();
        var ac = world?.GetAIDirector()?.GetComponent<AIDirectorAirDropComponent>();
        if (world == null || ac == null) return true;
        foreach (int id in crateIds)
        {
            if (ac.supplyCrates.Exists(c => c.entityId == id)) return false;
            var e = world.GetEntity(id);
            if (e != null && !e.IsMarkedForUnload()) return false;
        }
        return true;
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, started, directionSent, noCrateWarned, ignoredCrates, crateIds, filledCrates, constrainedCrates });
    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, started = false, directionSent = false, noCrateWarned = false, ignoredCrates = new List<int>(), crateIds = new List<int>(), filledCrates = new List<int>(), constrainedCrates = new List<int>() });
            endTime = o.endTime; started = o.started; directionSent = o.directionSent; noCrateWarned = o.noCrateWarned; startRealtime = Time.realtimeSinceStartup;
            ignoredCrates.Clear(); ignoredCrates.AddRange(o.ignoredCrates);
            crateIds.Clear(); crateIds.AddRange(o.crateIds);
            filledCrates.Clear(); filledCrates.AddRange(o.filledCrates);
            constrainedCrates.Clear(); constrainedCrates.AddRange(o.constrainedCrates);
            needsFlightRecovery = started && crateIds.Count == 0;
        }
        catch { }
    }
}

// ============ E2 游荡尸群（复用原版游荡尸群系统） ============
public class EventWanderingHorde : IRandomEvent
{
    public string Id => "wandering_horde";
    long endTime;
    bool started;
    bool ensureSpawning;
    float nextSpawnRetry;

    static bool HasHorde(AIDirectorWanderingHordeComponent wc)
    {
        if (wc == null) return false;
        foreach (var spawner in wc.spawners)
            if (spawner.spawnType == AIWanderingHordeSpawner.SpawnType.Horde) return true;
        return false;
    }

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        var wc = world?.GetAIDirector()?.GetComponent<AIDirectorWanderingHordeComponent>();
        started = wc != null;
        ensureSpawning = started;
        if (started)
        {
            endTime = mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L);
            wc.StartSpawning(AIWanderingHordeSpawner.SpawnType.Horde);
            RandomEventsManager.ToastKey(player, "xin_event_horde_toast", "远处的低吼越来越近——有一大群丧尸正在经过附近");
            mgr.PublishEventNotice(Id, "你周围 50~150 米的野外行军路线附近（尸群会沿随机方向经过）", mgr.NoticeTime(endTime));
        }
        else endTime = world != null ? (long)world.GetWorldTime() : 0L;
        rec.endDayTime = endTime;
    }

    public bool Update(RandomEventsManager mgr)
    {
        if (!started) return false;
        var world = mgr.WorldRef();
        var wc = world?.GetAIDirector()?.GetComponent<AIDirectorWanderingHordeComponent>();
        // 原版不序列化 spawners；读档后必须重建，且原生选路失败时不能让事件空转。
        if (ensureSpawning && Time.realtimeSinceStartup >= nextSpawnRetry)
        {
            nextSpawnRetry = Time.realtimeSinceStartup + 5f;
            if (HasHorde(wc)) ensureSpawning = false;
            else if (wc != null)
            {
                wc.StartSpawning(AIWanderingHordeSpawner.SpawnType.Horde);
                if (HasHorde(wc)) ensureSpawning = false;
            }
        }
        return (long)world.GetWorldTime() < endTime;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        var wc = mgr.WorldRef()?.GetAIDirector()?.GetComponent<AIDirectorWanderingHordeComponent>();
        if (wc != null) wc.CleanupType(AIWanderingHordeSpawner.SpawnType.Horde);
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, started });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, started = false }); endTime = o.endTime; started = o.started; ensureSpawning = started; }
        catch { }
    }
}

// ============ E3 狂暴精英猎杀（自研） ============
public class EventBountyHunt : IRandomEvent, IRandomEventCleanupStatus
{
    public string Id => "bounty";
    int eliteId = -1;
    long endTime;
    float hpMult = 5f;
    float nextBuffRetry;
    readonly List<REHelper.TrackedEntity> tracked = new List<REHelper.TrackedEntity>();

    // 任务地点标记：与已上线的「任务僵尸小点」同法 —— 坐标版注册 + 每回合刷新坐标。
    // 不用实体版，因为实体版要过 NavObject.IsValidEntity 那道校验（卸载/尸体状态会被判无效而图标消失）。
    NavObject nav;
    string navClass;
    bool navClassResolved;
    float nextNavRefresh;
    // 任务地点与实体解耦：读档/区块卸载/尸体状态下仍能挂标记（否则 GetEntity 为 null，标记永不注册）
    Vector3 markerPos;
    bool hasMarkerPos;
    bool navLogDone;
    // 「接取只标点、靠近才生成」：spawned=false 时世界上不存在精英实体，只有地图/画面标记
    bool spawned;
    float spawnRadius = 50f;
    float nextSpawnRetry;

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        var cfg = mgr.EventCfg(Id);
        hpMult = cfg != null ? cfg.GetFloat("EliteHPMult", 5f) : 5f;
        spawnRadius = cfg != null ? cfg.GetFloat("SpawnRadius", 50f) : 50f;

        eliteId = -1;
        spawned = false;            // 接取时世界上不存在任何实体，只有坐标
        tracked.Clear();
        bool located = REHelper.FindPosAround(world, player, 80f, 150f, true, out Vector3 pos);
        endTime = located ? mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L) : (long)world.GetWorldTime();
        rec.endDayTime = endTime;
        if (located)
        {
            // 只落一个「任务地点」：生成器高度保证在地表，不加载区块、不生成实体 ⇒ 接取开销≈0
            markerPos = new Vector3(pos.x, REHelper.GroundHeight(world, pos.x, pos.z) + 0.6f, pos.z);
            hasMarkerPos = true;
            RefreshNavTick(null);
            string dir = player != null ? RandomEventsManager.DirectionText(player.position, markerPos) : "";
            RandomEventsManager.ToastKey(player, "xin_event_bounty_toast",
                "赏金令已下达：目标活动地点在{0}。地图、罗盘与画面内已用红色骷髅标出，进入 {1} 米内它才会现身，当天结束前击杀可获赏金",
                dir, Mathf.RoundToInt(spawnRadius));
            XinLog.Info($"赏金目标地点已标记（尚未生成任何实体，玩家进入 {spawnRadius:0.#} 米内才刷新）：{dir} ({markerPos.x:0.#},{markerPos.z:0.#})");
            string place = player != null
                ? REHelper.CoarsePlace(world, player.position, markerPos) + $"（红色骷髅已在大地图、罗盘与画面内标出；走近 {spawnRadius:0#} 米内目标才会现身）"
                : $"你周围 80~150 米（红色骷髅已在地图标出；走近 {spawnRadius:0#} 米内目标才会现身）";
            mgr.PublishEventNotice(Id, place, mgr.NoticeTime(endTime));
        }
        else XinLog.Warn($"赏金目标地点选取失败，本事件不进入冷却");
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        long now = (long)world.GetWorldTime();
        if (now >= endTime) return false;

        // 1) 未生成：只有玩家进入刷新范围才真正生成（接取期间零实体、零区块加载）
        if (!spawned)
        {
            RefreshNavTick(null);
            var p = REHelper.PrimaryPlayer(world);
            if (p != null && hasMarkerPos && Time.realtimeSinceStartup >= nextSpawnRetry)
            {
                Vector3 d = p.position - markerPos;
                d.y = 0f;
                if (d.magnitude <= spawnRadius) TrySpawn(mgr, world, p);
            }
            return true;
        }

        // 2) 已生成：原有跟踪逻辑
        Entity e = world.GetEntity(eliteId);
        if (e != null && !e.IsDead() && REHelper.EnsureOnGround(world, e, out float gy1))
            XinLog.Info($"赏金精英已从地下拉回地表（今日已存在的目标可继续击杀）：y→{gy1:0.##}（{e.position.x:0.#},{e.position.z:0.#}）");
        RefreshNavTick(e);          // 标记先维护：实体未加载时按台账坐标挂，加载后跟随
        if (e == null) return true;
        if (tracked.Count == 0) tracked.Add(new REHelper.TrackedEntity(e));
        else tracked[0].Refresh(e);
        if (e.IsMarkedForUnload() && !e.IsDead()) return false; // 消散/卸载不算击杀，不掉奖励
        if (e is EntityAlive alive && !alive.IsDead() && !alive.Buffs.HasBuff("buffXinEliteBounty")
            && Time.realtimeSinceStartup >= nextBuffRetry)
        {
            nextBuffRetry = Time.realtimeSinceStartup + 1f;
            long left = endTime - (long)world.GetWorldTime();
            if (left > 0) alive.Buffs.AddBuff("buffXinEliteBounty", alive.entityId, true, false, RandomEventsManager.WorldTicksToRealSeconds(left));
        }
        if (e.IsDead())
        {
            // 确认死亡才掉落奖励；掉落点用地表高度，避免尸体/坐标偏差导致奖励埋在地下
            float dropY = REHelper.GroundHeight(world, e.position.x, e.position.z) + 0.6f;
            Vector3 dropPos = new Vector3(e.position.x, dropY, e.position.z);
            // v2.1.0：原 ItemDropServer 落地已移除 —— 奖励由 EndEvent → SettleEventRewards 统一直入背包
            return false; // 事件结束
        }
        return (long)world.GetWorldTime() < endTime;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        UnregisterNavMarker();   // 标记挂在引擎全局列表里，不撤会一直留着
        REHelper.RemoveTrackedEntities(mgr.WorldRef(), tracked);
    }

    string ResolveNavClass()
    {
        if (navClassResolved) return navClass;
        navClassResolved = true;
        string[] candidates = { "xin_event_bounty", "quest", "waypoint", "backpack" };
        foreach (string c in candidates)
            if (NavObjectClass.GetNavObjectClass(c) != null) { navClass = c; break; }
        if (string.IsNullOrEmpty(navClass))
            XinLog.Warn($"赏金精英地图标记不可用：找不到 nav_object_class（本事件退化为只给方向文字）");
        else XinLog.Info($"赏金精英地图标记使用 nav_object_class=\"" + navClass + "\"");
        return navClass;
    }

    // 玩家进入刷新范围后才真正生成（商人类任务「到点才刷」的最小开销模型）
    void TrySpawn(RandomEventsManager mgr, World world, EntityPlayerLocal player)
    {
        try
        {
            string name = REHelper.Elites[mgr.Rng.RandomRange(0, REHelper.Elites.Length)];
            Entity raw = REHelper.SpawnEntity(world, name, markerPos);
            if (!(raw is EntityAlive ea) || ea.entityId <= 0)
            {
                nextSpawnRetry = Time.realtimeSinceStartup + 5f;   // 失败 5 秒后重试，避免每帧刷
                XinLog.Warn($"靠近后生成赏金精英失败，稍后重试");
                return;
            }
            REHelper.EnsureOnGround(world, ea, out float gy);
            eliteId = ea.entityId;
            spawned = true;
            tracked.Clear();
            tracked.Add(new REHelper.TrackedEntity(ea));
            ea.SetEntityName("赏金·" + ea.LocalizedEntityName);
            ea.Stats.Health.BaseMax = ea.Stats.Health.Max * hpMult;
            ea.Stats.Health.Value = ea.Stats.Health.Max;
            ea.Buffs.AddBuff("buffXinEliteBounty", ea.entityId, true, false, RandomEventsManager.WorldTicksToRealSeconds(48000L));
            markerPos = ea.position;    // 标记改成跟随真实实体位置
            XinLog.Info($"玩家已进入刷新范围（{spawnRadius:0.#} 米），赏金精英已生成：{ea.LocalizedEntityName}（{ea.position.x:0.#},{ea.position.z:0.#}，地面 y≈{gy:0.##}）");
            RandomEventsManager.ToastKey(player, "xin_event_bounty_spawn",
                "狂暴精英已现身：{0}。击杀可获赏金", RandomEventsManager.DirectionText(player != null ? player.position : markerPos, ea.position));
        }
        catch (Exception ex)
        {
            nextSpawnRetry = Time.realtimeSinceStartup + 5f;
            XinLog.Warn($"靠近生成赏金精英异常: {ex.Message}");
        }
    }

    // 每 0.5 秒维护一次：实体活着就跟随它的真实位置，否则退回台账坐标（读档后区块未载也能挂标记）
    void RefreshNavTick(Entity e)
    {
        if (Time.realtimeSinceStartup < nextNavRefresh) return;
        nextNavRefresh = Time.realtimeSinceStartup + 0.5f;
        if (e != null && !e.IsDead() && !e.IsMarkedForUnload())
        {
            markerPos = e.position;
            hasMarkerPos = true;
        }
        if (e != null && e.IsDead()) { UnregisterNavMarker(); return; }
        if (!hasMarkerPos) return;
        RefreshNavMarker(markerPos);
    }

    void RefreshNavMarker(Vector3 pos)
    {
        try
        {
            if (!NavObjectManager.HasInstance) return;
            if (nav == null)
            {
                string cls = ResolveNavClass();
                if (string.IsNullOrEmpty(cls)) return;
                // 坐标版注册（entityId 只作去重键，ownerEntity 传 null 避免与同 id 实体版标记互相顶替）
                nav = NavObjectManager.Instance.RegisterNavObject(cls, pos, "", false, eliteId, null);
                if (nav == null)
                {
                    XinLog.Warn($"赏金精英地图标记注册失败（nav_object_class=\"{cls}\"）");
                    return;
                }
                if (!navLogDone)
                {
                    navLogDone = true;
                    XinLog.Info($"赏金精英地图标记已生效：nav_object_class=\"{cls}\" 地点 ({pos.x:0.#},{pos.z:0.#})（大地图/小地图/罗盘/画面内）");
                }
            }
            if ((nav.TrackedPosition - pos).sqrMagnitude > 1f) nav.TrackedPosition = pos;
        }
        catch (Exception ex)
        {
            XinLog.Warn($"赏金精英地图标记异常: {ex.Message}");
        }
    }

    void UnregisterNavMarker()
    {
        if (nav == null) return;
        try { if (NavObjectManager.HasInstance) NavObjectManager.Instance.UnRegisterNavObject(nav); } catch { }
        nav = null;
    }

    public bool IsCleanupComplete(RandomEventsManager mgr)
    {
        if (!spawned) return false;   // 尚未生成 = 事件仍在进行（等玩家靠近），不能判为「清理完成」而提前收尾
        if (eliteId <= 0) return true;
        if (tracked.Count > 0) return REHelper.TrackedCleanupComplete(mgr.WorldRef(), tracked);
        return mgr.WorldRef()?.GetEntity(eliteId) == null; // 旧档没有位置台账，只能按已加载实体判断
    }

    public string SerializeData() => JsonConvert.SerializeObject(new
    {
        eliteId, endTime, hpMult, tracked, spawned, spawnRadius,
        hasMarkerPos, mx = markerPos.x, my = markerPos.y, mz = markerPos.z,
        nextNavRefresh, navLogDone
    });
    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new
            {
                eliteId = -1, endTime = 0L, hpMult = 5f, tracked = new List<REHelper.TrackedEntity>(),
                spawned = false, spawnRadius = 50f,
                hasMarkerPos = false, mx = 0f, my = 0f, mz = 0f, nextNavRefresh = 0f, navLogDone = false
            });
            eliteId = o.eliteId; endTime = o.endTime; hpMult = o.hpMult;
            spawnRadius = o.spawnRadius > 5f ? o.spawnRadius : 50f;
            // 旧存档里没有 spawned 字段：只要已经有实体 id 就算「已生成」，保证老存档不倒退成未生成态
            spawned = o.spawned || o.eliteId > 0;
            nextSpawnRetry = 0f;
            tracked.Clear();
            if (o.tracked != null) foreach (var t in o.tracked) if (t != null) tracked.Add(t);
            hasMarkerPos = o.hasMarkerPos;
            markerPos = new Vector3(o.mx, o.my, o.mz);
            nextNavRefresh = 0f;     // 读档后立刻重建标记
            navLogDone = false;      // 新会话重新播报一次「已生效」
            // 旧档没有 markerPos 字段：用实体台账坐标补上（tracked 里存着最后已知位置）
            if (!hasMarkerPos && tracked.Count > 0 && tracked[0] != null)
            {
                markerPos = new Vector3(tracked[0].x, tracked[0].y, tracked[0].z);
                hasMarkerPos = true;
            }
        }
        catch { }
    }
}

// ============ E4 狩猎季（自研：定向补充生成动物） ============
public class EventHuntingSeason : IRandomEvent, IRandomEventCleanupStatus
{
    public string Id => "hunting";
    long endTime;
    float nextSpawn;
    float rateMult = 3f;
    readonly List<REHelper.TrackedEntity> spawned = new List<REHelper.TrackedEntity>();

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        endTime = (long)mgr.WorldRef().GetWorldTime() + 24000L;
        rateMult = Math.Max(0f, Math.Min(10f, mgr.EventCfg(Id)?.GetFloat("HuntingRateMult", 3f) ?? 3f));
        nextSpawn = 0;
        spawned.Clear();
        rec.endDayTime = endTime;
        RandomEventsManager.ToastKey(player, "xin_event_hunting_toast", "今天附近野生动物异常活跃");
        mgr.PublishEventNotice(Id, "你周围 50~150 米的林地、水边与草地（无需前往）", mgr.NoticeTime(endTime));
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        if ((long)world.GetWorldTime() >= endTime) return false;
        var player = REHelper.PrimaryPlayer(world);
        if (player == null) return true;
        float now = Time.time;
        if (now < nextSpawn) return true;
        nextSpawn = now + (rateMult > 0f ? 45f / rateMult : 15f);
        spawned.RemoveAll(track =>
        {
            var e = world.GetEntity(track.id);
            if (e == null) return false; // 离线实体仍占名额，并保留给到期清理
            track.Refresh(e);
            return e.IsDead() || e.IsMarkedForUnload();
        });
        int cap = Mathf.RoundToInt(6f * rateMult); // 额外存活上限；默认 18，不再无限堆积
        int count = Math.Min(cap - spawned.Count, rateMult >= 2f ? 2 : 1);
        for (int i = 0; i < count; i++)
        {
            if (!REHelper.FindPosAround(world, player, 50f, 150f, false, out Vector3 pos)) continue;
            var e = REHelper.SpawnEntity(world, REHelper.Animals[mgr.Rng.RandomRange(0, REHelper.Animals.Length)], pos);
            if (e != null) spawned.Add(new REHelper.TrackedEntity(e));
        }
        return true;
    }

    public void Terminate(RandomEventsManager mgr) { REHelper.RemoveTrackedEntities(mgr.WorldRef(), spawned); }
    public bool IsCleanupComplete(RandomEventsManager mgr) => REHelper.TrackedCleanupComplete(mgr.WorldRef(), spawned);
    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, rateMult, spawned });
    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, rateMult = 3f, spawned = new List<Newtonsoft.Json.Linq.JToken>() });
            endTime = o.endTime; rateMult = o.rateMult; spawned.Clear();
            if (o.spawned == null) return;
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            Vector3 fallback = player != null ? player.position : Vector3.zero;
            foreach (var token in o.spawned)
            {
                if (token.Type == Newtonsoft.Json.Linq.JTokenType.Integer)
                    spawned.Add(new REHelper.TrackedEntity { id = token.ToObject<int>(), x = fallback.x, y = fallback.y, z = fallback.z });
                else
                {
                    var track = token.ToObject<REHelper.TrackedEntity>();
                    if (track != null) spawned.Add(track);
                }
            }
        }
        catch { }
    }
}

// ============ E5 幸运增益时段（XML buff + 触发） ============
public class EventLuckyBuff : IRandomEvent
{
    public string Id => "lucky";
    long endTime;
    string applied = "";
    float nextBuffRetry;

    static readonly string[] Buffs = { "buffXinLuckyXP", "buffXinLuckyStamina", "buffXinLuckyMelee" };
    static readonly string[] Descs = { "经验获取 +50%", "耐力消耗 -50%", "工具/近战伤害 +25%" };
    static readonly string[] DescKeys = { "xin_event_lucky_xp", "xin_event_lucky_stamina", "xin_event_lucky_melee" };

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        int idx = mgr.Rng.RandomRange(0, Buffs.Length);
        applied = Buffs[idx];
        if (player != null)
            player.Buffs.AddBuff(applied, player.entityId, true, false, 720f); // 12 现实分钟
        // buff 使用现实秒；事件终点换算为等长世界 tick，读档后仍按剩余时间恢复。
        endTime = (long)mgr.WorldRef().GetWorldTime() + RandomEventsManager.RealSecondsToWorldTicks(720f);
        rec.endDayTime = endTime;
        string effect = Localization.Get(DescKeys[idx]);
        if (string.IsNullOrEmpty(effect) || effect == DescKeys[idx]) effect = Descs[idx];
        RandomEventsManager.ToastKey(player, "xin_event_lucky_toast", "一股好运降临：{0}", effect);
        mgr.PublishEventNotice(Id, "不涉及地点（状态增益全程生效）", "720 现实秒后自动结束");
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        long ticksLeft = endTime - (long)world.GetWorldTime();
        if (ticksLeft <= 0) return false;
        var player = REHelper.PrimaryPlayer(world);
        if (player != null && !string.IsNullOrEmpty(applied) && !player.Buffs.HasBuff(applied)
            && Time.realtimeSinceStartup >= nextBuffRetry)
        {
            nextBuffRetry = Time.realtimeSinceStartup + 1f;
            player.Buffs.AddBuff(applied, player.entityId, true, false, RandomEventsManager.WorldTicksToRealSeconds(ticksLeft));
        }
        return true;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        var p = REHelper.PrimaryPlayer(mgr.WorldRef());
        if (p != null && !string.IsNullOrEmpty(applied) && p.Buffs.HasBuff(applied))
            p.Buffs.RemoveBuff(applied);
    }

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, applied });
    public void DeserializeData(string json)
    {
        try { var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, applied = "" }); endTime = o.endTime; applied = o.applied; }
        catch { }
    }
}