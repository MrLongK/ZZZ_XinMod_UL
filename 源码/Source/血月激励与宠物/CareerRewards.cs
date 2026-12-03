// CareerRewards.cs —— 黎明 12 步流水线 / 奖励 / 弹药返利 / 盲盒 / 挑战模式
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public partial class CareerManager
{
    static readonly string[] TierNames = { "", "铜", "银", "金" };

    // ================= 黎明流水线（顺序固定，见规格第一节） =================
    public void RunDawnPipeline(int day, EntityPlayerLocal player, bool passed, bool died, long ticks, long need, int dayMinutes)
    {
        float rewardMult = Config.ChallengeMode ? Math.Max(1f, Config.ChallengeRewardMult) : 1f;
        int kills = State.pendingKills;
        string spec = State.pendingSpec;
        int specKills = State.pendingSpecKills, foreign = State.pendingForeignKills;
        int ammo = State.pendingAmmo;

        // 2) streak / 生涯次数
        if (passed)
        {
            State.survivedCount++;
            State.streak++;
            State.career.totalBloodMoons++;
            if (kills > State.career.worstNightKills) State.career.worstNightKills = kills;
            if (dayMinutes > 0 && (State.career.fastestDawnMinutes <= 0 || dayMinutes < State.career.fastestDawnMinutes))
                State.career.fastestDawnMinutes = dayMinutes;
        }
        else
        {
            State.streak = 0;
        }
        State.lastDawnDay = day;

        int n = State.survivedCount;

        // 3) 属性成长
        ApplyGrows(player);
        // 4) 称号
        ApplyTitles(player);

        // 铁壁黎明：当晚受伤 < 100 且通过（称号判定在下一 tick 的 ApplyTitles 里生效）
        if (passed && State.pendingDamage < 100) NoteLowDamagePass();

        if (!passed)
        {
            string why = died ? "血月中死亡" : $"参与时长不足（{TicksToMinutes(ticks)}/{TicksToMinutes(need)} 游戏分钟）";
            string failMsg = $"本次血月未通过（{why}）：无成长、无奖励，累计次数保持 {n}";
            Toast(player, failMsg);
            XinLog.Info($"第{day}天黎明：未通过（{why}，在场 {TicksToMinutes(ticks)} 游戏分钟，击杀 {kills}），累计保持 {n}");
            SaveState();
            return;
        }

        var sb = new StringBuilder();
        sb.Append($"血月考验通过（第{n}次，连击 {State.streak}）");

        // 成长明细（属性项）
        var growth = new List<string>();
        float mult = StreakMultiplier();
        foreach (var d in Grows)
        {
            var cfg = Config.Growth.TryGetValue(d.Id, out var c) ? c : null;
            if (cfg == null || !cfg.Enabled) continue;
            float v = ComputeGrow(cfg, n) * mult;
            v = cfg.Per >= 0f ? Math.Min(v, cfg.Cap) : Math.Max(v, cfg.Cap);
            if (v == 0f) continue;
            growth.Add(FormatGrow(d.Id, v, cfg));
        }
        if (growth.Count > 0) sb.Append("｜成长：" + string.Join("、", growth));
        if (mult > 1f) sb.Append($"｜连胜倍率 ×{mult:0.0}");

        // 5) 基础奖励 + 递增 + 里程碑
        float grow = 1f + Math.Max(0f, Config.GrowthPerCount) * n;
        grow *= rewardMult;
        int got = IssueItems(player, Config.BaseItems, grow);
        if (got > 0) sb.Append($"｜物资 ×{grow:0.0}（{got} 件）");

        long dukes = (long)Math.Round(Config.BaseDukes * grow);
        string dukesText = CreditDukes(player, dukes);
        if (!string.IsNullOrEmpty(dukesText)) sb.Append("｜" + dukesText);

        if (Config.MilestoneEvery > 0 && n % Config.MilestoneEvery == 0)
        {
            int mGot = IssueItems(player, Config.MilestoneItems, Math.Max(1f, rewardMult));
            string mDukes = CreditDukes(player, (long)Math.Round(Config.MilestoneDukes * rewardMult));
            sb.Append($"｜里程碑（每{Config.MilestoneEvery}次）：额外 {mGot} 件");
            if (!string.IsNullOrEmpty(mDukes)) sb.Append(" + " + mDukes);
        }
        if (Config.MilestoneEvery > 0)
        {
            int next = (n / Config.MilestoneEvery + 1) * Config.MilestoneEvery;
            sb.Append($"｜距里程碑（第{next}次）还差 {next - n} 次");
        }

        // 6) 击杀表现
        string killText = SettleKillTier(player, kills, rewardMult);
        if (!string.IsNullOrEmpty(killText)) sb.Append("｜" + killText);

        // 7) 弹药返利
        string ammoText = SettleAmmoRefund(player, ammo);
        if (!string.IsNullOrEmpty(ammoText)) sb.Append("｜" + ammoText);

        // 8) 盲盒
        string boxText = TryMysteryBox(player, n);
        if (!string.IsNullOrEmpty(boxText)) sb.Append("｜" + boxText);

        // 9) 专精
        string specText = SettleSpecialization(player, spec, specKills, foreign);
        if (!string.IsNullOrEmpty(specText)) sb.Append("｜" + specText);

        // 10) 忠犬赠送
        string petText = CheckLoyalDogGift(player);
        if (!string.IsNullOrEmpty(petText)) sb.Append("｜" + petText);

        // 12) 汇总（先弹主结算，避免被长文本截断）
        string msg = sb.ToString();
        Toast(player, msg);
        XinLog.Info($"第{day}天黎明：度过第 {n} 次（连击 {State.streak}，在场 {TicksToMinutes(ticks)} 游戏分钟，击杀 {kills}，弹药 {ammo}）");
        XinLog.Info($"结算明细 -> {msg}");

        // 11) 胜利事件（要最后做：它的 toast 单独一条，别被汇总淹没）
        try { TryFireDawnEvent(player, rewardMult); }
        catch (Exception e) { XinLog.Warn($"胜利事件异常: {e.Message}"); }

        if (!FirstAppliedLogged)
        {
            FirstAppliedLogged = true;
            XinLog.Info($"已生效：首次血月结算完成，成长/称号/专精条目已挂到状态栏");
        }

        SaveState();
    }

    // ================= 奖励发放 =================

    public string FormatGrow(string id, float v, GrowCfg cfg)
    {
        switch (id)
        {
            case "fooddrain":
            case "waterdrain":
            case "falldamage":
                return $"{GrowLabel(id)} {v:0}%（上限 {cfg.Cap:0}%）";
            case "regen":
                return $"{GrowLabel(id)} +{v:0.00}/秒（上限 {cfg.Cap:0.00}）";
            default:
                return $"{GrowLabel(id)} +{v:0}（上限 +{cfg.Cap:0}）";
        }
    }

    public static string GrowLabel(string id)
    {
        switch (id)
        {
            case "health": return "最大生命";
            case "stamina": return "最大耐力";
            case "fooddrain": return "饱食消耗";
            case "waterdrain": return "饮水消耗";
            case "falldamage": return "坠落伤害";
            case "regen": return "生命恢复";
            case "carry": return "负重";
            default: return id;
        }
    }

    public int IssueItems(EntityPlayerLocal player, string spec, float mult)
    {
        if (player == null || string.IsNullOrEmpty(spec)) return 0;
        int given = 0;
        foreach (var raw in spec.Split(','))
        {
            var part = raw.Trim();
            if (part.Length == 0) continue;
            string name = part;
            int count = 1;
            int idx = part.LastIndexOf(':');
            if (idx > 0)
            {
                name = part.Substring(0, idx).Trim();
                int.TryParse(part.Substring(idx + 1).Trim(), out count);
            }
            if (count <= 0) continue;
            int want = Mathf.Max(1, Mathf.CeilToInt(count * Mathf.Max(1f, mult)));
            try
            {
                var iv = ItemClass.GetItem(name, false);
                if (iv == null || iv.IsEmpty())
                {
                    XinLog.Warn($"未知物品名: {name}（跳过）");
                    continue;
                }
                player.inventory.AddItem(new ItemStack(iv, want));
                given += want;
            }
            catch (Exception e)
            {
                XinLog.Warn($"发放 {name}×{want} 失败: {e.Message}");
            }
        }
        return given;
    }

    public string CreditDukes(EntityPlayerLocal player, long amount)
    {
        if (amount <= 0) return null;
        long newBalance = BankCredit(amount);
        if (newBalance >= 0)
        {
            if (!FirstBankLogged)
            {
                FirstBankLogged = true;
                XinLog.Info($"银行通道已生效：公爵币直接入账（BankApi.Credit）");
            }
            return $"公爵币 {amount} 入银行（余额 {newBalance}）";
        }
        try
        {
            var iv = ItemClass.GetItem("casinoCoin", false);
            if (iv != null && !iv.IsEmpty())
            {
                player.inventory.AddItem(new ItemStack(iv, (int)Math.Min(int.MaxValue, amount)));
                return $"公爵币 {amount} 已发为现金（银行未启用）";
            }
        }
        catch (Exception e)
        {
            XinLog.Warn($"公爵币发放失败: {e.Message}");
        }
        return null;
    }

    public static long BankCredit(long amount)
    {
        try
        {
            var t = FindType("BankApi");
            if (t == null) return -1;
            var m = t.GetMethod("Credit", new[] { typeof(long) });
            if (m == null) return -1;
            object r = m.Invoke(null, new object[] { amount });
            return r is long l ? l : -1;
        }
        catch (Exception e)
        {
            XinLog.Warn($"BankApi.Credit 调用失败: {e.Message}");
            return -1;
        }
    }

    string SettleKillTier(EntityPlayerLocal player, int kills, float mult)
    {
        int tier = 0;
        string items = null;
        long dukes = 0;
        if (kills >= Config.KillTier3) { tier = 3; items = Config.KillTier3Items; dukes = Config.KillTier3Dukes; }
        else if (kills >= Config.KillTier2) { tier = 2; items = Config.KillTier2Items; dukes = Config.KillTier2Dukes; }
        else if (kills >= Config.KillTier1) { tier = 1; items = Config.KillTier1Items; dukes = Config.KillTier1Dukes; }

        if (tier == 0) return kills > 0 ? $"当晚击杀 {kills}（未达 {Config.KillTier1} 表现档）" : null;

        int got = IssueItems(player, items, mult);
        string d = dukes > 0 ? CreditDukes(player, (long)Math.Round(dukes * mult)) : "";
        string text = $"表现奖励·{TierNames[tier]}（当晚击杀 {kills}）：{got} 件";
        if (!string.IsNullOrEmpty(d)) text += " + " + d;
        return text;
    }

    // ================= 弹药返利（D 模块） =================

    string SettleAmmoRefund(EntityPlayerLocal player, int ammo)
    {
        if (!Config.AmmoRefundEnabled || ammo <= 0) return null;
        int refund = Mathf.FloorToInt(ammo * Math.Clamp(Config.AmmoRefundRatio, 0f, 1f));
        refund = Math.Min(refund, Math.Max(0, Config.AmmoRefundCap));
        if (refund <= 0) return $"当晚射击 {ammo} 发（返利不足 1 件，忽略）";

        // 折材料：每 5 发 1 火药、每 5 发 1 弹壳、每 10 发 1 弹头
        int powder = refund / 5;
        int casing = refund / 5;
        int tip = refund / 10;
        var sb = new StringBuilder();
        sb.Append($"弹药返利（射击 {ammo} 发 → 返 {refund} 发等值）：");
        var parts = new List<string>();
        if (powder > 0) parts.Add($"火药 ×{powder}");
        if (casing > 0) parts.Add($"弹壳 ×{casing}");
        if (tip > 0) parts.Add($"弹头 ×{tip}");
        if (parts.Count == 0) return null;

        var spec = new StringBuilder();
        if (powder > 0) spec.Append($"resourceGunPowder:{powder},");
        if (casing > 0) spec.Append($"resourceBulletCasing:{casing},");
        if (tip > 0) spec.Append($"resourceBulletTip:{tip},");
        IssueItems(player, spec.ToString(), 1f);
        sb.Append(string.Join(" + ", parts));
        return sb.ToString();
    }

    // ================= 盲盒（E 模块） =================

    static readonly string[] BoxIds = { "xinBmBoxBronze", "xinBmBoxSilver", "xinBmBoxGold" };

    string TryMysteryBox(EntityPlayerLocal player, int n)
    {
        if (!Config.MysteryBoxEnabled) return null;
        if (UnityEngine.Random.value > Math.Clamp(Config.MysteryBoxChance, 0f, 1f)) return null;

        float r = UnityEngine.Random.value;
        int idx = r < 0.70f ? 0 : (r < 0.95f ? 1 : 2);

        var iv = ItemClass.GetItem(BoxIds[idx], false);
        if (iv == null || iv.IsEmpty())
        {
            XinLog.Warn($"盲盒物品 {BoxIds[idx]} 不存在，跳过（检查 Config\\items.xml）");
            return null;
        }
        try
        {
            player.inventory.AddItem(new ItemStack(iv, 1));
            NoteBoxOpened();   // 供「收藏家」类称号统计（当前 30 称号未用到，预留）
            return $"血月盲盒·{TierNames[idx + 1]} ×1（已放进背包，右键打开）";
        }
        catch (Exception e)
        {
            XinLog.Warn($"盲盒发放失败: {e.Message}");
            return null;
        }
    }

    // ================= 专精结算（F 模块） =================

    string SettleSpecialization(EntityPlayerLocal player, string spec, int specKills, int foreign)
    {
        if (!Config.SpecEnabled) return null;
        if (string.IsNullOrEmpty(spec))
            return $"本夜未宣布专精（可用 Hub 或按键宣布，达标 {Config.SpecKillReq} 杀可得永久强化）";

        string label = SpecLabel(spec);
        if (foreign >= Config.SpecViolationKills)
            return $"专精·{label} 作废（违规击杀 {foreign} 次 ≥ {Config.SpecViolationKills}）";

        if (specKills < Config.SpecKillReq)
            return $"专精·{label} 未达标（{specKills}/{Config.SpecKillReq} 杀，违规 {foreign}）";

        if (!State.specs.TryGetValue(spec, out var data))
        {
            data = new SpecData();
            State.specs[spec] = data;
        }
        data.level++;
        float bonus = SpecBonus(spec);
        ApplySpecBuffs(player);
        XinLog.Info($"专精升级：{label} Lv.{data.level}，累计强化 {bonus:0.0}%（上限 {Config.SpecBuffCap:0}%）");
        return $"专精·{label} 达标（{specKills} 杀）→ Lv.{data.level}，累计 +{bonus:0.0}%";
    }

    // ================= 忠犬赠送（M5 合并） =================

    string CheckLoyalDogGift(EntityPlayerLocal player)
    {
        if (!Config.PetsEnabled) return null;
        if (State.streak < 5) return null;
        if (Pets.Count >= Config.MaxPets) return null;

        var pet = Pets.GiftPet("animalWolf", "血月忠犬");
        if (pet == null) return null;
        XinLog.Info($"连击 {State.streak} 次，赠送忠犬（忠诚度 80）");
        return "连击达标：血月忠犬加入队伍（忠诚 80）";
    }
}
