// DawnEvents.cs —— 胜利黎明事件（I 模块）：V1 凯旋空投 / V2 赏金复仇者 / V3 胜利余晖 / V4 血月遗物
// 独立实现，不依赖 xinRandomEvents（其计数与冷却与本系统互不干扰）。
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CareerManager
{
    static readonly string[] DawnIds = { "V1", "V2", "V3", "V4" };

    public void TryFireDawnEvent(EntityPlayerLocal player, float mult)
    {
        try
        {
            if (Config.DawnEventChance <= 0f) return;
            if (UnityEngine.Random.value > Math.Clamp(Config.DawnEventChance, 0f, 1f))
            {
                XinLog.Info($"黎明事件：概率未通过（{Config.DawnEventChance:0.00}）");
                return;
            }

            var pool = new List<KeyValuePair<string, int>>();
            foreach (var id in DawnIds)
            {
                if (!Config.DawnEnabled.TryGetValue(id, out var en) || !en) continue;
                int w = Config.DawnWeight.TryGetValue(id, out var ww) ? ww : 1;
                if (w > 0) pool.Add(new KeyValuePair<string, int>(id, w));
            }
            if (pool.Count == 0) return;

            int total = 0;
            foreach (var kv in pool) total += kv.Value;
            int roll = UnityEngine.Random.Range(0, total);
            string picked = pool[pool.Count - 1].Key;
            int acc = 0;
            foreach (var kv in pool)
            {
                acc += kv.Value;
                if (roll < acc) { picked = kv.Key; break; }
            }

            XinLog.Info($"黎明胜利事件触发：{picked}");
            switch (picked)
            {
                case "V1": FireV1(player, mult); break;
                case "V2": FireV2(player, mult); break;
                case "V3": FireV3(player); break;
                case "V4": FireV4(player, mult); break;
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"黎明事件异常: {e.Message}");
        }
    }

    // V1 凯旋空投：庆祝补给投到背包（原版 OpenBundle 物品，右键开）
    void FireV1(EntityPlayerLocal player, float mult)
    {
        var iv = ItemClass.GetItem("xinBmDropCrate", false);
        if (iv == null || iv.IsEmpty())
        {
            XinLog.Warn($"V1 物品 xinBmDropCrate 不存在，改为直接发物资");
            IssueItems(player, Config.MilestoneItems, Math.Max(1f, mult));
            Toast(player, "血月凯旋！庆祝补给已直接放进你的背包。");
            return;
        }
        int count = Math.Max(1, Mathf.RoundToInt(mult));
        player.inventory.AddItem(new ItemStack(iv, count));
        Toast(player, $"血月凯旋！{count} 个「凯旋补给箱」已放进背包（右键打开）");
        XinLog.Info($"V1 发放凯旋补给箱 ×{count}");
    }

    // V2 赏金复仇者：激怒周围丧尸 + 预付赏金
    void FireV2(EntityPlayerLocal player, float mult)
    {
        int buffed = 0;
        var world = WorldRef();
        if (world != null)
        {
            try
            {
                var list = world.GetEntitiesInBounds(player, new Bounds(player.position, new Vector3(60f, 24f, 60f)), false);
                foreach (var ent in list)
                {
                    if (buffed >= 2) break;
                    var enemy = ent as EntityEnemy;
                    if (enemy == null || enemy.IsDead()) continue;
                    if (enemy.GetDistance(player) > 30f) continue;
                    try
                    {
                        enemy.Health = (int)(enemy.GetMaxHealth() * 2f);
                        enemy.SetAttackTarget(player, 300);
                    }
                    catch { }
                    buffed++;
                }
            }
            catch (Exception e) { XinLog.Warn($"V2 强化丧尸失败: {e.Message}"); }
        }

        long dukes = (long)Math.Round(1500 * Math.Max(1f, mult));
        string d = CreditDukes(player, dukes);
        string extra = string.IsNullOrEmpty(d) ? "" : "，" + d;
        Toast(player, buffed > 0
            ? $"血月虽过，{buffed} 只漏网狂徒仍在游荡（已被激怒）——赏金已预付{extra}"
            : $"血月余孽的悬赏已到账{extra}");
        XinLog.Info($"V2 强化 {buffed} 只丧尸，赏金 {dukes}");
    }

    // V3 胜利余晖：12 现实分钟幸运增益
    void FireV3(EntityPlayerLocal player)
    {
        try
        {
            player.Buffs.AddBuff("buffXinBmDawnGlow", player.entityId, false, false, 0f);
            Toast(player, "胜利的余晖笼罩着你：经验与收获提升，持续 12 分钟");
            XinLog.Info($"V3 胜利余晖已挂载（12 分钟）");
        }
        catch (Exception e)
        {
            XinLog.Warn($"V3 挂 buff 失败: {e.Message}（检查 Config\\buffs.xml 是否含 buffXinBmDawnGlow）");
        }
    }

    // V4 血月遗物：遗物箱进背包
    void FireV4(EntityPlayerLocal player, float mult)
    {
        var iv = ItemClass.GetItem("xinBmRelic", false);
        if (iv == null || iv.IsEmpty())
        {
            XinLog.Warn($"V4 物品 xinBmRelic 不存在，改为直接发物资");
            IssueItems(player, Config.MilestoneItems, Math.Max(1f, mult));
            Toast(player, "传说血月之夜会遗落宝物……一份遗物已落入你的背包。");
            return;
        }
        player.inventory.AddItem(new ItemStack(iv, 1));
        Toast(player, "传说血月之夜会遗落宝物……一个「血月遗物」已落入你的背包（右键打开）");
        XinLog.Info($"V4 发放血月遗物 ×1");
    }
}
