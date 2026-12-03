// CareerApi.cs —— 供控制中心（2_Hub.dll）反射调用的跨 DLL 接口
// 全部返回 string[] / bool / 简单类型，避免跨程序集传递自定义类型。
using System;
using System.Collections.Generic;
using System.Text;

public static class BloodMoonCareerApi
{
    public static bool Available
    {
        get { try { return CareerManager.Instance != null; } catch { return false; } }
    }

    static CareerManager M
    {
        get { try { return CareerManager.Instance; } catch { return null; } }
    }

    // 生涯概览：每行一条
    public static string[] GetOverviewLines()
    {
        var m = M;
        if (m == null) return new[] { "血月激励系统未加载" };
        var s = m.State;
        var list = new List<string>();
        list.Add($"累计度过：{s.survivedCount} 次");
        list.Add($"当前连击：{s.streak}（成长倍率 ×{m.StreakMultiplier():0.0}）");
        list.Add($"总击杀：{(s.career != null ? s.career.totalKills : 0)}");
        list.Add($"最惨一夜：{(s.career != null ? s.career.worstNightKills : 0)} 杀");
        list.Add($"最短黎明：{(s.career != null && s.career.fastestDawnMinutes > 0 ? s.career.fastestDawnMinutes + " 游戏分钟" : "—")}");
        int next = m.Config.MilestoneEvery > 0 ? (s.survivedCount / m.Config.MilestoneEvery + 1) * m.Config.MilestoneEvery : 0;
        if (next > 0) list.Add($"距里程碑（第{next}次）：{next - s.survivedCount} 次");
        var eqIds = m.EquippedTitleIds();
        string eqText = "无";
        if (eqIds.Count > 0)
        {
            var names = new List<string>();
            foreach (var id in eqIds) names.Add(LabelOf(id));
            eqText = string.Join("、", names) + $"（{eqIds.Count} 个）";
        }
        list.Add($"佩戴称号：{eqText}");
        list.Add($"本夜专精：{(string.IsNullOrEmpty(s.pendingSpec) ? "未宣布" : CareerManager.SpecLabel(s.pendingSpec))}");

        list.Add("— 成长明细 —");
        float mult = m.StreakMultiplier();
        foreach (var d in CareerManager.Grows)
        {
            var cfg = m.Config.Growth.TryGetValue(d.Id, out var c) ? c : null;
            if (cfg == null || !cfg.Enabled) continue;
            float v = CareerManager.ComputeGrow(cfg, s.survivedCount) * mult;
            v = cfg.Per >= 0f ? Math.Min(v, cfg.Cap) : Math.Max(v, cfg.Cap);
            list.Add(m.FormatGrow(d.Id, v, cfg));
        }
        return list.ToArray();
    }

    // 称号行：id|名称|说明|已解锁(1/0)|已佩戴(1/0)|同组已有更高档解锁(1/0)
    // 第 6 段给 Hub 用：低档在"拥有更高档"时按钮显示「已佩戴更高等级」，点了仍可换成低档。
    public static string[] GetTitleRows()
    {
        var m = M;
        if (m == null) return new string[0];
        var list = new List<string>();
        foreach (var t in CareerManager.TitleDefs)
        {
            bool unlocked = m.State.titles.Contains(t.Id);
            bool equipped = m.IsTitleEquipped(t.Id);
            bool hasHigher = m.HasHigherTierEquipped(t.Id);
            list.Add($"{t.Id}|{t.Label}|{DescOf(t.Id)}|{(unlocked ? 1 : 0)}|{(equipped ? 1 : 0)}|{(hasHigher ? 1 : 0)}");
        }
        return list.ToArray();
    }

    public static bool EquipTitle(string id)
    {
        var m = M;
        if (m == null) return false;
        return m.EquipTitle(string.IsNullOrEmpty(id) ? null : id);
    }

    // 宠物行：名字（物种） 忠诚 击杀 状态
    public static string[] GetPetLines()
    {
        var m = M;
        if (m == null || m.Pets == null) return new[] { "血月激励系统未加载" };
        var list = new List<string>();
        if (!m.Config.PetsEnabled)
        {
            list.Add("宠物系统已关闭（cfg [Pet] Enabled=false）");
            return list.ToArray();
        }
        int alive = 0;
        foreach (var p in m.Pets.File.pets)
        {
            if (p.lost) continue;
            alive++;
            string state = p.standby ? "待命" : "跟随";
            list.Add($"{p.name}（{PetManager.SpeciesLabel(p.species)}） 忠诚 {p.loyalty:0}（{PetManager.TierLabel(p.loyalty)}） 击杀 {p.kills} {state}");
        }
        if (alive == 0) list.Add($"暂无宠物（上限 {m.Config.MaxPets}；手持生肉靠近狼/灰熊/山狮/郊狼按 V 喂食驯服）");
        else list.Add($"—— 共 {alive}/{m.Config.MaxPets} 只；按 B 切换待命/跟随 ——");
        return list.ToArray();
    }

    // 宠物结构化行（Hub 新宠物页签用）：每条 10 段，字段顺序已与 Hub 侧冻结，不许改。
    // entityId|name|species|tier|loyalty|kills|standby|lost|health|maxHealth
    // tier 复用 PetManager.TierLabel；loyalty 取整；standby/lost 输出 1/0；
    // 血量取自实体的 EntityAlive.Health / GetMaxHealth()（EntityAlive.cs:1860 / :3227）；
    // 实体未加载、已死亡或取不到 ⇒ health=maxHealth=-1（Hub 画"未加载"态，不许输出 0）。
    // 返回全部记录（含 lost），不按 Config.MaxPets 截断，由 UI 自己灰化。
    public static string[] GetPetRows()
    {
        try
        {
            var m = M;
            if (m == null || m.Pets == null || m.Pets.File == null || m.Pets.File.pets == null) return new string[0];
            var list = new List<string>();
            foreach (var p in m.Pets.File.pets)
            {
                if (p == null) continue;
                int hp = -1;
                int maxHp = -1;
                try
                {
                    var w = m.WorldRef();
                    var e = w != null ? w.GetEntity(p.entityId) : null;
                    var alive = e as EntityAlive;
                    if (alive != null && !alive.IsDead())
                    {
                        hp = alive.Health;
                        maxHp = alive.GetMaxHealth();
                        if (hp < 0) hp = 0;
                        if (maxHp < 0) maxHp = -1;
                    }
                }
                catch
                {
                    hp = -1;
                    maxHp = -1;
                }
                list.Add($"{p.entityId}|{p.name}|{PetManager.SpeciesLabel(p.species)}|{PetManager.TierLabel(p.loyalty)}|{(int)Math.Round(p.loyalty)}|{p.kills}|{(p.standby ? 1 : 0)}|{(p.lost ? 1 : 0)}|{hp}|{maxHp}");
            }
            return list.ToArray();
        }
        catch
        {
            return new string[0];
        }
    }

    // 待命/跟随切换（Hub 宠物页签按钮用）：找到记录就翻转 standby 并落盘，找不到或异常返回 false。
    // 只写记录、不碰实体与口哨逻辑（游戏内切换仍在 PetSystem.HandleInput）。
    public static bool ToggleStandby(int entityId)
    {
        try
        {
            var m = M;
            if (m == null || m.Pets == null || m.Pets.File == null) return false;
            var p = m.Pets.Find(entityId);
            if (p == null) return false;
            p.standby = !p.standby;
            m.Pets.Save();
            return true;
        }
        catch
        {
            return false;
        }
    }

    static string LabelOf(string id)
    {
        foreach (var t in CareerManager.TitleDefs) if (t.Id == id) return t.Label;
        return id;
    }

    // 称号描述统一放 Localization（键 xin_title_<id去t前缀>_desc），
    // 30 个称号的文案只在 Localization.txt 维护一处，代码里不再硬编码。
    static string DescOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        string key = "xin_title_" + (id.StartsWith("t_") ? id.Substring(2) : id) + "_desc";
        string v = Localization.Get(key);
        return string.IsNullOrEmpty(v) || v == key ? "" : v;
    }
}
