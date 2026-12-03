// PetSystem.cs —— 宠物护卫系统（H 模块）：驯服 / 忠诚 / 跟随传送 / 战斗 / 待命 / 目标优先级
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

public class PetData
{
    public int entityId;
    public string species;
    public string name;
    public float loyalty = 50f;
    public int kills;
    public string source = "tame";
    public bool standby;
    public bool lost;
    public int lastFeedWorldTime;
    public int lastKillDay = -1;
}

public class PetsFile
{
    public List<PetData> pets = new List<PetData>();
    public int lastDecayDay = -1;
}

public class PetManager
{
    const string ModTag = "BloodMoonCareer";

    readonly CareerManager _m;
    public PetsFile File = new PetsFile();

    readonly Dictionary<int, int> feedCount = new Dictionary<int, int>();
    readonly Dictionary<int, float> lastMoveCmd = new Dictionary<int, float>();
    readonly Dictionary<int, float> lastTeleport = new Dictionary<int, float>();
    readonly Dictionary<int, int> lastAttackTarget = new Dictionary<int, int>();

    float nextTick;
    int lastWhistleFrame = -1;
    bool suspended;

    static readonly string[] NamePool = { "雪牙", "疾风", "灰爪", "铁背", "夜巡", "尘影", "赤瞳", "霜刃" };

    public PetManager(CareerManager m) { _m = m; }

    public CareerConfig Config => _m.Config;
    public int Count
    {
        get
        {
            int c = 0;
            foreach (var p in File.pets) if (!p.lost) c++;
            return c;
        }
    }

    // ================= 持久化 =================

    public void EnsureLoaded()
    {
        File = new PetsFile();
        if (_m.PetPath == null) return;
        try
        {
            if (System.IO.File.Exists(_m.PetPath))
            {
                var loaded = JsonConvert.DeserializeObject<PetsFile>(System.IO.File.ReadAllText(_m.PetPath));
                if (loaded != null) File = loaded;
            }
            if (File.pets == null) File.pets = new List<PetData>();
            XinLog.Info($"宠物读取：{File.pets.Count} 条记录（有效 {Count} 只，上限 {Config.MaxPets}）");
        }
        catch (Exception e)
        {
            XinLog.Err($"宠物读取失败: {e.Message}");
            File = new PetsFile();
        }
    }

    public void Save()
    {
        if (_m.PetPath == null) return;
        CareerManager.WriteAtomic(_m.PetPath, File);
    }

    // ================= 查询 =================

    public bool IsPet(int entityId)
    {
        foreach (var p in File.pets)
            if (!p.lost && p.entityId == entityId) return true;
        return false;
    }

    public PetData Find(int entityId)
    {
        foreach (var p in File.pets)
            if (!p.lost && p.entityId == entityId) return p;
        return null;
    }

    public bool CanTameMore => Count < Math.Max(0, Config.MaxPets);

    // ================= 主 Tick =================

    // 每帧调用：只处理「按下那一刻」才成立的 GetKeyDown 类按键。
    // 绝不能放进 0.5s 节流的 Tick —— GetKeyDown 只在按下那一帧为 true，
    // 放节流里会让玩家按 V/B 有 90%+ 概率被漏掉（喂食/口哨"按了没反应"的根因）。
    public void HandleInput(World world, EntityPlayerLocal player)
    {
        if (!Config.PetsEnabled) return;
        suspended = false;
        HandleFeeding(world, player);
        HandleWhistle(player);
    }

    // 0.5s 节流：AI 驱动（跟随/传送/战斗/忠诚衰减）。按键类操作不在这里。
    public void Tick(World world, EntityPlayerLocal player)
    {
        if (Time.realtimeSinceStartup < nextTick) return;
        nextTick = Time.realtimeSinceStartup + 0.5f;

        if (!Config.PetsEnabled) return;
        suspended = false;

        DecayLoyalty(world);
        TickPets(world, player);
    }

    // ---------------- 驯服 / 喂食 ----------------

    void HandleFeeding(World world, EntityPlayerLocal player)
    {
        if (!Input.GetKeyDown(Config.TameKey)) return;

        var held = player.inventory.holdingItemItemValue;
        if (held == null || held.IsEmpty()) return;

        var animal = FindTargetAnimal(world, player);
        if (animal == null)
        {
            CareerManager.Toast(player, "准星前方 3 米内没有可喂食的动物（手持食物靠近野生动物）");
            return;
        }

        string species = animal.EntityClass != null ? animal.EntityClass.entityClassName : animal.GetType().Name;
        PetData owned = Find(animal.entityId);

        // 已驯服：喂食回忠诚 / 医疗包治疗
        if (owned != null)
        {
            FeedOwned(player, animal, owned, held);
            return;
        }

        if (!IsTameable(species)) { CareerManager.Toast(player, $"这不是可驯服的物种（{species}）"); return; }
        if (!CanTameMore) { CareerManager.Toast(player, $"宠物已满（上限 {Config.MaxPets} 只）"); return; }

        string foods = Config.FoodMap.TryGetValue(species.ToLowerInvariant(), out var f) ? f : null;
        if (foods == null) { CareerManager.Toast(player, $"{species} 没有配置食物映射"); return; }
        if (Array.IndexOf(foods.Split(','), held.ItemClass.Name) < 0)
        {
            CareerManager.Toast(player, $"{SpeciesLabel(species)} 不吃这个（要 {string.Join("/", foods.Split(','))}）");
            return;
        }

        // 喂食窗口：把动物拉成"等待喂食"状态
        try { animal.SetAttackTarget(null, 0); } catch { }

        if (!ConsumeOne(player, held)) { CareerManager.Toast(player, "手里没有可消耗的食物"); return; }

        int c = feedCount.TryGetValue(animal.entityId, out var v) ? v + 1 : 1;
        feedCount[animal.entityId] = c;
        int need = Math.Max(1, Config.TameFeedsNeeded);

        if (c < need)
        {
            CareerManager.Toast(player, $"投喂 {SpeciesLabel(species)}：{c}/{need}");
            XinLog.Info($"投喂 {species}(#{animal.entityId}) {c}/{need}");
            return;
        }

        // 驯服成功
        feedCount.Remove(animal.entityId);
        var pet = new PetData
        {
            entityId = animal.entityId,
            species = species,
            name = AutoName(),
            loyalty = 50f,
            source = "tame",
            lastFeedWorldTime = (int)world.worldTime
        };
        File.pets.Add(pet);
        Save();
        _m.NotePetTamed();   // 「驯兽师」称号统计
        try
        {
            animal.SetAttackTarget(null, 0);
            animal.SetPosition(player.position + player.transform.forward * 1.5f);
        }
        catch { }

        XinLog.Info($"驯服成功：{pet.name}（{species} #{pet.entityId}），宠物 {Count}/{Config.MaxPets}");
        CareerManager.Toast(player, $"驯服成功：{pet.name}！它会跟着你、在你被攻击时反击（待命键 {Config.WhistleKey}）");
    }

    void FeedOwned(EntityPlayerLocal player, EntityAnimal animal, PetData pet, ItemValue held)
    {
        // 医疗包治疗濒死宠物
        if (held.ItemClass.Name == "medicalFirstAidKit" && animal.Health < animal.GetMaxHealth() * 0.3f)
        {
            if (!ConsumeOne(player, held)) return;
            try { animal.Health = animal.GetMaxHealth(); } catch { }
            pet.loyalty = Mathf.Clamp(pet.loyalty + Config.LoyaltyHealBonus, 0f, 100f);
            Save();
            CareerManager.Toast(player, $"{pet.name} 被治疗，忠诚 {pet.loyalty:0}");
            XinLog.Info($"治疗宠物 {pet.name}，忠诚 {pet.loyalty:0}");
            return;
        }

        int need = 1000 / 60 * Mathf.Max(0, Mathf.RoundToInt(Config.FeedCooldownMin));
        int now = (int)animal.world.worldTime;
        if (now - pet.lastFeedWorldTime < need)
        {
            int left = Mathf.CeilToInt((need - (now - pet.lastFeedWorldTime)) / (1000f / 60f));
            CareerManager.Toast(player, $"{pet.name} 还不饿（{left} 游戏分钟后再来）");
            return;
        }

        string foods = Config.FoodMap.TryGetValue(pet.species.ToLowerInvariant(), out var f) ? f : null;
        if (foods == null || Array.IndexOf(foods.Split(','), held.ItemClass.Name) < 0)
        {
            CareerManager.Toast(player, $"{pet.name} 不吃这个");
            return;
        }
        if (!ConsumeOne(player, held)) return;

        pet.lastFeedWorldTime = now;
        pet.loyalty = Mathf.Clamp(pet.loyalty + Config.LoyaltyPerFeed, 0f, 100f);
        Save();
        string tier = TierLabel(pet.loyalty);
        CareerManager.Toast(player, $"喂食 {pet.name}，忠诚 {pet.loyalty:0}（{tier}）");
        XinLog.Info($"喂食宠物 {pet.name}，忠诚 {pet.loyalty:0}");
    }

    bool ConsumeOne(EntityPlayerLocal player, ItemValue held)
    {
        try
        {
            // 手持物品在腰带（inventory），不在背包（bag）。
            // 反编译实证（AC:144201-144204）：原版消耗是 inventory.DecItem 优先、bag 兜底。
            // 旧实现只扣 bag → 手持生肉扣不到、返回 0 → 喂食永不消耗（已知风险 2）。
            if (player.inventory.DecItem(held, 1) > 0) return true;
            if (player.bag.DecItem(held, 1) > 0) return true;
            return false;
        }
        catch (Exception e)
        {
            XinLog.Warn($"消耗物品失败: {e.Message}");
            return false;
        }
    }

    EntityAnimal FindTargetAnimal(World world, EntityPlayerLocal player)
    {
        try
        {
            Vector3 fwd = player.transform.forward;
            Vector3 center = player.position + fwd * 1.6f + Vector3.up * 0.6f;
            var list = world.GetEntitiesInBounds(player, new Bounds(center, new Vector3(3.2f, 3f, 3.2f)), false);
            EntityAnimal best = null;
            float bestScore = float.MaxValue;
            foreach (var e in list)
            {
                var a = e as EntityAnimal;
                if (a == null || a.IsDead()) continue;
                if (Find(a.entityId) != null) { if (best == null) best = a; continue; }
                Vector3 d = a.position - player.position;
                if (d.magnitude > 3.2f) continue;
                float score = Vector3.Angle(fwd, d);
                if (score < bestScore) { bestScore = score; best = a; }
            }
            return best;
        }
        catch (Exception e)
        {
            XinLog.Warn($"寻找动物失败: {e.Message}");
            return null;
        }
    }

    bool IsTameable(string species)
    {
        if (string.IsNullOrEmpty(species)) return false;
        foreach (var s in Config.TameableSpecies.Split(','))
        {
            var t = s.Trim();
            if (t.Length == 0) continue;
            if (t == "animalDireWolf" && !Config.DireWolfEnabled) continue;
            if (t.Equals(species, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static string SpeciesLabel(string species)
    {
        switch (species)
        {
            case "animalWolf": return "狼";
            case "animalDireWolf": return "恐狼";
            case "animalBear": return "灰熊";
            case "animalMountainLion": return "山狮";
            case "animalCoyote": return "郊狼";
            default: return species;
        }
    }

    public static string TierLabel(float loyalty)
    {
        if (loyalty >= 80f) return "忠实";
        if (loyalty >= 40f) return "信任";
        return "陌生";
    }

    string AutoName()
    {
        var used = new HashSet<string>();
        foreach (var p in File.pets) used.Add(p.name);
        foreach (var n in NamePool) if (!used.Contains(n)) return n;
        return "忠犬" + (File.pets.Count + 1);
    }

    // ---------------- 口哨 / 行为 ----------------

    void HandleWhistle(EntityPlayerLocal player)
    {
        if (!Input.GetKeyDown(Config.WhistleKey)) return;
        if (Time.frameCount == lastWhistleFrame) return;
        lastWhistleFrame = Time.frameCount;

        PetData closest = null;
        float best = float.MaxValue;
        foreach (var p in File.pets)
        {
            if (p.lost) continue;
            var e = _m.WorldRef()?.GetEntity(p.entityId);
            if (e == null) continue;
            float d = e.GetDistance(player);
            if (d < best) { best = d; closest = p; }
        }
        if (closest == null) { CareerManager.Toast(player, "附近没有你的宠物"); return; }
        closest.standby = !closest.standby;
        Save();
        CareerManager.Toast(player, $"{closest.name} {(closest.standby ? "原地待命" : "跟随中")}");
    }

    void DecayLoyalty(World world)
    {
        int day = GameUtils.WorldTimeToDays(world.worldTime);
        if (File.lastDecayDay == day) return;
        File.lastDecayDay = day;

        bool changed = false;
        foreach (var p in File.pets)
        {
            if (p.lost) continue;
            p.loyalty = Mathf.Clamp(p.loyalty + Config.LoyaltyDecayPerDay, 0f, 100f);
            changed = true;
            if (p.loyalty <= 0f)
            {
                p.lost = true;
                XinLog.Info($"{p.name} 忠诚归零，转野生离队");
                var pl = CareerManager.LocalPlayer();
                if (pl != null) CareerManager.Toast(pl, $"{p.name} 已离你而去（忠诚归零）");
            }
        }
        if (changed) Save();
    }

    void TickPets(World world, EntityPlayerLocal player)
    {
        bool dirty = false;
        foreach (var p in File.pets)
        {
            if (p.lost) continue;
            var e = world.GetEntity(p.entityId) as EntityAnimal;
            if (e == null)
            {
                // 实体不在加载范围：保持登记，等它重新加载
                continue;
            }
            if (e.IsDead())
            {
                p.lost = true;
                dirty = true;
                XinLog.Info($"宠物 {p.name} 已阵亡（永久失去）");
                CareerManager.Toast(player, $"{p.name} 阵亡了");
                continue;
            }

            float dist = e.GetDistance(player);

            // 传送（>40m 且 10 秒一次）
            if (dist > Config.TeleportDist)
            {
                float last;
                if (!lastTeleport.TryGetValue(p.entityId, out last)) last = 0f;
                if (Time.realtimeSinceStartup - last > 10f)
                {
                    lastTeleport[p.entityId] = Time.realtimeSinceStartup;
                    try
                    {
                        e.SetPosition(player.position + player.transform.forward * 2f + Vector3.up * 0.3f);
                        XinLog.Info($"AI·传送：{p.name} 距 {dist:0}m 超 {Config.TeleportDist:0}m，传送回玩家身边");
                    }
                    catch { }
                }
                continue;
            }

            if (p.standby) continue;

            // 战斗：锁定攻击玩家的敌对目标
            EntityAlive target = FindHostileTarget(world, e, player);
            if (target != null)
            {
                try
                {
                    e.SetAttackTarget(target, 120);
                    // R3：压制「受伤撤退」AI。EAIRunawayWhenHurt.CanExecute() 首行即
                    // GetRevengeTarget()，为空则直接 return false（反编译 AC:111822-111824）。
                    // 清空复仇目标 = 从源头关掉撤退/逃跑倾向，宠物被重创也不逃跑。
                    e.SetRevengeTarget(null);
                }
                catch { }

                int lastT;
                if (!lastAttackTarget.TryGetValue(p.entityId, out lastT)) lastT = -1;
                if (lastT != target.entityId)
                {
                    lastAttackTarget[p.entityId] = target.entityId;
                    XinLog.Info($"AI·指令：{p.name} 锁定敌对目标 #{target.entityId}（{(target.EntityClass != null ? target.EntityClass.entityClassName : "?")}）");
                }
                continue;
            }

            // 跟随：5~15m 内趋近，>15m 追
            if (dist > Config.FollowMax)
            {
                float last;
                if (!lastMoveCmd.TryGetValue(p.entityId, out last)) last = 0f;
                if (Time.realtimeSinceStartup - last > 1f)
                {
                    lastMoveCmd[p.entityId] = Time.realtimeSinceStartup;
                    try { e.moveHelper.SetMoveTo(player.position, false); } catch { }
                }
            }
        }
        if (dirty) Save();
    }

    EntityAlive FindHostileTarget(World world, EntityAnimal pet, EntityPlayerLocal player)
    {
        try
        {
            var list = world.GetEntitiesInBounds(player, new Bounds(player.position, new Vector3(24f, 12f, 24f)), false);
            EntityAlive best = null;
            float bestD = float.MaxValue;
            foreach (var ent in list)
            {
                var enemy = ent as EntityEnemy;
                if (enemy == null || enemy.IsDead()) continue;
                var t = enemy.GetAttackTarget();
                if (t != null && (t == player || (t.entityId == player.entityId))) { }
                else if (enemy.GetDistance(player) > 18f) continue;
                float d = enemy.GetDistance(pet);
                if (d < bestD) { bestD = d; best = enemy; }
            }
            return best;
        }
        catch { return null; }
    }

    // ---------------- 全局开关 / 事件入口 ----------------

    public void SuspendAll()
    {
        // suspended 防重入：PetsEnabled=false 时 HandleInput/Tick 都已短路，
        // 但 SuspendAll 仍可能被 OnGameUpdate 反复调用；置位后不再遍历/保存（R1 零开销）。
        if (suspended) return;
        suspended = true;

        bool changed = false;
        foreach (var p in File.pets)
        {
            if (p.lost) continue;
            p.lost = true;
            changed = true;
        }
        if (changed)
        {
            Save();
            XinLog.Info($"宠物系统关闭：全部宠物转野生（数据保留，重新开启后不自动回归）");
        }
    }

    public void NotePetKill(EntityAlive pet)
    {
        var p = Find(pet.entityId);
        if (p == null) return;
        p.kills++;
        p.loyalty = Mathf.Clamp(p.loyalty + Config.LoyaltyKillBonus, 0f, 100f);
        Save();
    }

    // 赠礼：不生成新实体（EntityClass.list 是 MemoryPack 类型，按名查会拖进 MemoryPack 依赖），
    // 改为「认领附近一只同种野生动物」，找不到就如实返回 null。
    public PetData GiftPet(string species, string name)
    {
        if (!CanTameMore) return null;
        var player = CareerManager.LocalPlayer();
        var world = _m.WorldRef();
        if (player == null || world == null) return null;

        EntityAnimal best = null;
        try
        {
            var list = world.GetEntitiesInBounds(player, new Bounds(player.position, new Vector3(80f, 24f, 80f)), false);
            foreach (var ent in list)
            {
                var a = ent as EntityAnimal;
                if (a == null || a.IsDead()) continue;
                string sp = a.EntityClass != null ? a.EntityClass.entityClassName : null;
                if (sp != species) continue;
                if (Find(a.entityId) != null) continue;
                best = a;
                break;
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"寻找赠礼对象失败: {e.Message}");
        }

        if (best == null)
        {
            XinLog.Info($"连击达标记：附近 80 米内没有可认领的 {SpeciesLabel(species)}，本次赠送暂缓");
            return null;
        }

        var pet = new PetData
        {
            entityId = best.entityId,
            species = species,
            name = name,
            loyalty = 80f,
            source = "bloodmoon",
            lastFeedWorldTime = (int)world.worldTime
        };
        File.pets.Add(pet);
        Save();
        XinLog.Info($"赠礼宠物：{name}（{species} #{best.entityId}，忠诚 80）");
        return pet;
    }

    // 丧尸目标重定向：宠物是低优先目标；挑战模式下该炮台不锁宠物（战友保护）
    public static EntityAlive RedirectZombieTarget(EntityAlive zombie, EntityAlive target)
    {
        try
        {
            var m = CareerManager.Instance;
            if (m == null) return target;
            if (m.Pets == null || !m.Pets.IsPet(target.entityId)) return target;

            // 战友保护：玩家炮台/陷阱类单位不把宠物当目标（Config 可关）
            if (m.Config.TrapProtection && zombie is EntityTurret) return null;

            if (m.Config.ZombiePriorityMode <= 0) return target;
            if (!(zombie is EntityEnemy)) return target;
            var player = CareerManager.LocalPlayer();
            if (player == null || player.IsDead()) return target;
            if (player.GetDistance(target) > 40f) return target;
            return player;
        }
        catch { return target; }
    }
}
