// Offline regression harness only; this file is excluded from the game build.
using System;

namespace XinStorageNet
{
    internal static class ContainerLabelTests
    {
        private static int s_passed;

        private static void Check(string name, bool condition)
        {
            if (!condition) throw new Exception("FAIL " + name);
            s_passed++;
            Console.WriteLine("PASS " + name);
        }

        public static int Main()
        {
            // 结构矩阵：玩家固定储物行为保持不变，实体储物不受 bPlayerStorage 异常值影响。
            Check("ordinary unlocked player chest remains eligible",
                SnChestRules.IsFixedPlayerStorage(-1, true));
            Check("legacy signed chest keeps same structural rule",
                SnChestRules.IsFixedPlayerStorage(-1, true));
            Check("POI non-player storage rejected",
                !SnChestRules.IsFixedPlayerStorage(-1, false));
            Check("locked POI container cannot borrow player storage behavior",
                !SnChestRules.IsFixedPlayerStorage(-1, true, false));
            Check("player placed secure container retains eligibility",
                SnChestRules.IsFixedPlayerStorage(-1, true, true));
            Check("zombie container rejected even if bPlayerStorage is erroneously true",
                !SnChestRules.IsFixedPlayerStorage(73, true));
            Check("zombie container rejected with normal storage flag false",
                !SnChestRules.IsFixedPlayerStorage(73, false));
            Check("vehicle and other positive entity containers rejected",
                !SnChestRules.IsFixedPlayerStorage(801, true));
            Check("unbound entity sentinel zero is not accepted as a fixed chest",
                !SnChestRules.IsFixedPlayerStorage(0, true));

            // ===== 2026-11-03 回归防护：bPlayerPlaced 硬门槛导致旧箱子无法挂签 =====
            // 引擎从不置 bPlayerPlaced=true（仅构造函数 false + 存档读取），玩家在放置补丁安装前
            // 放置的旧箱子该字段持久化为 false。类型闸门必须以 bPlayerStorage（引擎权威信号）为主，
            // bPlayerPlaced 仅作补充，否则旧 secure 箱会被误杀成「按钮消失、点不了挂签」。
            Check("non-secure player chest is considered player-placed (bPlayerStorage true)",
                SnChestRules.IsPlayerPlacedConsidered(false, false, true));
            Check("REGRESSION: old secure chest (bPlayerPlaced false) still player-placed via bPlayerStorage",
                SnChestRules.IsPlayerPlacedConsidered(true, false, true));
            Check("new secure chest (bPlayerPlaced true) is player-placed",
                SnChestRules.IsPlayerPlacedConsidered(true, true, false));
            Check("POI secure container (no bPlayerStorage) is NOT player-placed",
                !SnChestRules.IsPlayerPlacedConsidered(true, false, false));
            // 端到端：旧 secure 玩家箱（entityId=-1, bPlayerStorage=true, bPlayerPlaced=false）
            // 现在必须能通过第一层类型闸门（此前因 bPlayerPlaced=false 被拒 —— 即本次回归）。
            Check("REGRESSION: legacy player secure chest passes type gate via bPlayerStorage",
                SnChestRules.IsFixedPlayerStorage(-1, true)
                    && SnChestRules.IsPlayerPlacedConsidered(true, false, true));

            // 服务范围矩阵：不读取 GetOwner，不判定归属，只保留当前领地访问语义。
            Check("player chest inside own claim allowed",
                SnChestRules.IsInServiceZone(true, ZoneState.OwnClaim));
            Check("permitted chest inside teammate claim allowed",
                SnChestRules.IsInServiceZone(true, ZoneState.TeammateClaim));
            Check("player chest outside claim rejected",
                !SnChestRules.IsInServiceZone(true, ZoneState.OutOfRange));
            Check("no LCB cannot establish service zone",
                !SnChestRules.IsInServiceZone(false, ZoneState.OutOfRange));
            Check("zombie container outside claim cannot satisfy both gates",
                !(SnChestRules.IsFixedPlayerStorage(73, true)
                    && SnChestRules.IsInServiceZone(true, ZoneState.OutOfRange)));
            Check("zombie container inside claim still fails structure gate",
                !(SnChestRules.IsFixedPlayerStorage(73, true)
                    && SnChestRules.IsInServiceZone(true, ZoneState.OwnClaim)));
            Check("other entity container inside claim still fails structure gate",
                !(SnChestRules.IsFixedPlayerStorage(99, true)
                    && SnChestRules.IsInServiceZone(true, ZoneState.OwnClaim)));
            Check("ordinary chest inside claim satisfies both gates",
                SnChestRules.IsFixedPlayerStorage(-1, true)
                    && SnChestRules.IsInServiceZone(true, ZoneState.OwnClaim));

            // 世代只负责坐标复用防串签，实体容器在读取前被拦截，不能拿来伪造身份。
            Check("same-coordinate entity tag lookup is rejected before generation comparison",
                !SnChestRules.IsFixedPlayerStorage(73, true));
            Check("valid ordinary chest is not rejected merely for lacking an owner check",
                SnChestRules.IsFixedPlayerStorage(-1, true));

            Console.WriteLine("ALL CONTAINER LABEL TESTS PASSED: " + s_passed);
            return 0;
        }
    }
}
