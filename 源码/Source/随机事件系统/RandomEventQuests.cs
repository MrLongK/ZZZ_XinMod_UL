using System;
using System.Collections.Generic;
using UnityEngine;

// XinRandomEvents —— 原版任务栏接入（把「委托任务」做成真任务对象）
// 为什么必须走真任务对象（反编译实证，artifacts\_decomp\Assembly-CSharp.decompiled.cs）：
//  · 右侧任务提示栏 = XUiC_QuestTrackerWindow（419677），它绑定 questname（QuestClass.Name）/ questtitle（QuestClass.SubTitle）
//    + 子控件目标列表（419859-419960），数据源是 QuestJournal.TrackedQuest（263971-263999）
//    ⇒ 只有**真任务**才会出现在界面右侧；自绘面板做不到与原版一致。
//  · 大地图/小地图/罗盘上的黄色感叹号 = Quest.HandleMapObject（260024，内部 260140-260172）注册 nav 对象，
//    图标取 nav_object_class "quest"（sprite_name=ui_game_symbol_quest），且只在 Quest.Tracked=true 时 IsActive（260176-260181）。
//  · 结算不需要「回头确认领赏」= Quest.CloseQuest(QuestState.Completed)（260853）：置 Completed、撤标记、清 TrackedQuest、
//    弹「完成」提示；原版商人任务的确认步骤是 QuestState.ReadyForTurnIn（259714-259721），本模组**不使用**该状态。
//  · 结算后从任务簿移除：QuestJournal.quests 是 public 字段（263944），CloseQuest 之后直接 Remove，避免任务簿越攒越多。
public static class REQuests
{
    public const string ContractHunt = "xinEventContractHunt";
    public const string ContractTravel = "xinEventContractTravel";
    public const string ContractHome = "xinEventContractHome";
    public const string ContractHold = "xinEventContractHold";
    public const string ContractNoDamage = "xinEventContractNoDamage";

    // 原版感叹号：Data\Config\nav_objects.xml 的 quest 类（sprite=ui_game_symbol_quest）
    const string MapObjectClass = "quest";

    static readonly HashSet<string> s_missingLogged = new HashSet<string>();

    // v2.4.0 防重复：上一个主题 + 最近下发过的委托地点（只存位置，用于传给原版 SetupPosition）
    static string s_lastTheme;
    static readonly List<Vector2> s_recentContractPOIs = new List<Vector2>();
    const int RecentPoiCap = 10;
    const float SamePoiDistance = 50f;

    // v2.4.1：选址最多尝试 3 次（第 3 次仍与上次同点则放弃当次下发）
    const int PositionAttempts = 3;

    // 选主题：排除上一个主题，避免连续两次同一类委托
    static string PickTheme(RandomEventsManager mgr)
    {
        var pool = new List<string>();
        for (int i = 0; i < ContractThemes.Length; i++)
        {
            if (s_lastTheme == null || ContractThemes[i] != s_lastTheme) pool.Add(ContractThemes[i]);
        }
        if (pool.Count == 0) pool.Add(ContractThemes[mgr.Rng.RandomRange(0, ContractThemes.Length)]);
        return pool[mgr.Rng.RandomRange(0, pool.Count)];
    }

    // v2.4.1：重试时换一个与本次不同的主题
    static string PickThemeExcept(RandomEventsManager mgr, string exclude)
    {
        var pool = new List<string>();
        for (int i = 0; i < ContractThemes.Length; i++)
        {
            if (ContractThemes[i] != exclude) pool.Add(ContractThemes[i]);
        }
        if (pool.Count == 0) return exclude;
        return pool[mgr.Rng.RandomRange(0, pool.Count)];
    }

    public static string IdForKind(int kind)
    {
        switch (kind)
        {
            case 1: return ContractTravel;
            case 2: return ContractHome;
            case 3: return ContractHold;
            case 4: return ContractNoDamage;
        }
        return ContractHunt;
    }

    public static bool Available(string questId) => QuestClass.GetQuest(questId) != null;

    // 正在执行商人任务？判定收窄为「玩家当前正在跟踪(tracked)的那条任务，且它是原版商人任务」：
    //   · 原版商人任务标识 = QuestClass.UniqueKey == "traderquest"（Vanilla quests.xml 实证：quest_BasicSurvival1、tier2~5_nexttrader）
    //   · 用 TrackedQuest 而非「列表里任意 InProgress」——否则一条长期挂着的 nexttrader/藏宝图会把委托整天挡死（2026-11-11 实测）
    //   · 只读 TrackedQuest，绝不赋值（铁律：不许抢原版跟进焦点）
    // v2.1.0 口径扩大：TrackedQuest 存在（且是商人任务）**或** 任务簿里存在未完成的商人派系任务。
    // 判定标识仍是 QuestClass.UniqueKey == "traderquest"（原版商人任务专属），委托任务（xin_contract_*）不算。
    public static bool HasTraderQuest(EntityPlayerLocal player)
    {
        if (player == null || player.QuestJournal == null) return false;
        var journal = player.QuestJournal;
        var tracked = journal.TrackedQuest;
        if (tracked != null && tracked.CurrentState == Quest.QuestState.InProgress)
        {
            var qc0 = QuestClass.GetQuest(tracked.ID);
            if (qc0 != null && qc0.UniqueKey == "traderquest") return true;
        }
        if (journal.quests != null)
        {
            for (int i = 0; i < journal.quests.Count; i++)
            {
                var q = journal.quests[i];
                if (q == null || q.CurrentState != Quest.QuestState.InProgress) continue;
                var qc = QuestClass.GetQuest(q.ID);
                if (qc != null && qc.UniqueKey == "traderquest") return true;
            }
        }
        return false;
    }

    // 在任务簿里找同类任务（读档后沿用，不重复入册）
    public static Quest FindLive(EntityPlayerLocal player, string questId)
    {
        if (player == null || player.QuestJournal == null || player.QuestJournal.quests == null) return null;
        var list = player.QuestJournal.quests;
        for (int i = 0; i < list.Count; i++)
        {
            var q = list[i];
            if (q != null && q.ID == questId && q.CurrentState == Quest.QuestState.InProgress) return q;
        }
        return null;
    }

    // 立任务 + 右侧提示 + 感叹号标记。返回 null 表示任务类缺失（退化为文字提示）
    public static Quest Show(EntityPlayerLocal player, string questId, Vector3 place)
    {
        if (player == null) return null;
        if (!Available(questId))
        {
            if (s_missingLogged.Add(questId))
                XinLog.Warn($"任务类 {questId} 不存在（Config\\quests.xml 未生效）：右侧任务提示退化为文字提示");
            return null;
        }
        try
        {
            var journal = player.QuestJournal;
            // 「同一 ID 只留一条」：先复用列表里已有的同 ID 任务（含已完成的那条），只把状态重置回 InProgress
            Quest q = null;
            if (journal != null && journal.quests != null)
            {
                for (int i = 0; i < journal.quests.Count; i++)
                {
                    var cand = journal.quests[i];
                    if (cand != null && cand.ID == questId) { q = cand; break; }
                }
            }
            bool reused = q != null;
            if (reused)
            {
                q.OwnerJournal = journal;
                try { q.RemoveMapObject(); } catch { }
                q.CurrentState = Quest.QuestState.InProgress;             // 259798 该属性有 setter，可复用已完成对象
            }
            else
            {
                q = QuestClass.CreateQuest(questId);
                q.OwnerJournal = journal;                                // 供 SetupQuestCode 取 OwnerPlayer
                q.SetupQuestCode();                                      // 唯一 QuestCode（260207-260213）
                journal.AddQuest(q, false);                              // notify=false：不额外弹「新任务」
            }
            q.PositionData[Quest.PositionDataTypes.Location] = place;     // 任务地点
            bool takeFocus = (journal.TrackedQuest == null);              // v2.5.2：不抢玩家已选的追踪任务
            q.Tracked = takeFocus;
            if (takeFocus) journal.TrackedQuest = q;                      // 右侧任务追踪栏
            AttachMarkers(q);
            XinLog.Info($"委托任务已显示在原版任务栏：{QuestClass.GetQuest(questId).Name}" +
                    $" - {QuestClass.GetQuest(questId).SubTitle}（地点 {place.x:0.#},{place.z:0.#}，地图/小地图/罗盘已用感叹号标注）");
            return q;
        }
        catch (Exception ex)
        {
            XinLog.Warn($"委托任务挂载失败（{questId}）：{ex.Message}");
            return null;
        }
    }

    // 结算：立即 Completed，不走 ReadyForTurnIn（无任何确认/回头交任务）
    public static void Settle(EntityPlayerLocal player, Quest q, string why)
    {
        if (q == null) return;
        try
        {
            q.CloseQuest(Quest.QuestState.Completed);
            // 故意不移出 journal.quests：下一次同类委托复用这条对象（避免「我的任务」里堆出十几条 ✓ 同名记录，
            // 见 2026-11-11 用户截图）。CloseQuest 已负责撤销追踪与地图标记。
            XinLog.Info($"委托任务已结算（{why}）：{q.ID}");
        }
        catch (Exception ex)
        {
            XinLog.Warn($"委托任务结算异常（{q.ID}）：{ex.Message}");
        }
    }

    // ── v2.1.0 委托静默通道（10 套 × 1~6 档，共 60 条定义在 Config\quests.xml）──────
    public static readonly string[] ContractThemes =
    {
        "night_watch", "escort", "recon", "purify", "repair",
        "sample", "drive", "defuse", "relic", "convoy"
    };

    static readonly HashSet<string> s_missingContractLogged = new HashSet<string>();

    // 玩家当前派系等级（= 可用最高档位）：按 byte 派系 id 0..8 取最大值，最低 1、封顶 6。
    // 用法对照 AC:140037（商人侧 player.QuestJournal.GetCurrentFactionTier(NPCInfo.QuestFaction)）；
    // 随机事件没有发布者，故取「各派系中的最高等级」作为档位上限。
    public static int FactionTierCap(EntityPlayerLocal player)
    {
        if (player == null || player.QuestJournal == null) return 1;
        int best = 0;
        for (byte id = 0; id <= 8; id++)
        {
            try
            {
                int t = player.QuestJournal.GetCurrentFactionTier(id);
                if (t > best) best = t;
            }
            catch { }
        }
        if (best < 1) best = 1;
        return best > 6 ? 6 : best;
    }

    public static string ContractQuestId(string theme, int tier) => "xin_contract_" + theme + "_t" + tier;

    // ── v2.5.2 统一显示链 / 清理 / 兜底（全 62 条委托共用）───────────────────────
    // 地图标记必须挂"任务真实存在的那一种位置数据"：
    //   Quest.HandleMapObject（AC 260024-260172）**先 RemoveMapObject() 清空旧标记**，再按 dataType 取位置；
    //   取不到就 flag=false ⇒ 既不注册新标记，旧标记也已被清掉（地图全空）。
    //   原来这里无脑传 Location，而绝大多数委托只有 POIPosition / TreasurePoint / 没有 Location，
    //   所以「入簿那一刻地图上一片空白」——用户 2026-11-14 截图实测就是这个现象。
    static void AttachMarkers(Quest q)
    {
        if (q == null || q.OwnerJournal == null) return;
        Vector3 pos;
        try
        {
            if (q.GetPositionData(out pos, Quest.PositionDataTypes.TreasurePoint))
            {
                q.HandleMapObject(Quest.PositionDataTypes.TreasurePoint, "treasure");
                return;
            }
            if (q.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition))
            {
                q.HandleMapObject(Quest.PositionDataTypes.POIPosition, MapObjectClass);
                return;
            }
            if (q.GetPositionData(out pos, Quest.PositionDataTypes.Location))
            {
                q.HandleMapObject(Quest.PositionDataTypes.Location, MapObjectClass);
                return;
            }
            if (q.GetPositionData(out pos, Quest.PositionDataTypes.Activate))
            {
                q.HandleMapObject(Quest.PositionDataTypes.Activate, "rally");
                return;
            }
            if (q.GetPositionData(out pos, Quest.PositionDataTypes.FetchContainer))
            {
                q.HandleMapObject(Quest.PositionDataTypes.FetchContainer, "fetch_container");
                return;
            }
            XinLog.Info($"委托 {q.ID} 当前还没有位置数据，等目标进入自己的阶段时由原版挂标记");
        }
        catch (Exception e)
        {
            XinLog.Warn($"委托挂标记失败（{q.ID}）：{e.Message}");
        }
    }

    // 任务簿清理：只保留最新一条委托。原来每天下发一条、从不回收未完成的旧委托，
    // 20 天就会在「我的任务」里堆出十几条 InProgress（用户 2026-11-14 截图 17 个任务图标），
    // 追踪栏点不动、切不了任务。
    static void SweepOldContracts(EntityPlayerLocal player, string keepId)
    {
        var journal = player != null ? player.QuestJournal : null;
        var list = journal != null ? journal.quests : null;
        if (list == null) return;
        int removed = 0;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var q = list[i];
            if (q == null || q.ID == keepId) continue;
            // 覆盖两套委托：现行 62 条（xin_contract_*）与早期「委托日」的 5 类（xinEventContract*），
            // 否则委托日结束时旧的那套会留在任务总览里（用户规则：一律剔除）。
            if (!q.ID.StartsWith("xin_contract_", StringComparison.Ordinal)) continue;
            if (q.CurrentState != Quest.QuestState.InProgress) continue;   // 已完成的记录留着
            try
            {
                if (journal.TrackedQuest == q) journal.TrackedQuest = null;
                try { q.RemoveMapObject(); } catch { }
                list.RemoveAt(i);
                removed++;
            }
            catch (Exception e)
            {
                XinLog.Warn($"清理旧委托失败（{q.ID}）：{e.Message}");
            }
        }
        if (removed > 0)
            XinLog.Info($"已清理 {removed} 条过期委托（任务簿只保留最新一条）");
    }

    // v2.5.4（用户规则）：把任务簿里所有 xin_contract_* 委托一律剔除 —— 不论玩家做完没做完。
    // 触发点两个：① 委托日事件结束（EventContractDay.Terminate）；② 当天不是委托日（TryDeliverContracts）。
    // 与 SweepOldContracts 的区别：那个是"下发新委托时只留最新一条"，这个是"整批清场"。
    // 用 Quest.UnhookQuest() 而不是 CloseQuest()：前者撤 hooks、撤地图对象、移除旗子方块，
    // 但**不弹完成/失败提示、不发奖励**，避免每天在屏幕中间刷一条"委托失败"。
    public static int ClearAllContracts(EntityPlayerLocal player, string why)
    {
        var journal = player != null ? player.QuestJournal : null;
        var list = journal != null ? journal.quests : null;
        if (list == null) return 0;
        int removed = 0;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var q = list[i];
            if (q == null) continue;
            // 覆盖两套委托：现行 62 条（xin_contract_*）与早期「委托日」的 5 类（xinEventContract*），
            // 否则委托日结束时旧的那套会留在任务总览里（用户规则：一律剔除）。
            if (!q.ID.StartsWith("xin_contract_", StringComparison.Ordinal)
                && !q.ID.StartsWith("xinEventContract", StringComparison.Ordinal)) continue;
            try
            {
                if (journal.TrackedQuest == q) journal.TrackedQuest = null;
                try { q.UnhookQuest(); }
                catch { try { q.RemoveMapObject(); } catch { } }
                list.RemoveAt(i);
                removed++;
            }
            catch (Exception e)
            {
                XinLog.Warn($"剔除委托失败（{q.ID}）：{e.Message}");
            }
        }
        if (removed > 0)
            XinLog.Info($"已剔除 {removed} 条委托（{why}）");
        return removed;
    }

    // ── v2.5.6：守夜 = 在自己征地块内的小型血月 ───────────────────────
    // 用户要求：「在我自己的土地征用块范围内进行守夜」，体验对齐每 7 天的固定血月。
    // 位置：优先主土地征用块（PersistentPlayerData.GetLandProtectionBlocks() 第 0 块），
    //      没有 LCB 时退回玩家当前位置。
    // 血月复用 XinMiniBloodMoon（原版 EntityGroups + EntityFactory 生成、SetAttackTarget 拉仇恨）。
    static void PrepareNightWatch(EntityPlayerLocal player, Quest q)
    {
        if (q == null || player == null) return;
        var world = GameManager.Instance != null ? GameManager.Instance.World : null;
        Vector3 spot = player.position;
        try
        {
            var gm = GameManager.Instance;
            PersistentPlayerData ppd = (gm != null && gm.persistentPlayers != null)
                ? gm.persistentPlayers.GetPlayerDataFromEntityID(player.entityId)
                : null;
            if (ppd != null)
            {
                var blocks = ppd.GetLandProtectionBlocks();
                if (blocks != null && blocks.Count > 0)
                {
                    Vector3i b = blocks[0];
                    float y = world != null ? world.GetHeightAt(b.x, b.z) : b.y;
                    spot = new Vector3(b.x, y, b.z);
                }
                else
                {
                    XinLog.Info($"守夜：没有土地征用块，守点退回当前位置（{spot.x:0.#},{spot.z:0.#}）");
                }
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"守夜取领地位置失败，退回当前位置：{e.Message}");
        }
        try
        {
            q.SetPositionData(Quest.PositionDataTypes.Location, spot);
            q.Position = spot;
        }
        catch (Exception e2)
        {
            XinLog.Warn($"守夜写守点失败：{e2.Message}");
        }
        // 优先用原版血月机制，时长按游戏时间（夜晚 → 3 个游戏小时）
        bool vanilla = XinMiniBloodMoon.PlanVanillaBloodMoon(q);
        if (!vanilla)
        {
            XinMiniBloodMoon.Start(q, NightWatchDurationSeconds, NightWatchInterval, NightWatchPerWave, NightWatchMaxSpawned, NightWatchGroup);
        }
        XinLog.Info($"守夜已安排：守点 {spot.x:0.#},{spot.z:0.#}（机制={(vanilla ? "原版血月 · 夜晚起 3 小时" : "自刷降级")}）");
    }

    const float NightWatchDurationSeconds = 180f;
    const float NightWatchInterval = 8f;
    const int NightWatchPerWave = 4;
    const int NightWatchMaxSpawned = 40;
    const string NightWatchGroup = "ZombieBurntGroup";

    // ── v2.5.5：猎杀 / 驱赶的"目标生成"（不再绑 POI）──────────────────
    // 用户原话：「驱赶或者猎杀，如果也要去特定 POI 内的话，那其实和商人的清理任务没有任何区别」，
    // 且要求猎杀「生成一个特定的强力丧尸，然后玩家去猎杀这个丧尸」。
    // 生成走原版 EntityFactory.CreateEntity + World.SpawnEntityInWorld（REHelper.SpawnEntity，AC 128709）。
    static void SpawnContractTargets(EntityPlayerLocal player, string questId)
    {
        var world = GameManager.Instance != null ? GameManager.Instance.World : null;
        if (world == null || player == null) return;
        try
        {
            if (questId == "xin_contract_hunt_zone")
            {
                SpawnAround(world, player, "xinHuntStrong", 1, 18f, 32f);
                XinLog.Info($"猎杀目标已在附近生成：xinHuntStrong（体型更大、血量极厚）");
            }
            else if (questId.StartsWith("xin_contract_drive_", StringComparison.Ordinal))
            {
                int n = DriveCount(questId);
                SpawnAround(world, player, "zombieArlene,zombieBoe,zombieJoe,zombieMarlene,zombieSteveCrawler", n, 14f, 28f);
                XinLog.Info($"驱赶目标已在附近生成：{n} 只游荡丧尸");
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"生成委托目标失败（{questId}）：{e.Message}");
        }
    }

    static int DriveCount(string id)
    {
        if (id.EndsWith("_t2", StringComparison.Ordinal)) return 4;
        if (id.EndsWith("_t3", StringComparison.Ordinal)) return 6;
        if (id.EndsWith("_t4", StringComparison.Ordinal)) return 8;
        if (id.EndsWith("_t5", StringComparison.Ordinal)) return 10;
        if (id.EndsWith("_t6", StringComparison.Ordinal)) return 12;
        return 2;
    }

    static void SpawnAround(World world, EntityPlayerLocal player, string names, int count, float minDist, float maxDist)
    {
        if (string.IsNullOrEmpty(names) || count <= 0) return;
        string[] list = names.Split(',');
        Vector3 basePos = player.position;
        for (int i = 0; i < count; i++)
        {
            float ang = UnityEngine.Random.value * 360f;
            float dist = UnityEngine.Random.Range(minDist, maxDist);
            float x = basePos.x + Mathf.Sin(ang * Mathf.Deg2Rad) * dist;
            float z = basePos.z + Mathf.Cos(ang * Mathf.Deg2Rad) * dist;
            float y = world.GetHeightAt(x, z);
            string nm = list[UnityEngine.Random.Range(0, list.Length)].Trim();
            REHelper.SpawnEntity(world, nm, new Vector3(x, y + 1f, z));
        }
    }

    // 任务是否需要"走位"：只有这些目标会自己选点（其余如 Craft / FetchKeep / EntityKill 不提供位置）
    static bool NeedsPosition(Quest q)
    {
        if (q == null || q.Objectives == null) return false;
        for (int i = 0; i < q.Objectives.Count; i++)
        {
            var o = q.Objectives[i];
            if (o == null) continue;
            switch (o.GetType().Name)
            {
                case "ObjectiveRandomPOIGoto":
                case "ObjectiveClosestPOIGoto":
                case "ObjectiveTreasureChest":
                case "ObjectiveGoto":
                case "ObjectiveRandomGotoNPC":
                    return true;
            }
        }
        return false;
    }


    // 静默下发一套委托：AddQuest(q, false) ⇒ 入簿即接取、notify=false，不弹任何强制提示（需求 9）
    // 档位 = 玩家派系等级（4 级玩家最多拿到 4 档，5/6 档不进候选）
    public static bool DeliverContract(EntityPlayerLocal player, RandomEventsManager mgr, int day, int index)
    {
        if (player == null || player.QuestJournal == null || mgr == null) return false;
        int cap = FactionTierCap(player);
        string theme = PickTheme(mgr);
        string id = ContractQuestId(theme, cap);
        if (!Available(id))
        {
            if (s_missingContractLogged.Add(id))
                XinLog.Warn($"委托任务类 {id} 不存在（Config\\quests.xml 未生效或被裁剪），跳过下发");
            return false;
        }
        if (FindLive(player, id) != null)
        {
            XinLog.Info($"第{day}天：委托 {id} 已在任务簿中，跳过重复下发");
            return false;
        }
        try
        {
            var journal = player.QuestJournal;
            Quest q = null;
            string finalId = id;
            string finalTheme = theme;
            float finalDist = float.MaxValue;

            // v2.4.1：原版 SetupPosition 选点后**读回**结果，与「上一次委托地点」比对；
            // 距离 < 50 格视为同一处 ⇒ 换个主题重新创建任务并重选（丢弃上一个实例，绝不先 AddQuest）。
            // 这不是自研选址：不产生任何新候选点，只**否决**与原版结果重复的那一次。
            for (int attempt = 0; attempt < PositionAttempts; attempt++)
            {
                if (attempt > 0)
                {
                    finalTheme = PickThemeExcept(mgr, finalTheme);
                    finalId = ContractQuestId(finalTheme, cap);
                    if (!Available(finalId)) continue;
                    if (FindLive(player, finalId) != null) continue;
                }

                var cand = QuestClass.CreateQuest(finalId);
                if (cand == null) return false;
                cand.OwnerJournal = journal;
                cand.SetupQuestCode();

                List<Vector2> usedPOIs = new List<Vector2>(s_recentContractPOIs);
                // v2.5.3：entityIDforQuests 必须传玩家自己（原来是 -1）。
                //   GetRandomPOINearWorldPos（AC 239121-239192）在选点时会调
                //   CheckForPOILockouts(entityIDforQuests, …)（AC 263171-263205）跳过被锁的 POI：
                //   睡袋/领地判定 CheckForAnyPlayerHome 与 entityId 无关，而"其他玩家在 POI 里"那段要
                //   world.GetEntity(entityId)，传 -1 时恒为 null ⇒ 联机时可能选到别人正在用的 POI。
                //   v2.5.2 之前那批委托用 ClosestPOIGoto（走 GetClosestPOIToWorldPos，AC 239194-239270，
                //   **完全不查锁**）⇒ 会把任务点选到玩家自己的庇护所，激活旗子时被原版拦下并弹
                //   「你要探索的POI中有一个睡袋，请稍后再来」（poiLockoutBedroll，AC 256717-256718）。
                if (!cand.SetupPosition(null, player, usedPOIs, player.entityId))
                {
                    if (NeedsPosition(cand))
                    {
                        // 会走位的委托：原版确实没选到任务点 ⇒ 本日不下发（避免给玩家一个走不到的委托）
                        if (attempt == PositionAttempts - 1)
                        {
                            XinLog.Warn($"第{day}天 委托原版未选到合适地点，本日不下发（避免留下无位置任务）");
                            return false;
                        }
                        continue;
                    }
                    // v2.5.2：本身不需要任务点的委托（制作 Craft / 押运 FetchKeep 等）以前一律被判失败，
                    // 导致 repair / convoy 两类 12 条**永远不会下发**。这里按玩家当前位置兜底。
                    Vector3 here = player.position;
                    try { cand.SetPositionData(Quest.PositionDataTypes.Location, here); } catch { }
                    cand.Position = here;
                    XinLog.Info($"第{day}天 委托 {finalId} 没有走位目标，位置按玩家当前位置兜底");
                }

                Vector3 pos = Vector3.zero;
                bool hasPos;
                try { hasPos = cand.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition); }
                catch { hasPos = false; }
                if (!hasPos) pos = cand.Position;
                Vector2 cur = new Vector2(pos.x, pos.z);

                if (s_recentContractPOIs.Count > 0)
                {
                    Vector2 prev = s_recentContractPOIs[s_recentContractPOIs.Count - 1];
                    float dist = Vector2.Distance(prev, cur);
                    if (dist < SamePoiDistance)
                    {
                        XinLog.Info($"委托选址第 {attempt + 1} 次重试：上次地点 ({prev.x:0.#},{prev.y:0.#}) 本次 ({cur.x:0.#},{cur.y:0.#}) 距离 {dist:0.#} 格，重选");
                        if (attempt == PositionAttempts - 1)
                        {
                            XinLog.Warn($"第{day}天 连续 {PositionAttempts} 次都选到同一地点，本日不下发（宁可没有委托也不重复）");
                            return false;
                        }
                        continue;   // 丢弃 cand
                    }
                    finalDist = dist;
                }

                q = cand;
                break;
            }

            if (q == null)
            {
                XinLog.Warn($"第{day}天 委托未选出不重复的地点，本日不下发");
                return false;
            }

            journal.AddQuest(q, false);   // notify=false：只进任务列表，不弹「新任务」提示

            // v2.5.2 显示链（全 62 条委托共用）：
            //   ① 先清理过期委托，否则任务簿越攒越多（每天一条 → 20 天十几条），追踪栏点不动、切不了任务；
            //   ② 只在「玩家当前没有追踪任何任务」时才接管追踪焦点 —— 绝不抢玩家手动切换的任务；
            //   ③ 标记按任务真实存在的位置类型挂（见 AttachMarkers 注释），否则地图一片空白。
            //   玩家之后在任务栏切到本条委托时，原版 TrackedQuest setter（AC 263977-263999）会把 tracked 置 true
            //   并 SetMapObjectSelected(true)（AC 259922-259933），标记会自动出现，不需要我们再插手。
            SweepOldContracts(player, finalId);
            bool takeFocus = (journal.TrackedQuest == null);
            q.Tracked = takeFocus;
            if (takeFocus) journal.TrackedQuest = q;
            AttachMarkers(q);
            SpawnContractTargets(player, finalId);   // v2.5.5：猎杀/驱赶的目标在附近即时生成
            if (finalId.StartsWith("xin_contract_night_watch_", StringComparison.Ordinal))
                PrepareNightWatch(player, q);        // v2.5.6：守夜 = 领地内小型血月
            if (!takeFocus)
                XinLog.Info($"玩家当前在跟踪其它任务，委托不抢焦点（可在任务栏自行切换查看）");

            // 地点写回（保持最近 10 条、同点不重复写）
            Vector2 spot2 = new Vector2(q.Position.x, q.Position.z);
            bool samePoi = false;
            for (int k = 0; k < s_recentContractPOIs.Count; k++)
            {
                if (Vector2.Distance(s_recentContractPOIs[k], spot2) < SamePoiDistance) { samePoi = true; break; }
            }
            if (!samePoi)
            {
                s_recentContractPOIs.Add(spot2);
                if (s_recentContractPOIs.Count > RecentPoiCap) s_recentContractPOIs.RemoveAt(0);
            }
            string prevTheme2 = s_lastTheme;
            s_lastTheme = finalTheme;

            var qc = QuestClass.GetQuest(finalId);
            XinLog.Info($"第{day}天 委托已静默入簿并标注：{finalId}（{(qc != null ? qc.Name : finalId)}，档位上限 {cap}，地点 {q.Position.x:0.#},{q.Position.z:0.#}"
                + (finalDist < float.MaxValue ? $"，与上次地点距离 {finalDist:0.#} 格" : "")
                + $"，选址=原版 SetupPosition，主题 {prevTheme2 ?? "无"} -> {finalTheme}）");
            mgr.DiaryLine(string.Format("[第{0}天] 委托入簿：{1}（{2}）地点 {3},{4}", day, finalId, qc != null ? qc.Name : finalId, (int)q.Position.x, (int)q.Position.z));
            return true;
        }
        catch (Exception ex)
        {
            XinLog.Warn($"委托下发失败（{id}）：{ex.Message}");
            return false;
        }
    }

    public static void SettleAllCurrent(EntityPlayerLocal player)
    {
        if (player == null) return;
        foreach (var id in new[] { ContractHunt, ContractTravel, ContractHome, ContractHold, ContractNoDamage })
        {
            var q = FindLive(player, id);
            if (q != null) Settle(player, q, "事件结束收尾");
        }
    }
}


// ============================================================================
// v2.5.0 小型血月（固守委托用）—— 只自研「调度」一层
//
// 为什么不是新增一个 ObjectiveXinDefend 自定义目标类：
//   原版 QuestClass 解析 <objective type="X"> 时走
//   ReflectionHelpers.GetTypeWithPrefix("Objective", "X")（AC:352485 → AC:538899），
//   内部是 `Type.GetType("ObjectiveX")` —— **非限定名只在调用程序集/mscorlib/执行程序集里找**，
//   找不到 BepInEx 插件程序集里的类 ⇒ 自定义 objective 类无法被注册（会 Warning "was missing"）。
//   所以改为：原版 objective 组合（ClosestPOIGoto + RallyPoint）+ 本类调度器，
//   由旗子激活（QuestEventManager.HandleRallyMarkerActivate，AC:263565）触发，守满后 CloseQuest(Completed)。
//
// 底层能力全部借原版（都是 public）：
//   · 生成点（含地形/水面校验）World.GetMobRandomSpawnPosWithWater（AC:312643，用法 AC:108350）
//   · 挑丧尸 EntityGroups.GetRandomFromGroup（AC:277181）
//   · AI 预算门控 AIDirector.CanSpawn（AC:104812）
//   · 生成 EntityFactory.CreateEntity（AC:128709）+ World.SpawnEntityInWorld
//   · 锁定 EntityAlive.SetAttackTarget（AC:119988）
//   · 清理 World.RemoveEntity（AC:104903）
//   **不碰** AIDirector.SpawnZombie / SpawnScouts（它们依赖血月派对实例状态）
// ============================================================================
public static class XinMiniBloodMoon
{
    // v2.5.6：固守已删除，守夜 6 档都走这条链路（前缀匹配）
    public const string QuestId = "xin_contract_night_watch_";
    public static bool IsNightWatch(string id)
    {
        return id != null && id.StartsWith(QuestId, StringComparison.Ordinal);
    }

    class Session
    {
        public float EndAt;
        public float NextSpawnAt;
        public float Interval;
        public int PerWave;
        public int MaxSpawned;
        public int Spawned;
        public string Group;
        public readonly List<int> Ids = new List<int>();
    }

    static readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>();

    // v2.5.6：恢复/重开用的默认参数（与 REQuests.PrepareNightWatch 的常量保持一致）
    const float ResumeDurationSeconds = 180f;
    const float ResumeSpawnInterval = 8f;
    const int ResumePerWave = 4;
    const int ResumeMaxSpawned = 40;
    const string ResumeGroup = "ZombieBurntGroup";
    static int s_lastClassId;
    static readonly HashSet<string> s_finishedOnce = new HashSet<string>();


    // ── v2.5.8：原版血月模式，时长按"游戏时间"算（夜晚开始 → 3 个游戏小时）──
    // 用户要求：「按照游戏时间，从游戏的夜晚开始，到游戏时间的 3 个小时后就可以了」。
    // 7DTD 世界时间：1 天 = 24000 tick、1 小时 = 1000 tick；夜晚起点 = World.DuskHour（默认 22 点）。
    // 做法：下发时先"排程"（记录 start/end 的世界时间），真正 StartBloodMoon 发生在夜晚到达那一刻；
    // 到 end 世界时间再 EndBloodMoon 并结算，全程用游戏时钟，不用现实秒。
    static string s_vanillaKey;
    static long s_vanillaStartWorld;
    static long s_vanillaEndWorld;
    static bool s_vanillaStarted;
    static int s_bmDay, s_bmDayLast, s_bmDayNextOverride;
    static bool s_bmWasActive;

    const long TicksPerHour = 1000L;
    const int NightWatchGameHours = 3;

    static AIDirectorBloodMoonComponent BmComponent()
    {
        try
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w == null || w.aiDirector == null) return null;
            return w.aiDirector.GetComponent<AIDirectorBloodMoonComponent>();
        }
        catch { return null; }
    }

    /// <summary>排程：从现在起，等到夜晚（DuskHour）开始，持续 3 个游戏小时。返回 false = 原版血月不可用。</summary>
    public static bool PlanVanillaBloodMoon(Quest q)
    {
        var bm = BmComponent();
        World world = GameManager.Instance != null ? GameManager.Instance.World : null;
        if (bm == null || world == null || q == null) return false;
        try
        {
            s_bmDay = bm.bmDay;
            s_bmDayLast = bm.bmDayLast;
            s_bmDayNextOverride = bm.bmDayNextOverride;
            s_bmWasActive = bm.isBloodMoon;

            long now = (long)world.worldTime;
            int today = GameUtils.WorldTimeToDays(world.worldTime);
            int dusk = RandomEventsManager.DuskHourOf(world);
            int hourNow = GameUtils.WorldTimeToHours(world.worldTime);
            long start = (hourNow >= dusk) ? now : (long)GameUtils.DayTimeToWorldTime(today, dusk, 0);
            if (start < now) start = now;

            s_vanillaKey = q.ID;
            s_vanillaStartWorld = start;
            s_vanillaEndWorld = start + NightWatchGameHours * TicksPerHour;
            s_vanillaStarted = false;
            XinLog.Info($"守夜已排程：夜晚 {dusk} 点开始，持续 {NightWatchGameHours} 个游戏小时"
                + $"（世界时间 {start} → {s_vanillaEndWorld}，今天第 {today} 天）");
            return true;
        }
        catch (Exception e)
        {
            XinLog.Warn("守夜排程失败：" + e.Message);
            s_vanillaKey = null;
            return false;
        }
    }

    public static void EndVanillaBloodMoon(bool restore)
    {
        if (s_vanillaKey == null) return;
        string key = s_vanillaKey;
        s_vanillaKey = null;
        s_vanillaStarted = false;
        try
        {
            var bm = BmComponent();
            if (bm != null)
            {
                if (bm.isBloodMoon) bm.EndBloodMoon();
                if (restore)
                {
                    bm.bmDay = s_bmDay;
                    bm.bmDayLast = s_bmDayLast;
                    bm.bmDayNextOverride = s_bmDayNextOverride;
                    bm.isBloodMoon = s_bmWasActive;
                }
            }
            XinLog.Info($"守夜：原版血月已结束（任务 {key}）");
        }
        catch (Exception e) { XinLog.Warn("结束原版血月异常：" + e.Message); }
    }

    /// <summary>每帧由插件 Update 调用（用游戏世界时间，不用现实秒）。</summary>
    public static void TickVanilla()
    {
        if (s_vanillaKey == null) return;
        try
        {
            World world = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (world == null) { EndVanillaBloodMoon(true); return; }
            long now = (long)world.worldTime;
            EntityPlayerLocal player = world.GetPrimaryPlayer();

            Quest live = null;
            if (player != null && player.QuestJournal != null && player.QuestJournal.quests != null)
            {
                var list = player.QuestJournal.quests;
                for (int i = 0; i < list.Count; i++)
                {
                    var qq = list[i];
                    if (qq != null && qq.ID == s_vanillaKey && qq.CurrentState == Quest.QuestState.InProgress) { live = qq; break; }
                }
            }
            if (live == null) { EndVanillaBloodMoon(true); return; }   // 任务被放弃/清场 → 收血月

            if (!s_vanillaStarted)
            {
                if (now < s_vanillaStartWorld) return;                  // 还没到夜晚，继续等
                var bm = BmComponent();
                if (bm == null) { EndVanillaBloodMoon(true); return; }
                bm.bmDay = GameUtils.WorldTimeToDays(world.worldTime);
                if (!bm.isBloodMoon) bm.StartBloodMoon();
                s_vanillaStarted = true;
                XinLog.Info($"守夜：夜晚已到，原版血月启动（世界时间 {now}）");
                return;
            }

            if (now >= s_vanillaEndWorld)
            {
                EndVanillaBloodMoon(true);
                try
                {
                    live.CloseQuest(Quest.QuestState.Completed);
                    XinLog.Info($"守夜：{NightWatchGameHours} 个游戏小时已满，任务完成并发奖励（{live.ID}）");
                }
                catch (Exception e2) { XinLog.Warn("守夜完成结算失败：" + e2.Message); }
            }
        }
        catch { }
    }

    public static bool IsActive { get { return sessions.Count > 0 || s_vanillaKey != null; } }

    /// <summary>旗子被激活时调用：开始小型血月。</summary>
    public static void Start(Quest q, float duration, float interval, int perWave, int maxSpawned, string groupName)
    {
        try
        {
            if (q == null) return;
            string key = q.ID;
            if (sessions.ContainsKey(key)) Stop(key, true);
            if (duration <= 0f) duration = 180f;
            if (interval <= 0f) interval = 10f;
            if (perWave < 1) perWave = 2;
            if (maxSpawned < 1) maxSpawned = 20;
            if (string.IsNullOrEmpty(groupName)) groupName = "ZombieBurntGroup";

            var s = new Session
            {
                EndAt = Time.realtimeSinceStartup + duration,
                NextSpawnAt = Time.realtimeSinceStartup + interval,
                Interval = interval,
                PerWave = perWave,
                MaxSpawned = maxSpawned,
                Group = groupName,
                Spawned = 0
            };
            sessions[key] = s;
            XinLog.Info($"小型血月开始：任务 {key}，持续 {duration:0} 秒 / 每 {interval:0} 秒 {perWave} 只 / 上限 {maxSpawned} / 组 {groupName}");
        }
        catch (Exception e) { XinLog.Warn("小型血月启动失败：" + e.Message); }
    }

    /// <summary>旗子取消/任务结束时调用（清掉自己生成的僵尸）。</summary>
    public static void Stop(string key, bool killRemaining)
    {
        try
        {
            Session s;
            if (!sessions.TryGetValue(key, out s)) return;
            sessions.Remove(key);
            if (killRemaining && s.Ids.Count > 0)
            {
                World w = GameManager.Instance != null ? GameManager.Instance.World : null;
                if (w != null)
                {
                    for (int i = 0; i < s.Ids.Count; i++)
                    {
                        try
                        {
                            Entity e = w.GetEntity(s.Ids[i]);
                            if (e != null && !e.IsDead()) w.RemoveEntity(s.Ids[i], EnumRemoveEntityReason.Despawned);
                        }
                        catch { }
                    }
                }
                XinLog.Info($"小型血月结束：清理自己生成的 {s.Ids.Count} 只残留僵尸（任务 {key}）");
            }
        }
        catch (Exception e) { XinLog.Warn("小型血月清理失败：" + e.Message); }
    }

    public static void StopAll(bool killRemaining)
    {
        var keys = new List<string>(sessions.Keys);
        for (int i = 0; i < keys.Count; i++) Stop(keys[i], killRemaining);
    }

    /// <summary>每帧由插件 Update 驱动。</summary>
    public static void Tick()
    {
        if (sessions.Count == 0) return;
        try
        {
            World world = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (world == null) { StopAll(true); return; }
            EntityPlayerLocal player = world.GetPrimaryPlayer();
            if (player == null) { StopAll(true); return; }

            float now = Time.realtimeSinceStartup;
            List<string> finished = null;

            // v2.5.6 恢复：任务簿里有守夜任务、但没有会话（读档/重进后内存被清）→ 重新开一轮血月
            try
            {
                var list0 = player.QuestJournal != null ? player.QuestJournal.quests : null;
                if (list0 != null)
                {
                    for (int i = 0; i < list0.Count; i++)
                    {
                        var q0 = list0[i];
                        if (q0 == null || q0.CurrentState != Quest.QuestState.InProgress) continue;
                        if (!IsNightWatch(q0.ID)) continue;
                        if (sessions.ContainsKey(q0.ID)) continue;
                        Start(q0, ResumeDurationSeconds, ResumeSpawnInterval, ResumePerWave, ResumeMaxSpawned, ResumeGroup);
                        XinLog.Info($"守夜恢复：读档后重新开启小型血月（{q0.ID}）");
                    }
                }
            }
            catch { }

            foreach (var kv in sessions)
            {
                Session s = kv.Value;
                // v2.5.6：守夜任务被关闭（玩家出圈判失败 / 被清场 / 完成）→ 立刻停血月并清理自己生成的僵尸
                Quest liveQ = null;
                try
                {
                    var lq = player.QuestJournal != null ? player.QuestJournal.quests : null;
                    if (lq != null)
                        for (int i = 0; i < lq.Count; i++)
                            if (lq[i] != null && lq[i].ID == kv.Key) { liveQ = lq[i]; break; }
                }
                catch { liveQ = null; }
                if (liveQ == null || liveQ.CurrentState != Quest.QuestState.InProgress)
                {
                    if (finished == null) finished = new List<string>();
                    if (!finished.Contains(kv.Key)) finished.Add(kv.Key);
                    continue;
                }
                if (now >= s.EndAt)
                {
                    if (finished == null) finished = new List<string>();
                    finished.Add(kv.Key);
                    continue;
                }
                if (now < s.NextSpawnAt) continue;
                s.NextSpawnAt = now + s.Interval;

                if (s.Spawned >= s.MaxSpawned) continue;
                if (!AIDirector.CanSpawn(2f)) continue;   // AI 预算门控：不够就跳过这批，不硬塞

                Vector3 pos;
                if (!world.GetMobRandomSpawnPosWithWater(player.position, 20, 40, 0, false, out pos)) continue;

                for (int i = 0; i < s.PerWave && s.Spawned < s.MaxSpawned; i++)
                {
                    int et;
                    try { et = EntityGroups.GetRandomFromGroup(s.Group, ref s_lastClassId); }
                    catch { et = 0; }
                    if (et <= 0) break;
                    Entity entity = EntityFactory.CreateEntity(et, pos);
                    if (entity == null) continue;
                    EntityAlive ea = entity as EntityAlive;
                    if (ea != null)
                    {
                        try { ea.bIsChunkObserver = true; } catch { }
                    }
                    world.SpawnEntityInWorld(entity);
                    if (ea != null)
                    {
                        try { ea.SetAttackTarget(player, 600); } catch { }
                    }
                    s.Ids.Add(entity.entityId);
                    s.Spawned++;
                }
            }

            if (finished != null)
            {
                for (int i = 0; i < finished.Count; i++)
                {
                    string key = finished[i];
                    Stop(key, true);
                    Quest q = null;
                    try
                    {
                        var list = player.QuestJournal != null ? player.QuestJournal.quests : null;
                        if (list != null)
                        {
                            for (int k = 0; k < list.Count; k++)
                            {
                                if (list[k] != null && list[k].ID == key && list[k].CurrentState == Quest.QuestState.InProgress) { q = list[k]; break; }
                            }
                        }
                    }
                    catch { q = null; }
                    if (q != null && s_finishedOnce.Add(key))
                    {
                        try
                        {
                            q.CloseQuest(Quest.QuestState.Completed);
                    XinLog.Info($"小型血月守满，委托已自动完成并发放奖励：{key}");
                        }
                        catch (Exception e2) { XinLog.Warn("小型血月完成时结算失败：" + e2.Message); }
                    }
                }
            }
        }
        catch (Exception e) { XinLog.Warn("小型血月 Tick 异常：" + e.Message); }
    }
}
