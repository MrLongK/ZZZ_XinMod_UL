using System;
using System.Collections.Generic;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 矿脉扫描内核（v1.3.0 起改为"收集全部坐标"）。
    ///
    /// 与 v1.2.x 的区别：
    ///   · 旧版只保留最近的一处方块，扫完自动开始指引；
    ///   · 新版把半径内**所有**该类矿方块坐标全部收下来、按远近排序，扫描完成只给列表，
    ///     **不自动指引**；玩家在窗口里点某个坐标才 SetTarget。
    ///   · 目标方块被挖空（或已不是该类矿）时清掉目标并打日志，不会一直指着旧地点。
    ///
    /// 关键前提（已从 decompiled Assembly-CSharp 取证）：
    ///   World.GetBlock / World.IsChunkAreaLoaded；GetChunkSync 对未加载区块会走加载路径，
    ///   所以一律先用 IsChunkAreaLoaded 门控，绝不直接对未加载区块调 GetBlock。
    /// </summary>
    internal static class CompassScan
    {
        internal static readonly string[] OreKeys = { "iron", "lead", "coal", "nitrate", "oil", "titanium" };

        internal static readonly Dictionary<string, string> OreBlock = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "iron",     "terrOreIron" },
            { "lead",     "terrOreLead" },
            { "coal",     "terrOreCoal" },
            { "nitrate",  "terrOrePotassiumNitrate" },
            { "oil",      "terrOreOilDeposit" },
            { "titanium", "terrOreTitanium" },
        };

        internal static readonly Dictionary<string, string> OreChinese = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "iron",     "铁" },
            { "lead",     "铅" },
            { "coal",     "煤" },
            { "nitrate",  "硝酸钾" },
            { "oil",      "油页岩" },
            { "titanium", "钛" },
        };

        // ── 搜索结果（全部坐标，按距玩家远近升序）────────────────────────
        internal static readonly List<Vector3i> Results = new List<Vector3i>();
        internal static string ResultsOre = "";
        internal static string ResultsBlock = "";
        internal static string ResultsChinese = "";
        internal static Vector3 ResultsCenter;
        internal static bool LastSearchEmpty;      // 上次搜索一个都没找到

        // ── 指引目标（只有玩家点了坐标才有）─────────────────────────────
        internal static bool HasTarget;
        internal static Vector3i TargetBlock;
        internal static Vector3 TargetWorld;
        internal static string TargetBlockName = "";
        internal static string TargetChinese = "";
        internal static float TargetDist;
        internal static int TargetDir;

        static Job _job;
        static float _nextVerify;

        const int MaxVoxelsPerFrame = 2000;
        const int DefaultChunkR = 3;      // 7x7 区块
        const int MinY = 1;
        const int MaxY = 80;

        internal static bool IsBusy { get { return _job != null && !_job.Done; } }
        internal static string BusyChinese() { return _job != null ? _job.Chinese : ""; }

        /// <summary>兼容旧控制台命令/诊断：当前正在搜索或最近搜索的矿种。</summary>
        internal static string CurrentOre { get { return ResultsOre; } }

        internal static void Cancel()
        {
            if (_job == null) { XinLog.Info("当前没有搜索在进行"); return; }
            XinLog.Info("已取消搜索：" + _job.OreKey);
            _job = null;
        }

        internal static void LogStatus()
        {
            if (IsBusy)
            {
                int side = _job.ChunkR * 2 + 1;
                XinLog.Info("搜索中 " + _job.OreKey + "：区块 " + _job.ChunkCursor + "/" + (side * side)
                    + "，已收集 " + _job.Hits.Count + " 个坐标");
                return;
            }
            if (Results.Count > 0)
            {
                Vector3i first = Results[0];
                XinLog.Info("上次搜索结果：" + ResultsChinese + "（" + ResultsOre + "）共 "
                    + Results.Count + " 个坐标，最近一个 " + first.x + "," + first.y + "," + first.z);
            }
            else
            {
                XinLog.Info("还没有搜索结果，也没有指引目标");
            }
            if (HasTarget)
                XinLog.Info("正在指引：" + TargetBlock.x + "," + TargetBlock.y + "," + TargetBlock.z);
        }

        internal static float Progress01()
        {
            if (_job == null) return 0f;
            int side = _job.ChunkR * 2 + 1;
            int total = side * side;
            if (total <= 0) return 0f;
            return Mathf.Clamp01((float)_job.ChunkCursor / total);
        }

        sealed class Job
        {
            public string OreKey;
            public string BlockName;
            public string Chinese;
            public Vector3 Center;
            public int ChunkR;
            public int ChunkCursor;
            public int VoxelsDone;
            public int VoxelsTotal;
            public readonly List<Vector3i> Hits = new List<Vector3i>();
            public bool Done;
            public float StartedAt;
        }

        /// <summary>发起一次全量搜索。只清空并重建结果列表，不碰当前指引目标。</summary>
        internal static void Request(World world, EntityPlayerLocal player, string oreKey, bool quiet = false)
        {
            if (world == null || player == null) return;
            if (IsBusy)
            {
                if (!quiet) XinLog.Info("上一次搜索还没跑完，忽略本次请求（" + _job.OreKey + "）");
                return;
            }
            string key = oreKey != null ? oreKey.ToLowerInvariant() : null;
            string blockName;
            if (key == null || !OreBlock.TryGetValue(key, out blockName))
            {
                if (!quiet) XinLog.Info("未知矿种：" + oreKey + "（可用：" + string.Join("/", OreKeys) + "）");
                return;
            }
            string zh;
            OreChinese.TryGetValue(key, out zh);

            int chunkR = DefaultChunkR;
            int side = chunkR * 2 + 1;
            _job = new Job
            {
                OreKey = key,
                BlockName = blockName,
                Chinese = zh ?? key,
                Center = player.position,
                ChunkR = chunkR,
                ChunkCursor = 0,
                VoxelsTotal = side * side * 16 * 16 * (MaxY - MinY + 1),
                StartedAt = Time.realtimeSinceStartup,
            };
            XinLog.Info("开始搜索" + _job.Chinese + "（" + blockName + "）：半径 " + chunkR + " 区块（"
                + side + "x" + side + "），Y " + MinY + ".." + MaxY + "，约 " + _job.VoxelsTotal
                + " 格，每帧 " + MaxVoxelsPerFrame + " 格");
        }

        internal static void Tick()
        {
            Job j = _job;
            if (j == null || j.Done)
            {
                try { VerifyTarget(); } catch { }
                return;
            }
            try
            {
                World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                if (world == null) { _job = null; return; }

                int side = j.ChunkR * 2 + 1;
                int chunks = side * side;
                int voxelsThisFrame = 0;

                while (j.ChunkCursor < chunks && voxelsThisFrame < MaxVoxelsPerFrame)
                {
                    int cx = j.ChunkCursor % side - j.ChunkR;
                    int cz = j.ChunkCursor / side - j.ChunkR;
                    int baseChunkX = World.toChunkXZ(Utils.Fastfloor(j.Center.x)) + cx;
                    int baseChunkZ = World.toChunkXZ(Utils.Fastfloor(j.Center.z)) + cz;
                    int baseX = baseChunkX * 16;
                    int baseZ = baseChunkZ * 16;

                    bool loaded = false;
                    try { loaded = world.IsChunkAreaLoaded(new Vector3(baseX + 8, j.Center.y, baseZ + 8)); }
                    catch { loaded = false; }

                    if (loaded)
                    {
                        for (int lx = 0; lx < 16; lx++)
                        {
                            for (int lz = 0; lz < 16; lz++)
                            {
                                int x = baseX + lx;
                                int z = baseZ + lz;
                                for (int y = MinY; y <= MaxY; y++)
                                {
                                    BlockValue bv;
                                    try { bv = world.GetBlock(new Vector3i(x, y, z)); }
                                    catch { continue; }
                                    if (bv.isair) continue;
                                    Block blk = bv.Block;
                                    if (blk == null) continue;
                                    if (!string.Equals(blk.GetBlockName(), j.BlockName, StringComparison.Ordinal)) continue;
                                    j.Hits.Add(new Vector3i(x, y, z));
                                }
                                voxelsThisFrame += (MaxY - MinY + 1);
                            }
                            if (voxelsThisFrame >= MaxVoxelsPerFrame) break;
                        }
                    }

                    j.VoxelsDone += 16 * 16 * (MaxY - MinY + 1);
                    j.ChunkCursor++;
                }

                if (j.ChunkCursor >= chunks)
                {
                    j.Done = true;
                    Finish(j);
                }
            }
            catch (Exception e)
            {
                XinLog.Warn("搜索异常：" + e.Message);
                _job = null;
            }
        }

        static void Finish(Job j)
        {
            float cost = Time.realtimeSinceStartup - j.StartedAt;

            Results.Clear();
            ResultsOre = j.OreKey;
            ResultsBlock = j.BlockName;
            ResultsChinese = j.Chinese;
            ResultsCenter = j.Center;
            Results.AddRange(j.Hits);
            LastSearchEmpty = (Results.Count == 0);

            // 按与玩家的水平距离升序（最近的在最上面）
            Vector3 c = j.Center;
            Results.Sort(delegate (Vector3i a, Vector3i b)
            {
                float da = (a.x + 0.5f - c.x) * (a.x + 0.5f - c.x) + (a.z + 0.5f - c.z) * (a.z + 0.5f - c.z);
                float db = (b.x + 0.5f - c.x) * (b.x + 0.5f - c.x) + (b.z + 0.5f - c.z) * (b.z + 0.5f - c.z);
                return da < db ? -1 : (da > db ? 1 : 0);
            });

            if (Results.Count > 0)
            {
                XinLog.Info("搜索完成：" + j.Chinese + "（" + j.BlockName + "）共找到 "
                    + Results.Count + " 个坐标，已按距离排序；在窗口里点某个坐标才开始指引（扫描 "
                    + j.VoxelsDone + " 格，耗时 " + cost.ToString("0.00") + " 秒）");
            }
            else
            {
                XinLog.Info("搜索完成：半径内没有" + j.Chinese + "（" + j.BlockName + "），扫描 "
                    + j.VoxelsDone + " 格，耗时 " + cost.ToString("0.00") + " 秒（未加载的区块已跳过，可靠近或爬高再搜）");
            }
        }

        /// <summary>玩家点了某个坐标 → 指针开始指向它。</summary>
        internal static void SetTarget(Vector3i pos)
        {
            World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
            EntityPlayerLocal p = (world != null) ? world.GetPrimaryPlayer() : null;
            if (p == null) return;

            TargetBlock = pos;
            TargetWorld = new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f);
            TargetBlockName = BlockNameAt(world, pos);
            TargetChinese = ResultsChinese;
            if (TargetChinese == null) TargetChinese = "";

            Vector3 pp = p.position;
            float dx = TargetWorld.x - pp.x;
            float dz = TargetWorld.z - pp.z;
            TargetDist = Mathf.Sqrt(dx * dx + dz * dz);
            TargetDir = Direction8(pp, TargetWorld);
            HasTarget = true;
            _nextVerify = Time.realtimeSinceStartup + 1f;

            XinLog.Info("开始指引：" + pos.x + "," + pos.y + "," + pos.z
                + "（水平距离 " + Mathf.Round(TargetDist) + " 米，" + DirName(TargetDir) + "）");
        }

        internal static void ClearTarget()
        {
            if (!HasTarget) return;
            HasTarget = false;
            TargetBlockName = "";
            XinLog.Info("已停止指引");
        }

        static string BlockNameAt(World world, Vector3i pos)
        {
            try
            {
                if (world == null) return "";
                if (!world.IsChunkAreaLoaded(new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f))) return "";
                BlockValue bv = world.GetBlock(pos);
                if (bv.isair || bv.Block == null) return "";
                return bv.Block.GetBlockName();
            }
            catch { return ""; }
        }

        /// <summary>目标每分钟校验一次（其实每秒一次）：方块被挖空/变了就清掉，不再指着旧地点。</summary>
        static void VerifyTarget()
        {
            if (!HasTarget) return;
            if (Time.realtimeSinceStartup < _nextVerify) return;
            _nextVerify = Time.realtimeSinceStartup + 1f;

            World world = (GameManager.Instance != null) ? GameManager.Instance.World : null;
            if (world == null) return;

            Vector3 check = TargetWorld;
            bool loaded = false;
            try { loaded = world.IsChunkAreaLoaded(check); } catch { }
            if (!loaded) return;   // 区块没加载就不下判断，避免误清

            string now = BlockNameAt(world, TargetBlock);
            bool gone = (now.Length == 0)
                        || (TargetBlockName.Length > 0 && !string.Equals(now, TargetBlockName, StringComparison.Ordinal));

            if (gone)
            {
                XinLog.Info("指引目标已不存在（被挖空或变了）：" + TargetBlock.x + "," + TargetBlock.y + "," + TargetBlock.z
                    + "，已停止指引。可在窗口里重新搜索或换一个坐标。");
                RemoveFromResults(TargetBlock);
                HasTarget = false;
                TargetBlockName = "";
            }
        }

        static void RemoveFromResults(Vector3i pos)
        {
            for (int i = 0; i < Results.Count; i++)
            {
                if (Results[i].x == pos.x && Results[i].y == pos.y && Results[i].z == pos.z)
                {
                    Results.RemoveAt(i);
                    return;
                }
            }
        }

        internal static int Direction8(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x;
            float dz = to.z - from.z;
            float angle = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            return Mathf.RoundToInt(angle / 45f) % 8;
        }

        static readonly string[] DirNames = { "正北", "东北", "正东", "东南", "正南", "西南", "正西", "西北" };
        internal static string DirName(int idx) { return DirNames[(idx % 8 + 8) % 8]; }

        internal static float DistanceTo(Vector3 from, Vector3i pos)
        {
            float dx = pos.x + 0.5f - from.x;
            float dz = pos.z + 0.5f - from.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        internal static int DirTo(Vector3 from, Vector3i pos)
        {
            return Direction8(from, new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f));
        }
    }
}
