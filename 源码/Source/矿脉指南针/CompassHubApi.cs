// CompassHubApi - 矿脉指南针模块对控制中心 Hub 暴露的契约 v1.1 provider（跨 DLL 只用反射 + 基元类型）。
// 约定：类型简单名固定 CompassHubApi；全部成员 public static；参数/返回值只 int/bool/string；
//       每个方法自行 try/catch，异常返回安全值（false / "" / 0），绝不把异常抛回 Hub。
// 数据全部复用本模块既有内核（CompassScan / CompassFavorites），不另建一份状态。
namespace XinCompass
{
    using UnityEngine;

    public static class CompassHubApi
    {
        // ---------------------------------------------------------------- 可用性 / 搜索
        /// <summary>本模块已加载即为 true（Hub 靠它决定显示数据还是「未检测到 XX 模块」占位）。</summary>
        public static bool Available()
        {
            try { return true; }
            catch { return false; }
        }

        /// <summary>扫描是否正在跑（CompassScan.IsBusy，CompassScan.cs:69）。</summary>
        public static bool IsBusy()
        {
            try { return CompassScan.IsBusy; }
            catch { return false; }
        }

        /// <summary>扫描进度 0..100（CompassScan.Progress01，CompassScan.cs:105）。</summary>
        public static int Progress01()
        {
            try
            {
                float p = CompassScan.Progress01();
                if (p < 0f) p = 0f;
                if (p > 1f) p = 1f;
                int v = (int)System.Math.Round(p * 100f);
                if (v < 0) v = 0;
                if (v > 100) v = 100;
                return v;
            }
            catch { return 0; }
        }

        /// <summary>可搜矿种个数（CompassScan.OreKeys，CompassScan.cs:22，固定 6）。</summary>
        public static int OreKeyCount()
        {
            try
            {
                string[] keys = CompassScan.OreKeys;
                return (keys != null) ? keys.Length : 0;
            }
            catch { return 0; }
        }

        public static string OreKey(int i)
        {
            try
            {
                string[] keys = CompassScan.OreKeys;
                if (keys == null || i < 0 || i >= keys.Length) return "";
                return keys[i] ?? "";
            }
            catch { return ""; }
        }

        public static string OreCn(int i)
        {
            try
            {
                string key = OreKey(i);
                if (key.Length == 0) return "";
                string zh;
                if (CompassScan.OreChinese != null && CompassScan.OreChinese.TryGetValue(key, out zh) && !string.IsNullOrEmpty(zh))
                {
                    return zh;
                }
                return key;
            }
            catch { return ""; }
        }

        /// <summary>发起一次搜索：原样转发面板矿种按钮的同一条路径
        /// （CompassGui.cs:542-545 → CompassScan.Request(world, 主玩家, key)）。</summary>
        public static bool Request(string oreKey)
        {
            try
            {
                if (string.IsNullOrEmpty(oreKey)) { LastMsg = "没指定矿种"; return false; }
                World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                if (world == null) { LastMsg = "世界未加载，无法搜索"; return false; }
                EntityPlayerLocal p = world.GetPrimaryPlayer();
                if (p == null) { LastMsg = "找不到本地玩家，无法搜索"; return false; }
                if (CompassScan.IsBusy) { LastMsg = "上一次搜索还没跑完"; return false; }
                CompassScan.Request(world, p, oreKey, false);
                if (!CompassScan.IsBusy)
                {
                    // Request 在未知矿种时静默返回（CompassScan.cs:140-144），用调度结果反推失败。
                    LastMsg = "未知矿种：" + oreKey;
                    return false;
                }
                string key = oreKey.ToLowerInvariant();
                string zh;
                if (CompassScan.OreChinese == null || !CompassScan.OreChinese.TryGetValue(key, out zh) || string.IsNullOrEmpty(zh))
                {
                    zh = key;
                }
                LastMsg = "开始搜索" + zh;
                return true;
            }
            catch { LastMsg = "搜索请求异常"; return false; }
        }

        public static bool Cancel()
        {
            try
            {
                CompassScan.Cancel();
                LastMsg = "已取消搜索";
                return true;
            }
            catch { return false; }
        }

        // ---------------------------------------------------------------- 搜索结果
        public static int ResCount()
        {
            try
            {
                System.Collections.Generic.List<Vector3i> list = CompassScan.Results;
                return (list != null) ? list.Count : 0;
            }
            catch { return 0; }
        }

        private static Vector3i ResAt(int i)
        {
            System.Collections.Generic.List<Vector3i> list = CompassScan.Results;
            if (list == null || i < 0 || i >= list.Count) return default(Vector3i);
            return list[i];
        }

        public static string ResOre(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) return "";
                return CompassScan.ResultsChinese ?? "";
            }
            catch { return ""; }
        }

        public static int ResX(int i)
        {
            try { return ResAt(i).x; }
            catch { return 0; }
        }

        public static int ResY(int i)
        {
            try { return ResAt(i).y; }
            catch { return 0; }
        }

        public static int ResZ(int i)
        {
            try { return ResAt(i).z; }
            catch { return 0; }
        }

        /// <summary>与玩家的水平距离（现算，CompassScan.DistanceTo，CompassScan.cs:371；不读只对当前目标有效的 TargetDist）。</summary>
        public static int ResDist(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) return 0;
                EntityPlayerLocal p = PrimaryPlayer();
                if (p == null) return 0;
                float d = CompassScan.DistanceTo(p.position, ResAt(i));
                return (int)System.Math.Round(d);
            }
            catch { return 0; }
        }

        /// <summary>八方位中文（CompassScan.DirName，CompassScan.cs:368-369；现算，不读 TargetDir）。</summary>
        public static string ResDir(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) return "";
                EntityPlayerLocal p = PrimaryPlayer();
                if (p == null) return "";
                return CompassScan.DirName(CompassScan.DirTo(p.position, ResAt(i)));
            }
            catch { return ""; }
        }

        public static bool ResIsTarget(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) return false;
                return IsSamePos(CompassScan.HasTarget, CompassScan.TargetBlock, ResAt(i));
            }
            catch { return false; }
        }

        /// <summary>左栏「指引」：CompassGui.cs:659/664-666 → CompassScan.SetTarget(pos)。</summary>
        public static bool SetTarget(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) { LastMsg = "坐标越界"; return false; }
                Vector3i pos = ResAt(i);
                CompassScan.SetTarget(pos);
                LastMsg = "开始指引：" + pos.x + "," + pos.y + "," + pos.z;
                return true;
            }
            catch { LastMsg = "设置指引失败"; return false; }
        }

        /// <summary>左栏「收藏」：CompassGui.cs:661/669-676 → CompassFavorites.Add(pos)（同坐标去重）。</summary>
        public static bool AddFav(int i)
        {
            try
            {
                if (i < 0 || i >= ResCount()) { LastMsg = "坐标越界"; return false; }
                Vector3i pos = ResAt(i);
                if (CompassFavorites.Add(pos))
                {
                    LastMsg = "已收藏：" + pos.x + "," + pos.y + "," + pos.z;
                    return true;
                }
                LastMsg = "这个坐标已经在收藏夹里了";
                return false;
            }
            catch { LastMsg = "收藏失败"; return false; }
        }

        // ---------------------------------------------------------------- 收藏夹
        public static int FavCount()
        {
            try { return CompassFavorites.Count; }
            catch { return 0; }
        }

        private static Vector3i FavAt(int i)
        {
            System.Collections.Generic.List<Vector3i> list = CompassFavorites.Items;
            if (list == null || i < 0 || i >= list.Count) return default(Vector3i);
            return list[i];
        }

        public static string FavOre(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) return "";
                return "收藏";
            }
            catch { return ""; }
        }

        public static int FavX(int i)
        {
            try { return FavAt(i).x; }
            catch { return 0; }
        }

        public static int FavY(int i)
        {
            try { return FavAt(i).y; }
            catch { return 0; }
        }

        public static int FavZ(int i)
        {
            try { return FavAt(i).z; }
            catch { return 0; }
        }

        public static int FavDist(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) return 0;
                EntityPlayerLocal p = PrimaryPlayer();
                if (p == null) return 0;
                float d = CompassScan.DistanceTo(p.position, FavAt(i));
                return (int)System.Math.Round(d);
            }
            catch { return 0; }
        }

        public static string FavDir(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) return "";
                EntityPlayerLocal p = PrimaryPlayer();
                if (p == null) return "";
                return CompassScan.DirName(CompassScan.DirTo(p.position, FavAt(i)));
            }
            catch { return ""; }
        }

        public static bool FavIsTarget(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) return false;
                return IsSamePos(CompassScan.HasTarget, CompassScan.TargetBlock, FavAt(i));
            }
            catch { return false; }
        }

        /// <summary>右栏「指引」：CompassGui.cs:719/724-726 → CompassScan.SetTarget(pos)。</summary>
        public static bool SetTargetFav(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) { LastMsg = "坐标越界"; return false; }
                Vector3i pos = FavAt(i);
                CompassScan.SetTarget(pos);
                LastMsg = "开始指引：" + pos.x + "," + pos.y + "," + pos.z;
                return true;
            }
            catch { LastMsg = "设置指引失败"; return false; }
        }

        /// <summary>右栏「移除」：CompassGui.cs:721/729-734 → CompassFavorites.Remove(pos)。</summary>
        public static bool DelFav(int i)
        {
            try
            {
                if (i < 0 || i >= FavCount()) { LastMsg = "坐标越界"; return false; }
                Vector3i pos = FavAt(i);
                if (CompassFavorites.Remove(pos))
                {
                    LastMsg = "已从收藏夹移除：" + pos.x + "," + pos.y + "," + pos.z;
                    return true;
                }
                LastMsg = "收藏夹里没有这条";
                return false;
            }
            catch { LastMsg = "移除失败"; return false; }
        }

        /// <summary>页脚「停止指引」：CompassGui.cs:578-584 → CompassScan.ClearTarget()。</summary>
        public static bool ClearTarget()
        {
            try
            {
                if (!CompassScan.HasTarget) { LastMsg = "当前没有指引目标"; return false; }
                CompassScan.ClearTarget();
                LastMsg = "已停止指引";
                return true;
            }
            catch { LastMsg = "停止指引失败"; return false; }
        }

        // ---------------------------------------------------------------- 摘要
        /// <summary>页头一行摘要：搜索中给「搜索中 45%」，有目标给「目标：铁 (-639, -713) 距离 12 格 方向 东北」，否则「未设目标」。</summary>
        public static string Status()
        {
            try
            {
                if (CompassScan.IsBusy)
                {
                    return "搜索中 " + Progress01() + "%";
                }
                if (!CompassScan.HasTarget) return "未设目标";
                Vector3i t = CompassScan.TargetBlock;
                string ore = CompassScan.TargetChinese;
                if (string.IsNullOrEmpty(ore)) ore = "矿脉";
                EntityPlayerLocal p = PrimaryPlayer();
                if (p == null)
                {
                    return "目标：" + ore + " (" + t.x + ", " + t.z + ")";
                }
                int dist = (int)System.Math.Round(CompassScan.DistanceTo(p.position, t));
                string dir = CompassScan.DirName(CompassScan.DirTo(p.position, t));
                return "目标：" + ore + " (" + t.x + ", " + t.z + ") 距离 " + dist + " 格 方向 " + dir;
            }
            catch { return ""; }
        }

        /// <summary>最近一次操作结果（中文）；无内容给 ""。</summary>
        public static string LastMessage()
        {
            try { return LastMsg ?? ""; }
            catch { return ""; }
        }

        // ---------------------------------------------------------------- 内部工具（非契约成员，私有）
        private static string LastMsg = "";

        private static EntityPlayerLocal PrimaryPlayer()
        {
            World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
            return (world != null) ? world.GetPrimaryPlayer() : null;
        }

        private static bool IsSamePos(bool hasTarget, Vector3i target, Vector3i pos)
        {
            return hasTarget && target.x == pos.x && target.y == pos.y && target.z == pos.z;
        }
    }
}
