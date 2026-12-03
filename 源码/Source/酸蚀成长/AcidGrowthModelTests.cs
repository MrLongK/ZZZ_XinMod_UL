using System;

// Pure model regression tests. No game process or Unity runtime required.
// ===== v1.3.0（2026-11-03 累积语义）=====
//  满级需 600 实命伤害；单发最多累积 25%（杜绝一枪打满）；
//  DOT 上限 普通 5 / 净化 8；减速上限 普通 25% / 净化 30%；
//  等级**只涨不落**：打得越久占比越高 ⇒ 伤害越高；停手 12 秒后清零。
public static class AcidGrowthModelTests
{
    private static int passed;
    private static void Near(float actual, float expected, string name)
    {
        if (Math.Abs(actual - expected) > 0.0001f)
            throw new Exception(name + ": expected " + expected + " got " + actual);
        passed++;
    }
    private static void Equal(int actual, int expected, string name)
    {
        if (actual != expected) throw new Exception(name + ": expected " + expected + " got " + actual);
        passed++;
    }
    private static float LevelAfterHits(float damage, int count)
    {
        float level = 0f;
        for (int i = 0; i < count; i++) level = XinAcidGrowthModel.AddLevel(level, damage);
        return level;
    }
    public static int Main()
    {
        // ---- 累积：按 600 满值换算 ----
        Near(XinAcidGrowthModel.AddLevel(0f, 25f), 4.166667f, "one hit grows proportionally");
        Near(XinAcidGrowthModel.AddLevel(0f, 62.5f), 10.416667f, "normal gun proportional");
        Near(XinAcidGrowthModel.AddLevel(20f, 62.5f), 30.416667f, "accumulate");
        Near(XinAcidGrowthModel.AddLevel(90f, 62.5f), 100f, "clamp at full");
        Near(XinAcidGrowthModel.AddLevel(100f, 9999f), 100f, "no stacking beyond full");
        Near(XinAcidGrowthModel.AddLevel(-2f, 25f), 4.166667f, "negative level recovers");
        Near(XinAcidGrowthModel.AddLevel(float.NaN, 25f), 4.166667f, "invalid level recovers");
        Near(XinAcidGrowthModel.AddLevel(0f, 0f), 0f, "zero hit does not grow");
        Near(XinAcidGrowthModel.AddLevel(0f, -100f), 0f, "negative hit does not grow");
        Near(XinAcidGrowthModel.AddLevel(0f, float.NaN), 0f, "invalid hit does not grow");
        Near(XinAcidGrowthModel.AddLevel(0f, 1f), 0.166667f, "fractional damage retained");
        Near(XinAcidGrowthModel.ClampLevel(-1), 0f, "lower clamp");
        Near(XinAcidGrowthModel.ClampLevel(110), 100f, "upper clamp");

        // ---- 单发封顶 25%：任何伤害都不可能一枪打满 ----
        Near(XinAcidGrowthModel.AddLevel(0f, 149f), 24.833333f, "under cap is proportional");
        Near(XinAcidGrowthModel.AddLevel(0f, 150f), 25f, "exactly cap");
        Near(XinAcidGrowthModel.AddLevel(0f, 300f), 25f, "desert eagle shot capped at 25");
        Near(XinAcidGrowthModel.AddLevel(0f, 600f), 25f, "huge hit still capped at 25");
        Near(XinAcidGrowthModel.AddLevel(0f, 9999f), 25f, "extreme hit still capped at 25");
        Near(LevelAfterHits(300f, 4), 100f, "desert eagle needs four shots");
        Near(LevelAfterHits(600f, 4), 100f, "overkill gun still needs four shots");

        // ---- 满级需要多少次 ----
        Near(LevelAfterHits(62.5f, 8), 83.333333f, "normal gun eight shots");
        Near(LevelAfterHits(62.5f, 10), 100f, "normal gun ten shots full");
        Near(LevelAfterHits(150f, 2), 50f, "mid gun two shots half");
        Near(LevelAfterHits(37.5f, 8), 50f, "pellet load eight half");
        Near(LevelAfterHits(37.5f, 16), 100f, "pellet load sixteen full");

        // ---- DOT / 减速上限（v1.2.0 下调）----
        Near(XinAcidGrowthModel.DotPerSecond(0, false), 0f, "zero DoT");
        Near(XinAcidGrowthModel.DotPerSecond(50, false), 2.5f, "normal half DoT");
        Near(XinAcidGrowthModel.DotPerSecond(100, false), 5f, "normal full DoT");
        Near(XinAcidGrowthModel.SlowFraction(50, false), 0.125f, "normal half slow");
        Near(XinAcidGrowthModel.SlowFraction(100, false), 0.25f, "normal full slow");
        Near(XinAcidGrowthModel.DotPerSecond(100, true), 8f, "purifier full DoT");
        Near(XinAcidGrowthModel.SlowFraction(100, true), 0.30f, "purifier full slow");
        Near(XinAcidGrowthModel.SlowFraction(50, true), 0.15f, "purifier half slow");

        // ---- 累积语义（v1.3.0）：等级只涨不落 ----
        // 用户诉求：「随着百分比时间越长，伤害越高」⇒ 不再按秒衰减。
        Near(XinAcidGrowthModel.DecayLevel(100f, 1f, false), 100f, "level does not fall over time (normal)");
        Near(XinAcidGrowthModel.DecayLevel(100f, 1f, true), 100f, "level does not fall over time (purifier)");
        Near(XinAcidGrowthModel.DecayLevel(50f, 0.05f, false), 50f, "one tick keeps level");
        Near(XinAcidGrowthModel.DecayLevel(100f, 20f, false), 100f, "long idle keeps level");
        Near(XinAcidGrowthModel.DecayLevel(0f, 5f, false), 0f, "zero level stays zero");
        Near(XinAcidGrowthModel.DecayLevel(100f, 0f, false), 100f, "zero dt keeps level");
        Near(XinAcidGrowthModel.DecayLevel(100f, -1f, false), 100f, "negative dt keeps level");
        Near(XinAcidGrowthModel.DecayLevel(float.NaN, 1f, false), 0f, "invalid level becomes zero");

        // 累积单调性：连续命中只会让等级上升 ⇒ 伤害随之上升。
        float acc = 0f;
        float prevDot = 0f;
        bool monotonic = true;
        for (int i = 0; i < 12; i++)
        {
            acc = XinAcidGrowthModel.AddLevel(acc, 60f);
            float dot = XinAcidGrowthModel.DotPerSecond(acc, false);
            if (dot < prevDot) { monotonic = false; break; }
            prevDot = dot;
        }
        if (!monotonic) throw new Exception("damage must never decrease while the player keeps hitting");
        passed++;

        // 打满 100% 需要 4 发（单发封顶 25%），且等级单调不回退。
        float lvl = 0f;
        for (int i = 0; i < 4; i++) lvl = XinAcidGrowthModel.AddLevel(lvl, 9999f);
        Near(lvl, 100f, "four hits cap the level at 100%");

        // ---- 计时器（不变）----
        float seconds = 12f;
        Equal(XinAcidGrowthModel.Tick(ref seconds, 0.05f), 1, "timer alive");
        Near(seconds, 11.95f, "timer dt");
        for (int i = 0; i < 239; i++) XinAcidGrowthModel.Tick(ref seconds, 0.05f);
        Equal(XinAcidGrowthModel.Tick(ref seconds, 0.05f), 0, "timer expires exactly");
        Near(seconds, 0f, "timer no negative residue");
        Equal(XinAcidGrowthModel.Tick(ref seconds, -1f), 0, "invalid dt cannot revive");
        Console.WriteLine("PASS: " + passed + " pure acid growth assertions (v1.3.0 accumulation: 600 per full level, 25% per-hit cap, level never falls).");
        return 0;
    }
}
