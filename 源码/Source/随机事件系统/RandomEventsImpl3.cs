using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

// XinRandomEvents —— 事件实现（E11 委托日：按天铺排、完成一件立刻下发下一件的连锁小任务）
// 规则要点：
//  · 目标型事件：铺到当天结束（EndTimeFor），当天到点自动收尾；
//  · 每完成一条委托 → 立即发放奖励 → 立刻下发下一条，直到当天结束；
//  · TaskMax>0 时，完成 N 条即视为「完成目标」，由调度器提前结束（解锁下一个随机事件排程）。

public class EventContractDay : IRandomEvent, IRandomEventGoal
{
    public string Id => "contract_day";

    const int KindHunt = 0, KindTravel = 1, KindHome = 2, KindHold = 3, KindNoDamage = 4;
    const string DefaultReward = "ammo9mmBulletAP:20,medicalFirstAidKit:1,foodCanBeef:2,resourceMechanicalParts:2";

    long endTime;
    int kind = KindHunt;
    int targetValue = 3;
    int tasksDone;
    int lastKind = -1;
    int maxTasks = 6;
    bool goalDone;
    bool endedToast;
    int killBaseline;
    long taskStartTime;
    Vector3 anchor;
    bool hasAnchor;
    float holdStarted = -1f;
    float holdAccum;
    int lastHealth;
    float nextCheck;
    string reward = DefaultReward;
    // 原版任务栏里的这条委托（右栏显示任务类型+任务地点，地图/小地图/罗盘出感叹号）
    Quest quest;
    // 任务间隔 / 商人任务避让 / 驻守反馈（2026-11-10）
    float taskGap = 45f;          // 上一件完成到下一件下发的最小间隔（秒）；45 为待确认占位默认值，cfg 键 TaskGapSeconds
    bool waitingIssue;
    float nextIssueAt;
    int holdMilestone;
    bool holdInRange;
    // 驻守范围半径（沿用现有设计值 50 米，未改动）
    const float HoldRadius = 50f;
    // 驻守范围圈（照抄原版藏宝图任务写法：MapObjectTreasureChest + World.ObjectOnMapAdd，见 Quest.HandleMapObject 260040-260070）
    MapObject rangeCircle;
    Vector3 rangeCirclePos;
    // 「新任务提示」（一次性、N 秒自动消失）；与 UL 跟进功能互不干扰：只读 TrackedQuest，从不改写它
    float noticeSeconds = 8f;      // cfg 键 NoticeSeconds，8 秒为待确认占位默认值
    Quest lastTracked;
    float nextSwitchCheck;
    // 远行基准（用户 2026-11-11 决策）：以下发那一刻的位置为起点，不再用全天出发点，避免玩家已在外时「下发即达成」
    Vector3 legFrom;
    bool gateNoticeSent;   // 商人任务避让提示只发一次，交掉后复位

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        var cfg = mgr.EventCfg(Id);
        reward = cfg != null ? cfg.Get("Reward", DefaultReward) : DefaultReward;
        maxTasks = cfg != null ? cfg.GetInt("TaskMax", 6) : 6;
        taskGap = cfg != null ? cfg.GetFloat("TaskGapSeconds", 45f) : 45f;
        noticeSeconds = cfg != null ? cfg.GetFloat("NoticeSeconds", 8f) : 8f;
        lastTracked = null; nextSwitchCheck = 0f;
        endTime = mgr.EndTimeFor(Id, (long)world.GetWorldTime(), 24000L);
        rec.endDayTime = endTime;
        tasksDone = 0; goalDone = false; endedToast = false; lastKind = -1; nextCheck = 0f;
        anchor = player != null ? player.position : Vector3.zero;
        hasAnchor = player != null;
        waitingIssue = false; nextIssueAt = 0f; gateNoticeSent = false;
        if (player != null && REQuests.HasTraderQuest(player))
        {
            // 商人任务在身：不立委托、不抢任务栏，等交完再发
            waitingIssue = true; nextIssueAt = 0f;
            RandomEventsManager.ToastKey(player, "xin_event_contract_paused", "你正在执行商人任务：委托暂不下发，交掉后自动继续");
            XinLog.Info($"委托日：玩家有进行中的商人任务，首条委托顺延");
        }
        else IssueNext(mgr, player);
        RandomEventsManager.ToastKey(player, "xin_event_contract_toast", "委托日开始了——完成一件后间隔 {0} 秒再下发下一件，直到今天结束", Mathf.RoundToInt(taskGap));
        mgr.DiaryLine(string.Format("[第{0}天] 委托日开始：{1}", GameUtils.WorldTimeToDays(world.GetWorldTime()), TaskText()));
        mgr.PublishEventNotice(Id, "以委托开始时的出发点为圆心：净街约一百米内、驻守五十米内、远行与归家均以此为基准（粗略区域，不给坐标）", mgr.NoticeTime(endTime));
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        long now = (long)world.GetWorldTime();
        if (now >= endTime)
        {
            var p0 = REHelper.PrimaryPlayer(world);
            if (p0 != null && !endedToast)
            {
                endedToast = true;
                RandomEventsManager.ToastKey(p0, "xin_event_contract_end", "委托日结束，今天共完成 {0} 件委托", tasksDone);
            }
            return false;
        }
        if (goalDone) return true;   // 交给 IsGoalCompleted 提前收尾
        var player = REHelper.PrimaryPlayer(world);
        if (player == null) return true;
        // 商人任务优先：玩家正在执行商人任务时不派发、不判定、不占用任务栏
        if (REQuests.HasTraderQuest(player))
        {
            // 只在进入「暂停」那一刻提示一次，不再每 30 秒重复（用户 2026-11-11：底部一直提醒很烦）
            if (!gateNoticeSent)
            {
                gateNoticeSent = true;
                RandomEventsManager.ToastKey(player, "xin_event_contract_paused", "你正在跟踪一条商人任务：委托暂停，交掉后自动继续");
            }
            return true;
        }
        gateNoticeSent = false;   // 商人任务结束 → 允许下次再提示一次
        // 任务间隔：上一件完成后隔 taskGap 秒再下发下一件
        if (waitingIssue)
        {
            if (Time.time < nextIssueAt) return true;
            waitingIssue = false;
            IssueNext(mgr, player);
            return true;
        }
        // 读档/首次 tick：把任务栏里的委托补挂回来（找不到同类的就重新立一条）
        if (quest == null || quest.CurrentState != Quest.QuestState.InProgress)
        {
            quest = REQuests.FindLive(player, REQuests.IdForKind(kind));
            if (quest == null) quest = REQuests.Show(player, REQuests.IdForKind(kind), anchor);
        }
        CheckTrackedSwitch(player);   // 玩家切换任务时，只展示「我当前在看的那条」；商人任务一律不打扰
        if (CheckProgress(mgr, player)) CompleteTask(mgr, player);
        return true;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        ClearHoldRange(mgr.WorldRef());
        REQuests.Settle(REHelper.PrimaryPlayer(mgr.WorldRef()), quest, "委托日结束收尾");
        // v2.5.4（用户规则）：委托日一结束，不论玩家做完没做完，所有 xin_contract_* 委托一律从任务总览剔除。
        int purged = REQuests.ClearAllContracts(REHelper.PrimaryPlayer(mgr.WorldRef()), "委托日结束");
        if (purged > 0)
            XinLog.Info($"委托日结束：已剔除 {purged} 条委托（不论是否完成）");
        quest = null;
        XinLog.Info($"委托日结束：共完成 {tasksDone} 件委托");
    }

    // 完成 N 条委托即视为目标达成（0/负数 = 只在当天结束时收尾）
    public bool IsGoalCompleted(RandomEventsManager mgr) => goalDone || (maxTasks > 0 && tasksDone >= maxTasks);

    bool CheckProgress(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        float wall = Time.time;
        if (wall < nextCheck) return false;
        nextCheck = wall + 0.25f;
        int hpNow = Mathf.RoundToInt(player.Stats.Health.Value);
        bool damaged = hpNow < lastHealth;
        lastHealth = hpNow;
        switch (kind)
        {
            case KindHunt:
                return player.KilledZombies - killBaseline >= targetValue;
            case KindTravel:
                return Vector3.Distance(player.position, legFrom) >= targetValue;
            case KindHome:
                return Vector3.Distance(player.position, anchor) <= 40f;
            case KindHold:
                return CheckHold(player, wall, damaged);
            case KindNoDamage:
                if (damaged) { holdStarted = -1f; holdAccum = 0f; }
                else if (holdStarted < 0f) holdStarted = wall;
                if (holdStarted >= 0f) holdAccum = wall - holdStarted;
                return holdAccum >= targetValue;
        }
        return false;
    }

    // 驻守：范围内外反馈 + 里程碑倒计时（只在状态变化/里程碑时提示，替代持续提示音）
    bool CheckHold(EntityPlayerLocal player, float wall, bool damaged)
    {
        if (damaged)
        {
            if (holdStarted >= 0f)
                RandomEventsManager.ToastKey(player, "xin_event_contract_hold_break", "受伤，驻守计时清零，重新开始（需待满 {0} 秒）", targetValue);
            holdStarted = -1f; holdAccum = 0f; holdMilestone = 0; holdInRange = false;
            return false;
        }
        bool inRange = Vector3.Distance(player.position, anchor) <= HoldRadius;
        if (inRange != holdInRange)
        {
            holdInRange = inRange;
            if (inRange)
                RandomEventsManager.ToastKey(player, "xin_event_contract_hold_in", "已进入驻守范围（{0} 米内）：待满 {1} 秒即可，离开会清零", (int)HoldRadius, targetValue);
            else
                RandomEventsManager.ToastKey(player, "xin_event_contract_hold_out", "已离开驻守范围，计时清零（回到 {0} 米内重新计时）", (int)HoldRadius);
        }
        if (!inRange) { holdStarted = -1f; holdAccum = 0f; holdMilestone = 0; return false; }
        if (holdStarted < 0f)
        {
            holdStarted = wall; holdAccum = 0f; holdMilestone = 0;
            RandomEventsManager.ToastKey(player, "xin_event_contract_hold_start", "驻守开始：在 {0} 米内待满 {1} 秒", (int)HoldRadius, targetValue);
        }
        holdAccum = wall - holdStarted;
        if (holdMilestone == 0 && holdAccum >= targetValue * 0.5f)
        {
            holdMilestone = 1;
            RandomEventsManager.ToastKey(player, "xin_event_contract_hold_half", "驻守过半，还剩 {0} 秒", Mathf.RoundToInt(targetValue - holdAccum));
        }
        if (holdMilestone <= 1 && targetValue > 15f && targetValue - holdAccum <= 10f)
        {
            holdMilestone = 2;
            RandomEventsManager.ToastKey(player, "xin_event_contract_hold_last", "最后 {0} 秒，别离开范围", Mathf.RoundToInt(Mathf.Max(0f, targetValue - holdAccum)));
        }
        return holdAccum >= targetValue;
    }

    void CompleteTask(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        string done = TaskText();
        tasksDone++;
        // 立即结算：直接 Completed + 撤标记 + 清右栏，无需任何「确认/回头交任务」
        REQuests.Settle(player, quest, "委托达成即结算（无确认）");
        quest = null;
        GrantReward(mgr, player);
        RandomEventsManager.ToastKey(player, "xin_event_contract_done", "委托完成：{0}（第 {1} 件，奖励已发放）", done, tasksDone);
        mgr.DiaryLine(string.Format("[第{0}天] 委托完成（第 {1} 件）：{2}", GameUtils.WorldTimeToDays(mgr.WorldRef().GetWorldTime()), tasksDone, done));
        if (maxTasks > 0 && tasksDone >= maxTasks)
        {
            goalDone = true;
            RandomEventsManager.ToastKey(player, "xin_event_contract_alldone", "今日委托全部完成（{0} 件）", tasksDone);
            return;
        }
        waitingIssue = true;
        nextIssueAt = Time.time + Mathf.Max(0f, taskGap);
        if (taskGap >= 5f)
            RandomEventsManager.ToastKey(player, "xin_event_contract_gap", "下一件委托 {0} 秒后下发", Mathf.RoundToInt(taskGap));
    }

    // 一次性任务提示：与截图红框同构的两段式（标题行「委托·类型｜任务地点：…」+ 目标行）
    void ShowTaskNotice(EntityPlayerLocal player, string prefix, string extra)
    {
        if (player == null || quest == null) return;
        try
        {
            var qc = QuestClass.GetQuest(quest.ID);
            string head = qc != null && !string.IsNullOrEmpty(qc.SubTitle) ? qc.SubTitle : TaskText();
            string body = string.IsNullOrEmpty(extra) ? TaskText() : extra;
            string msg = prefix + "：" + head + "\n" + "目标：" + body;
            RandomEventsManager.ToastTimed(player, msg, noticeSeconds);
        }
        catch (Exception ex) { XinLog.Warn($"任务提示异常: {ex.Message}"); }
    }

    // 切换检测：只在玩家把焦点切到「我们这条委托」时播报一次；
    // 切到商人任务时什么都不做（绝不改写 TrackedQuest，因此不会挤掉/覆盖商人任务）
    void CheckTrackedSwitch(EntityPlayerLocal player)
    {
        if (Time.time < nextSwitchCheck) return;
        nextSwitchCheck = Time.time + 0.5f;
        var journal = player != null ? player.QuestJournal : null;
        var tracked = journal != null ? journal.TrackedQuest : null;
        if (tracked == lastTracked) return;
        lastTracked = tracked;
        if (tracked == null || quest == null) return;
        if (tracked.ID == quest.ID) ShowTaskNotice(player, "已切换到当前委托", null);
    }

    // 驻守：在地图上画出与藏宝图同款的范围圆（半径 = HoldRadius）
    void EnsureHoldRange(World world)
    {
        if (world == null) return;
        if (kind != KindHold) { ClearHoldRange(world); return; }
        if (rangeCircle != null) return;
        try
        {
            Vector3 c = new Vector3(anchor.x, REHelper.GroundHeight(world, anchor.x, anchor.z), anchor.z);
            rangeCircle = new MapObjectTreasureChest(c, -1, (int)HoldRadius);
            world.ObjectOnMapAdd(rangeCircle);
            rangeCirclePos = c;
            XinLog.Info($"驻守范围已在地图标出：半径 {(int)HoldRadius} 米，圆心 ({c.x:0.#},{c.z:0.#})");
        }
        catch (Exception ex) { XinLog.Warn($"驻守范围圈创建失败: {ex.Message}"); }
    }

    void ClearHoldRange(World world)
    {
        if (rangeCircle == null) return;
        try { world?.ObjectOnMapRemove(EnumMapObjectType.TreasureChest, rangeCirclePos); } catch { }
        rangeCircle = null;
    }

    void IssueNext(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        if (player != null)
        {
            if (!hasAnchor) { anchor = player.position; hasAnchor = true; }
            killBaseline = player.KilledZombies;
            lastHealth = Mathf.RoundToInt(player.Stats.Health.Value);
        }
        holdStarted = -1f; holdAccum = 0f; holdMilestone = 0; holdInRange = false;
        legFrom = player != null ? player.position : anchor;   // 远行基准 = 下发点
        taskStartTime = player != null ? (long)mgr.WorldRef().GetWorldTime() : 0L;
        nextCheck = 0f;

        // 轮换：不与上一条同类型；「归家」要求玩家当前离出发点够远，否则换别的
        var pool = new List<int> { KindHunt, KindTravel, KindHome, KindHold, KindNoDamage };
        pool.Remove(lastKind);
        if (player != null && Vector3.Distance(player.position, anchor) < 80f) pool.Remove(KindHome);
        if (pool.Count == 0) pool.Add(KindHunt);
        kind = pool[mgr.Rng.RandomRange(0, pool.Count)];
        lastKind = kind;
        targetValue = TargetValueFor(kind);
        // 右侧任务栏：任务类型 + 任务地点 + 感叹号（参照原版商人任务的表现，但不需要接受确认）
        quest = REQuests.Show(player, REQuests.IdForKind(kind), anchor);
        if (quest == null)
            RandomEventsManager.ToastKey(player, "xin_event_contract_task", "新委托：{0}（任务类缺失，仅文字提示）", TaskText());
        EnsureHoldRange(mgr.WorldRef());
        ShowTaskNotice(player, "新委托", null);   // 一次性提示：标题 + 任务地点 + 目标行，N 秒后自动消失
        XinLog.Info($"委托日下发第 {tasksDone + 1} 条委托：{TaskText()}");
        mgr.DiaryLine(string.Format("[第{0}天] 下发委托（第 {1} 件）：{2}", player != null ? GameUtils.WorldTimeToDays(mgr.WorldRef().GetWorldTime()) : 0, tasksDone + 1, TaskText()));
    }

    int TargetValueFor(int k)
    {
        switch (k)
        {
            case KindHunt: return Mathf.Clamp(2 + tasksDone, 2, 8);
            case KindTravel: return Mathf.Clamp(150 + 40 * tasksDone, 150, 420);
            case KindHome: return 40;
            case KindHold: return 45 + 15 * tasksDone;
            case KindNoDamage: return 40 + 10 * tasksDone;
        }
        return 3;
    }

    string TaskText()
    {
        switch (kind)
        {
            case KindHunt: return string.Format("净街：击杀 {0} 只丧尸", targetValue);
            case KindTravel: return string.Format("远行：从下发点再走 {0} 米", targetValue);
            case KindHome: return "归家：回到出发点 40 米内";
            case KindHold: return string.Format("驻守：在出发点 {0} 米内待满 {1} 秒（离开或受伤清零）", (int)HoldRadius, targetValue);
            case KindNoDamage: return string.Format("不死：{0} 秒内不掉血", targetValue);
        }
        return "完成一条委托";
    }

    void GrantReward(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        if (player == null) return;
        int scale = 1 + tasksDone / 2;
        // v2.1.0：原 ItemDropServer 落地路径已移除，奖励一律直入背包（满包进 pendingRewards 暂存队列）
        var list = new List<ItemStack>();
        foreach (var part in reward.Split(','))
        {
            var kv = part.Split(':');
            string name = kv[0].Trim();
            if (name.Length == 0) continue;
            int count = kv.Length > 1 && int.TryParse(kv[1], out int c) ? c : 1;
            ItemValue iv = ItemClass.GetItem(name);
            if (iv == null || iv.IsEmpty()) continue;
            list.Add(new ItemStack(iv, Math.Max(1, count) * scale));
        }
        mgr.SettleRewards(player, Id + "#" + (tasksDone + 1), list);
    }

    public string SerializeData() => JsonConvert.SerializeObject(new
    {
        endTime, kind, targetValue, tasksDone, lastKind, maxTasks, goalDone,
        killBaseline, taskStartTime, hasAnchor, ax = anchor.x, ay = anchor.y, az = anchor.z, reward
    });

    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new
            {
                endTime = 0L, kind = 0, targetValue = 3, tasksDone = 0, lastKind = -1, maxTasks = 6,
                goalDone = false, killBaseline = 0, taskStartTime = 0L, hasAnchor = false,
                ax = 0f, ay = 0f, az = 0f, reward = DefaultReward
            });
            endTime = o.endTime; kind = o.kind; targetValue = o.targetValue; tasksDone = o.tasksDone;
            lastKind = o.lastKind; maxTasks = o.maxTasks; goalDone = o.goalDone; killBaseline = o.killBaseline;
            taskStartTime = o.taskStartTime; hasAnchor = o.hasAnchor;
            anchor = new Vector3(o.ax, o.ay, o.az);
            reward = string.IsNullOrEmpty(o.reward) ? DefaultReward : o.reward;
            holdStarted = -1f; holdAccum = 0f; nextCheck = 0f; endedToast = false;
            quest = null;   // 任务对象不入存档，读档后由 Update 首帧重新挂回右栏
            if (!hasAnchor)
            {
                var p = GameManager.Instance.World?.GetPrimaryPlayer();
                if (p != null) { anchor = p.position; hasAnchor = true; }
            }
            if (goalDone && maxTasks > 0 && tasksDone >= maxTasks) return; // 已完成的现场直接收尾
        }
        catch { }
    }
}


// ════════════════════════════════════════════════════════════════════════
//  v2.1.0 新增事件：白天池 9 个「被动增益日」+ 夜晚池第 3 个「夜行尸潮」
//  通用约定：
//   · 引擎效果全部落在 Config\buffs.xml 的 passive_effect（本类只管上下 buff 与时段）
//   · 奖励不落地：事件结束后由 EndEvent → SettleEventRewards 直入背包（满包进 pendingRewards）
//   · 时长：默认「当天结束」（EndTimeFor → 次日 00:00）；只有限时事件才进 EventDurationTicks
// ════════════════════════════════════════════════════════════════════════

// 被动增益日基类：上 buff（续期）/ 到期收尾 / 统一播报口径（只报事件名 + 时段，不报时刻）
public abstract class EventPassiveDayBase : IRandomEvent
{
    public abstract string Id { get; }
    protected abstract string BuffName { get; }
    protected long endTime;
    protected bool buffGiven;
    protected float nextEnsure;

    public virtual void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        long now = world != null ? (long)world.GetWorldTime() : 0L;
        endTime = mgr.EndTimeFor(Id, now, 24000L);
        rec.endDayTime = endTime;
        EnsureBuff(mgr, player);
        if (player != null)
            RandomEventsManager.Toast(player, "今日事件：" + mgr.EventDisplayName(Id) + RandomEventsManager.PeriodTag(Id));
        mgr.PublishEventNotice(Id, "全地图生效（无需前往）", mgr.NoticeTime(endTime));
    }

    protected void EnsureBuff(RandomEventsManager mgr, EntityPlayerLocal player)
    {
        if (player == null) return;
        var world = mgr.WorldRef();
        long now = world != null ? (long)world.GetWorldTime() : 0L;
        float real = RandomEventsManager.WorldTicksToRealSeconds(Math.Max(1L, endTime - now));
        player.Buffs.AddBuff(BuffName, player.entityId, true, false, Math.Max(1f, real));
        buffGiven = true;
    }

    public virtual bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        if (world == null) return false;
        if ((long)world.GetWorldTime() >= endTime) return false;
        // 死亡/读档可能丢 buff：每 2 秒补挂一次（replace 型 buff，重复添加只续期）
        if (Time.realtimeSinceStartup >= nextEnsure)
        {
            nextEnsure = Time.realtimeSinceStartup + 2f;
            var p = REHelper.PrimaryPlayer(world);
            if (p != null && !p.Buffs.HasBuff(BuffName)) EnsureBuff(mgr, p);
        }
        return true;
    }

    public virtual void Terminate(RandomEventsManager mgr)
    {
        var p = REHelper.PrimaryPlayer(mgr.WorldRef());
        if (p != null && p.Buffs.HasBuff(BuffName)) p.Buffs.RemoveBuff(BuffName);
        buffGiven = false;
    }

    public virtual string SerializeData() => JsonConvert.SerializeObject(new { endTime, buffGiven });

    public virtual void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, buffGiven = false });
            endTime = o.endTime; buffGiven = o.buffGiven;
        }
        catch { }
    }
}

// ────────────────────────────────────────────────────────────────────────
// [harvest_day] 收获日 | 池: Day | Weight: 100
// 引擎效果: HarvestCount perc_add 0.30 → 实际 全局方块收获 +30%
// cfg 键: [harvest_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-10:00
// 说明: 只监听方块破坏（作物/矿石/树木都是方块）；动物尸体是 lootcontainer，走 loot_day 的 LootQuantity
// ────────────────────────────────────────────────────────────────────────
public class EventHarvestDay : EventPassiveDayBase
{
    public override string Id => "harvest_day";
    protected override string BuffName => "buffXinEventHarvestDay";
}

// ────────────────────────────────────────────────────────────────────────
// [loot_day] 收货日 | 池: Day | Weight: 100
// 引擎效果: LootQuantity perc_add 0.30 + ScavengingItemCount base_add 1 → 实际 容器产出 +30%、每容器多 1 件
// cfg 键: [loot_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-10:00
// 说明: 收货类只挂 Loot*，绝不挂 HarvestCount（与收获类零交叉）
// ────────────────────────────────────────────────────────────────────────
public class EventLootDay : EventPassiveDayBase
{
    public override string Id => "loot_day";
    protected override string BuffName => "buffXinEventLootDay";
}

// ────────────────────────────────────────────────────────────────────────
// [ore_day] 开采日 | 池: Day | Weight: 100
// 引擎效果: HarvestCount perc_add 0.40 → 实际 全局方块收获 +40%
// cfg 键: [ore_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-10:00
// 说明: 已合并原「伐木日」—— HarvestCount 无法区分矿石与树木，文案如实写「全局方块收获」
// ────────────────────────────────────────────────────────────────────────
public class EventOreDay : EventPassiveDayBase
{
    public override string Id => "ore_day";
    protected override string BuffName => "buffXinEventOreDay";
}

// ────────────────────────────────────────────────────────────────────────
// [scavenger_day] 拾荒日 | 池: Day | Weight: 100
// 引擎效果: LootDropProb perc_add 0.20 → 实际 搜刮掉落概率 +20%
// cfg 键: [scavenger_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-10:00
// ────────────────────────────────────────────────────────────────────────
public class EventScavengerDay : EventPassiveDayBase
{
    public override string Id => "scavenger_day";
    protected override string BuffName => "buffXinEventScavengerDay";
}

// ────────────────────────────────────────────────────────────────────────
// [barter_day] 行商日 | 池: Day | Weight: 100
// 引擎效果: BarteringBuying base_add -0.10 + BarteringSelling base_add +0.10 → 实际 买价 -10%、卖价 +10%
// cfg 键: [barter_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 08:00-12:00
// ────────────────────────────────────────────────────────────────────────
public class EventBarterDay : EventPassiveDayBase
{
    public override string Id => "barter_day";
    protected override string BuffName => "buffXinEventBarterDay";
}

// ────────────────────────────────────────────────────────────────────────
// [exp_day] 历练日 | 池: Day | Weight: 100
// 引擎效果: PlayerExpGain perc_add 0.50 → 实际 经验获取 +50%
// cfg 键: [exp_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-12:00
// ────────────────────────────────────────────────────────────────────────
public class EventExpDay : EventPassiveDayBase
{
    public override string Id => "exp_day";
    protected override string BuffName => "buffXinEventExpDay";
}

// ────────────────────────────────────────────────────────────────────────
// [stamina_day] 疾行日 | 池: Day | Weight: 100
// 引擎效果: StaminaMax perc_add 0.30 + StaminaGain perc_add 0.30 → 实际 体力上限 +30%、体力回复 +30%
// cfg 键: [stamina_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-12:00
// ────────────────────────────────────────────────────────────────────────
public class EventStaminaDay : EventPassiveDayBase
{
    public override string Id => "stamina_day";
    protected override string BuffName => "buffXinEventStaminaDay";
}

// ────────────────────────────────────────────────────────────────────────
// [blood_hunt] 血嗅日 | 池: Day | Weight: 100
// 引擎效果: Tracking perc_add 0.50 + TrackDistance perc_add 0.50 → 实际 追踪能力 +50%、追踪距离 +50%
// cfg 键: [blood_hunt] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-12:00
// 说明: 原方案写 EnemySearchDuration，反编译核实 PassiveEffects 枚举（AC:190974-191060）里没有该成员，
//       故改用真实存在的 Tracking / TrackDistance（语义同为「更易嗅到目标」）
// ────────────────────────────────────────────────────────────────────────
public class EventBloodHunt : EventPassiveDayBase
{
    public override string Id => "blood_hunt";
    protected override string BuffName => "buffXinEventBloodHunt";
}

// ────────────────────────────────────────────────────────────────────────
// [stealth_day] 隐匿日 | 池: Day | Weight: 100
// 引擎效果: NoiseMultiplier perc_add -0.40 + LightMultiplier perc_add -0.30 → 实际 噪音 -40%、光照暴露 -30%
// cfg 键: [stealth_day] Enabled/Weight/Reward | 时长: 当天结束（次日 00:00）| 时段窗口: 06:00-12:00
// 说明: 原方案写 EnemySearchDuration 下调（该成员不存在），改用噪音/光照两条真实被动
// ────────────────────────────────────────────────────────────────────────
public class EventStealthDay : EventPassiveDayBase
{
    public override string Id => "stealth_day";
    protected override string BuffName => "buffXinEventStealthDay";
}

// ────────────────────────────────────────────────────────────────────────
// [night_pack] 夜行尸潮 | 池: Night | Weight: 100
// 引擎效果: 原生 AI 刷怪（无 passive_effect）→ 实际 夜间刷怪量约 ×2（每 45 现实秒 2 只，上限 24 只）
// cfg 键: [night_pack] Enabled/Weight/Reward | 时长: 入夜 → 次日 04:00（限时，进 TimedEvents）| 时段窗口: 22:00-04:00
// ────────────────────────────────────────────────────────────────────────
public class EventNightPack : IRandomEvent, IRandomEventCleanupStatus
{
    public string Id => "night_pack";
    const int MaxSpawn = 24;
    long endTime;
    int spawned;
    float nextBurst;
    readonly List<REHelper.TrackedEntity> tracked = new List<REHelper.TrackedEntity>();

    public void Start(RandomEventsManager mgr, EntityPlayerLocal player, ActiveEventData rec)
    {
        var world = mgr.WorldRef();
        long now = (long)world.GetWorldTime();
        int day = GameUtils.WorldTimeToDays((ulong)now);
        // 结束点 = 次日天亮（读引擎 DawnHour，跟随游戏「日照时长」设置），不再写死 04:00
        endTime = (long)GameUtils.DayTimeToWorldTime(day + 1, RandomEventsManager.DawnHourOf(world), 0);
        if (endTime <= now) endTime = now + 12000L;
        rec.endDayTime = endTime;
        nextBurst = Time.realtimeSinceStartup + 30f;
        if (player != null)
            RandomEventsManager.Toast(player, "今日事件：" + mgr.EventDisplayName(Id) + RandomEventsManager.PeriodTag(Id));
        mgr.PublishEventNotice(Id, "玩家周围 25-40 米（无需前往）", "至次日天亮（读游戏天亮时刻）");
    }

    public bool Update(RandomEventsManager mgr)
    {
        var world = mgr.WorldRef();
        if (world == null) return false;
        if ((long)world.GetWorldTime() >= endTime) return false;
        var player = REHelper.PrimaryPlayer(world);
        if (player == null || spawned >= MaxSpawn) return true;
        if (Time.realtimeSinceStartup < nextBurst) return true;
        nextBurst = Time.realtimeSinceStartup + 45f;
        if (world.IsDaytime()) return true;   // 白天不刷（夜行尸潮只在夜间生效）
        for (int i = 0; i < 2 && spawned < MaxSpawn; i++)
        {
            if (!REHelper.FindPosAround(world, player, 25f, 40f, true, out Vector3 pos)) continue;
            Entity e = REHelper.SpawnEntity(world, REHelper.Horde[mgr.Rng.RandomRange(0, REHelper.Horde.Length)], pos);
            if (e == null) continue;
            spawned++;
            tracked.Add(new REHelper.TrackedEntity(e));
        }
        if (spawned > 0)
            XinLog.Info($"夜行尸潮：已生成 {spawned}/{MaxSpawn} 只");
        return true;
    }

    public void Terminate(RandomEventsManager mgr)
    {
        REHelper.RemoveTrackedEntities(mgr.WorldRef(), tracked);
        tracked.Clear();
    }

    public bool IsCleanupComplete(RandomEventsManager mgr) => true;

    public string SerializeData() => JsonConvert.SerializeObject(new { endTime, spawned });

    public void DeserializeData(string json)
    {
        try
        {
            var o = JsonConvert.DeserializeAnonymousType(json, new { endTime = 0L, spawned = 0 });
            endTime = o.endTime; spawned = o.spawned;
        }
        catch { }
    }
}
