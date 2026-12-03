// XinAcidGrowth pure logic; no Unity or game assembly dependency. Author: Xinyu莘禹.
//
// ===== v1.3.0 累积语义（2026-11-03）=====
// 用户反馈：「为什么变成了持续时间而不是百分比呢？我需要随着百分比时间越长，伤害越高啊」
//   → 等级应当是**百分比累积量**：打得越久、占比越高，伤害越高；停手则随窗口到期清零。
//   → 旧 v1.2.0 的「按秒线性衰减」让伤害随时间**下降**，与诉求正好相反，已移除。
// 本次三处改动：
//   ① 等级只涨不落（累积）：删除每秒衰减，等级由累计伤害单调填充，12 秒不挨打即清零。
//   ② 目标身上显示百分比：buff 的原生 duration 归零 + display_value 指向等级 CVar
//      （引擎里 duration≠0 时 UI 优先显示倒计时，duration=0 才走 CVar 显示分支）。
//   ③ 图标沿用 UL 自带的毒图标 symbol_poison / symbol_poison_treated
//      （原来的 ui_game_symbol_acid 这个图标名在游戏里并不存在，显示为空白）。
public static class XinAcidGrowthModel
{
    // ===== 平衡参数（集中在此，便于调平）=====
    /// <summary>满级（100%）所需累计实命伤害。</summary>
    public const float DamagePerFullLevel = 600f;
    /// <summary>单发最多累积的等级百分比——杜绝"一枪打满"。</summary>
    public const float MaxIncrementPerHit = 25f;
    /// <summary>满级时的每秒持续伤害（普通）。</summary>
    public const float MaxDotNormal = 5f;
    /// <summary>满级时的每秒持续伤害（净化）。</summary>
    public const float MaxDotPurifier = 8f;
    /// <summary>满级时的移动速度削减（普通）。</summary>
    public const float MaxSlowNormal = 0.25f;
    /// <summary>满级时的移动速度削减（净化）。</summary>
    public const float MaxSlowPurifier = 0.30f;

    // Percent is a continuous 0..100 value. Low damage must not be rounded away.
    public static float AddLevel(float currentLevel, float actualDamage)
    {
        if (float.IsNaN(currentLevel) || currentLevel < 0f) currentLevel = 0f;
        if (float.IsNaN(actualDamage) || actualDamage <= 0f) actualDamage = 0f;
        float increment = actualDamage / DamagePerFullLevel * 100f;
        // 单发封顶：一枪打不满，至少 4 发。
        if (increment > MaxIncrementPerHit) increment = MaxIncrementPerHit;
        return ClampLevel(currentLevel + increment);
    }

    public static float ClampLevel(float level)
    {
        return level < 0f ? 0f : (level > 100f ? 100f : level);
    }

    public static float DotPerSecond(float level, bool purifier)
    {
        return ClampLevel(level) * (purifier ? MaxDotPurifier : MaxDotNormal) / 100f;
    }

    public static float SlowFraction(float level, bool purifier)
    {
        return ClampLevel(level) * (purifier ? MaxSlowPurifier : MaxSlowNormal) / 100f;
    }

    /// <summary>
    /// v1.3.0：等级**不再按秒衰减**。
    /// 累积语义：等级由累计伤害单调填充，打得越久占比越高 ⇒ 伤害越高；
    /// 停手则由 12 秒刷新窗口到期后统一清零（见 XinAcidGrowthLogic.Tick）。
    /// 保留本方法名是为了兼容旧调用点与单元测试，行为改为「原样返回」。
    /// </summary>
    public static float DecayLevel(float level, float dt, bool purifier)
    {
        if (float.IsNaN(level) || level < 0f) return 0f;
        return ClampLevel(level);
    }

    public static int Tick(ref float seconds, float dt)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        seconds -= dt;
        if (float.IsNaN(seconds) || seconds <= 0f)
        {
            seconds = 0f;
            return 0;
        }
        return 1;
    }
}
