using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>Vector3i 的字典键，避免每次转字符串分配。</summary>
    internal struct PosKey : IEquatable<PosKey>
    {
        internal readonly int X;
        internal readonly int Y;
        internal readonly int Z;

        internal PosKey(Vector3i v)
        {
            X = v.x;
            Y = v.y;
            Z = v.z;
        }

        internal PosKey(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        internal Vector3i ToVector3i()
        {
            return new Vector3i(X, Y, Z);
        }

        public bool Equals(PosKey other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is PosKey && Equals((PosKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = X * 73856093;
                h ^= Y * 19349663;
                h ^= Z * 83492791;
                return h;
            }
        }

        public override string ToString()
        {
            return X.ToString(CultureInfo.InvariantCulture) + "," + Y.ToString(CultureInfo.InvariantCulture) + "," + Z.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 箱子→标签注册表（一箱一签）。按「世界+存档」隔离，落在存档目录旁的
    /// storage_net_chesttags.xml，与存档同生共死。挂签/改签/清除立即写盘。
    /// 失效条目（箱子被拆）在扫描时惰性清理。
    /// </summary>
    internal static class ChestTagRegistry
    {
        private struct Entry
        {
            internal string Tag;
            internal uint Generation;
        }

        internal const string FileName = "storage_net_chesttags.xml";

        // Generation=0 表示旧版只存坐标的条目；首次对实时箱体读取时绑定。
        // 新放置箱体由 OnPlaced 分配非零世代，不能继承任何旧坐标标签。
        private static readonly Dictionary<PosKey, Entry> s_map = new Dictionary<PosKey, Entry>();
        private static uint s_lastGeneration;
        private static string s_loadedPath = "";
        private static bool s_dirty;

        /// <summary>
        /// 联机客户端：已经收过一次服务端权威快照。置位后本地文件不再回读覆盖内存表
        /// —— 否则客户端因 GetSavePath() 指向自己的空存档，一次 EnsureLoaded 就会把同步来的标签全清掉。
        /// </summary>
        private static bool s_synced;

        // ===== v1.2.7：给「每帧都会 Get」的准星 HUD 用的节流状态（零分配，只比 float）=====
        private const float EnsureInterval = 1.0f;      // 至少间隔 1 秒才真的走一次加载逻辑
        private static float s_lastEnsure = -100.0f;

        internal static int Count { get { return s_map.Count; } }
        internal static string LoadedPath { get { return s_loadedPath; } }

        /// <summary>当前存档目录下的注册表文件路径；不在存档中返回空串。</summary>
        internal static string GetSavePath()
        {
            try
            {
                string dir = GameIO.GetSaveGameDir();
                if (string.IsNullOrEmpty(dir)) return "";
                dir = dir.TrimEnd('\\', '/');
                if (!Directory.Exists(dir)) return "";
                return Path.Combine(dir, FileName);
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// 切换存档时自动重载（同一个世界不重复读盘）。已收到服务端快照则不再回读本地文件。
        /// who 只用于「本次会话首次读取」那条日志，便于日后定位是谁触发的（scan / set / dump / hud）。
        /// </summary>
        internal static void EnsureLoaded()
        {
            EnsureLoaded("scan");
        }

        internal static void EnsureLoaded(string who)
        {
            EnsureLoadedCore(who);
        }

        /// <summary>
        /// v1.2.7：带 1 秒节流的版本，专给「每帧都会 Get」的准星 HUD。
        /// GetSavePath() 里是 GameIO.GetSaveGameDir() + Directory.Exists 两次系统调用，每帧走一遍太贵；
        /// 这里只比一个 float 时间戳，零分配。
        /// </summary>
        internal static void EnsureLoadedThrottled()
        {
            float now = Time.unscaledTime;
            if (now - s_lastEnsure < EnsureInterval) return;
            s_lastEnsure = now;
            EnsureLoadedCore("hud");
        }

        private static void EnsureLoadedCore(string who)
        {
            // v1.2.7 关键修复：**先算 path，再判 s_synced**。
            // 旧顺序（:106 先判 s_synced、:107 才算 path）导致一旦 s_synced 被置真（例如收到过一次快照、
            // 或上一局遗留），切存档也永远不会重载 —— 玩家看到的就是「标签总在掉」，其实是这一局根本没读盘。
            string path;
            try { path = GetSavePath(); } catch { path = ""; }

            if (path.Length > 0 && !string.Equals(path, s_loadedPath, StringComparison.Ordinal))
            {
                // 换了存档：先把旧存档里还没落盘的更新写掉（能写掉最好）
                try { if (s_dirty) Save(); } catch { }
                // v1.2.8：这里**不能**调 ResetSession() —— 它还会 s_map.Clear() + s_dirty = false，
                // 于是紧接着 Reload() 里的 pending 段（条件 s_dirty && s_map.Count > 0）永远捕不到
                // 「存档路径还没解析出来时挂的标签」，那批标签会当场蒸发（v1.2.7 引入的回归）。
                // 只清会话外壳：数据留给 Reload 去捕获 + 读盘 + 合并 + 落盘。
                s_loadedPath = "";
                s_synced = false;
            }

            if (s_synced) return;                        // 同一路径下已同步过：不重复读盘
            // v1.0.4：拿不到存档目录时**绝对不要 Reload("")**。
            // Reload 第一句就是 s_map.Clear()，而联机客户端第一次取 GetSaveGameDir() 可能返回空，
            // 那样会把「本地权威模式下刚写进内存的标签」在下一帧扫描时整表清掉。
            // 取不到就当作「本机无持久化」，保住内存表先。
            if (string.IsNullOrEmpty(path)) return;
            if (path == s_loadedPath && s_loadedPath.Length > 0) return;
            Reload(path);
            // v1.2.7：留下「本次会话第一次真的读了盘」的痕迹（含触发者），以后一眼看是谁开的头。
            if (SnLog.Once("chesttags-first-read"))
                SnLog.Info("本次会话首次读取挂签数据（触发者：" + who + "）");
        }

        internal static void Reload(string path)
        {
            // 先留一份「内存里有、还没落盘」的条目。
            // 为什么需要：首次 Set() 时若存档目录还没解析出来（日志里的「取不到本机存档目录」），
            // Save() 会直接返回，标签只活在内存里；随后第一次扫描触发 Reload 就把它清掉 ——
            // 玩家看到的就是「刚挂好的标签莫名其妙全没了」。
            // dirty 表达的是整个注册表是否有未落盘修改，不等于「有没有标签条目」。
            // 只有世代推进、标签表为空的新箱也必须跨首次读盘保留 dirty。
            bool hadUnsavedChanges = s_dirty;
            Dictionary<PosKey, Entry> pending = (hadUnsavedChanges && s_map.Count > 0)
                ? new Dictionary<PosKey, Entry>(s_map) : null;

            s_map.Clear();
            s_dirty = false;
            s_loadedPath = path ?? "";
            if (string.IsNullOrEmpty(s_loadedPath)) return;
            if (!File.Exists(s_loadedPath))
            {
                SnLog.Info("存档内还没有挂签数据，从空表开始");
                // v1.2.9：这里**不 return**。首次建表那一刻，pending 里可能正压着
                // 「存档路径还没解析出来时挂的标签」；早退会让它们既不合并也不落盘，
                // 玩家看到的就是「刚挂好的标签莫名其妙没了」。合并统一放到方法末尾那段。
            }
            else
            {
                try
                {
                    var doc = new XmlDocument();
                    doc.LoadXml(SnCfg.ReadAllTextUtf8(s_loadedPath));
                    XmlElement root = doc.DocumentElement;
                    if (root != null)
                    {
                        // 计数器独立于标签条目保存：未挂签的新箱也消耗世代，重启后不得复用。
                        uint savedLast;
                        if (uint.TryParse(root.GetAttribute("lastGeneration"), NumberStyles.Integer, CultureInfo.InvariantCulture, out savedLast)
                            && savedLast > s_lastGeneration)
                            s_lastGeneration = savedLast;
                        foreach (XmlNode n in root.ChildNodes)
                        {
                            var e = n as XmlElement;
                            if (e == null) continue;
                            string tag = e.GetAttribute("tag");
                            if (string.IsNullOrEmpty(tag)) continue;
                            // v1.1.2：旧存档里可能存着已删掉的子类（gun/melee/ranged），归一到大类；
                            // 归一后仍不认识才丢弃（清单变更后不会崩）
                            tag = TagCatalog.Normalize(tag);
                            if (tag == null) continue;
                            int x, y, z;
                            if (!int.TryParse(e.GetAttribute("x"), NumberStyles.Integer, CultureInfo.InvariantCulture, out x)) continue;
                            if (!int.TryParse(e.GetAttribute("y"), NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) continue;
                            if (!int.TryParse(e.GetAttribute("z"), NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) continue;
                            uint generation = 0;
                            ulong parsed;
                            if (ulong.TryParse(e.GetAttribute("generation"), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                                generation = checked((uint)parsed);
                            Entry entry = new Entry { Tag = tag, Generation = generation };
                            s_map[new PosKey(x, y, z)] = entry;
                            if (generation > s_lastGeneration) s_lastGeneration = generation;
                        }
                    }
                    SnLog.Info("已载入挂签数据 " + s_map.Count + " 条 ← " + FileName);
                }
                catch (Exception e)
                {
                    SnLog.Err("载入挂签数据失败（从空表开始）: " + e.Message);
                    s_map.Clear();
                }
            }

            // 内存里的标签更新比文件新，盖回去；世代计数器始终取较大值，绝不被旧文件回退。
            if (pending != null)
            {
                foreach (KeyValuePair<PosKey, Entry> kv in pending)
                {
                    s_map[kv.Key] = kv.Value;
                    if (kv.Value.Generation > s_lastGeneration) s_lastGeneration = kv.Value.Generation;
                }
            }

            // v1.2.23：世代-only 变化也必须补写，不能只靠 pending 标签恢复 dirty。
            // Save() 只在真正写成功后清除 dirty；失败时保留，后续 FlushIfDirty 仍能重试。
            if (hadUnsavedChanges)
            {
                s_dirty = true;
                Save();
                if (s_dirty)
                {
                    SnLog.Warn("未落盘修改仍未写入（标签 "
                        + (pending != null ? pending.Count : 0) + " 条，lastGeneration=" + s_lastGeneration
                        + "），已保留待保存标记。");
                }
                else
                {
                    SnLog.Info("已生效：读盘后补写未落盘修改（标签 "
                        + (pending != null ? pending.Count : 0) + " 条，lastGeneration=" + s_lastGeneration + "）。");
                }
            }
        }

        internal static string Get(Vector3i pos)
        {
            Entry entry;
            return s_map.TryGetValue(new PosKey(pos), out entry) ? entry.Tag : null;
        }

        // 玩家固定箱不会走 POI 战利品刷新；worldTimeTouched 在本模组中仅用作持久出生标记。
        // 原生时间通常小于 2^31；新放置使用高位空间，严格递增，避免同刻拆放得到相同值。
        private static uint NextGeneration()
        {
            if (s_lastGeneration < 0x80000000u) s_lastGeneration = 0x80000000u;
            if (s_lastGeneration == uint.MaxValue) return 0;
            s_lastGeneration++;
            s_dirty = true;
            return s_lastGeneration;
        }

        internal static void OnPlaced(TileEntityLootContainer loot, Vector3i pos)
        {
            if (loot == null || !loot.bPlayerStorage) return;
            EnsureLoaded("place");
            // 签名箱先经过 BlockSecureLoot、再经过 BlockSecureLootSigned；
            // 高位世代已经写入即代表本次放置已登记，重复回调绝不能再次发号。
            if ((uint)loot.worldTimeTouched >= 0x80000000u) return;
            uint generation = NextGeneration();
            if (generation == 0)
            {
                SnLog.Err("箱体世代已耗尽：保留放置功能，但本箱不分配网络身份 " + pos.ToString());
                return;
            }
            loot.worldTimeTouched = generation;
            loot.SetModified();
            s_map.Remove(new PosKey(pos));
            Save();
            StorageNetUi.OnChestIdentityChanged(pos);
            CrosshairTagHud.Invalidate();
            SnLog.Info("箱体身份已生效：新放置 " + pos.ToString() + " 世代=" + generation + "；同坐标旧标签已隔离");
        }

        // 所有业务读取走这里：旧条目首次绑定当前实时 TE；世代不符立即清签。
        // 区块未加载的调用方不会调用这里，也就不会把未加载误判成死箱。
        internal static string GetFor(TileEntityLootContainer loot, Vector3i pos)
        {
            EnsureLoaded("identity");
            Entry entry;
            PosKey key = new PosKey(pos);
            if (loot == null) return null;
            // 实体储物（丧尸/掉落袋/载具）即使复用了同坐标与同世代，也绝不能继承固定箱标签。
            // 此判断只管容器形态，不改 bPlayerStorage，也不把世代当作归属或授权证明。
            if (loot.entityId != -1)
            {
                if (SnLog.Once("entity-chest-tag-rejected"))
                    SnLog.Info("已生效：隔离实体容器上的存量异常标签（不挂载网络） " + pos.ToString());
                return null;
            }
            if (!s_map.TryGetValue(key, out entry)) return null;
            uint generation = (uint)loot.worldTimeTouched;
            if (entry.Generation == 0)
            {
                // 0 是旧条目的未迁移标记，不是可绑定的箱体身份。
                // 对尚未触碰的玩家箱分配持久世代，避免每次读档/每次读取重复迁移。
                if (generation == 0)
                {
                    generation = NextGeneration();
                    if (generation == 0)
                    {
                        SnLog.Err("旧标签迁移失败：世代已耗尽，暂不绑定 " + pos.ToString());
                        return null;
                    }
                    loot.worldTimeTouched = generation;
                    loot.SetModified();
                }
                entry.Generation = generation;
                s_map[key] = entry;
                if (generation > s_lastGeneration) s_lastGeneration = generation;
                s_dirty = true;
                Save();
                SnLog.Info("旧版标签已绑定箱体身份 " + pos.ToString() + " 世代=" + generation);
                return entry.Tag;
            }
            if (entry.Generation == generation) return entry.Tag;
            s_map.Remove(key);
            // Save() 会跳过非 dirty 状态；删除异世代旧标签本身就是必须落盘的修改。
            s_dirty = true;
            Save();
            StorageNetUi.OnChestIdentityChanged(pos);
            SnLog.Info("已生效：拒绝同坐标异世代旧标签 " + pos.ToString()
                + "（旧=" + entry.Generation + " 当前=" + generation + "）");
            return null;
        }

        internal static void RemoveIfGeneration(Vector3i pos, uint generation)
        {
            Entry entry;
            PosKey key = new PosKey(pos);
            if (!s_map.TryGetValue(key, out entry)) return;
            // 拆除必须精确匹配坐标和世代；未迁移的旧条目也绝不按坐标盲删。
            if (entry.Generation != generation) return;
            s_map.Remove(key);
            s_dirty = true;
            Save();
            StorageNetUi.OnChestIdentityChanged(pos);
            CrosshairTagHud.Invalidate();
            SnLog.Info("已拆除并清除匹配箱体标签 " + pos.ToString() + " 世代=" + generation);
        }

        /// <summary>设置/清除一个箱子的标签。tagId 为空表示退出网络。</summary>
        internal static bool Set(Vector3i pos, string tagId)
        {
            return Set(new PosKey(pos), tagId, CurrentGeneration(pos));
        }

        private static uint CurrentGeneration(Vector3i pos)
        {
            try
            {
                World world = GameManager.Instance != null ? GameManager.Instance.World : null;
                TileEntityLootContainer loot = world != null ? world.GetTileEntity(pos) as TileEntityLootContainer : null;
                return loot != null ? (uint)loot.worldTimeTouched : 0u;
            }
            catch { return 0u; }
        }

        private static bool Set(PosKey key, string tagId, uint generation)
        {
            EnsureLoaded("set");
            if (string.IsNullOrEmpty(tagId))
            {
                if (!s_map.Remove(key)) return false;
            }
            else
            {
                SnTagDef def = TagCatalog.Find(tagId);
                if (def == null) return false;
                Entry cur;
                if (s_map.TryGetValue(key, out cur) && cur.Tag == def.Id && cur.Generation == generation) return false;
                s_map[key] = new Entry { Tag = def.Id, Generation = generation };
                if (generation > s_lastGeneration) s_lastGeneration = generation;
            }
            s_dirty = true;
            Save();
            return true;
        }

        private static bool _warnedNoPath;

        internal static void Save()
        {
            if (string.IsNullOrEmpty(s_loadedPath))
            {
                // v1.0.4：本地权威下如果这台机器取不到存档目录（典型是联机客户端），
                // 标签只能留在内存里——明确告警一次，别让玩家以为存上了。
                if (s_dirty && !_warnedNoPath)
                {
                    _warnedNoPath = true;
                    SnLog.Warn("取不到本机存档目录，挂签数据只保留在内存里（退出游戏会丢）。");
                }
                return;
            }
            if (!s_dirty) return;
            try
            {
                var sb = new StringBuilder(256 + s_map.Count * 48);
                sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                sb.AppendLine("<!-- 仓库网络 XinStorageNet：箱子挂签数据（一箱一签）。删除本文件等于清空全部挂签。 -->");
                sb.Append("<ChestTags lastGeneration=\"")
                  .Append(s_lastGeneration.ToString(CultureInfo.InvariantCulture))
                  .AppendLine("\">");
                foreach (KeyValuePair<PosKey, Entry> kv in s_map)
                {
                    sb.Append("\t<chest x=\"").Append(kv.Key.X.ToString(CultureInfo.InvariantCulture))
                      .Append("\" y=\"").Append(kv.Key.Y.ToString(CultureInfo.InvariantCulture))
                      .Append("\" z=\"").Append(kv.Key.Z.ToString(CultureInfo.InvariantCulture))
                      .Append("\" generation=\"").Append(kv.Value.Generation.ToString(CultureInfo.InvariantCulture))
                      .Append("\" tag=\"").Append(kv.Value.Tag)
                      .AppendLine("\" />");
                }
                sb.AppendLine("</ChestTags>");
                File.WriteAllText(s_loadedPath, sb.ToString(), new UTF8Encoding(false));
                s_dirty = false;
            }
            catch (Exception e)
            {
                SnLog.Err("保存挂签数据失败: " + e.Message);
            }
        }

        /// <summary>清掉一个失效条目（箱子没了）。</summary>
        internal static void Remove(Vector3i pos)
        {
            if (s_map.Remove(new PosKey(pos)))
            {
                s_dirty = true;
                Save();
            }
        }

        /// <summary>供扫描用：拷一份当前所有挂签坐标，避免遍历时改字典。</summary>
        internal static List<Vector3i> SnapshotPositions()
        {
            var list = new List<Vector3i>(s_map.Count);
            foreach (KeyValuePair<PosKey, Entry> kv in s_map) list.Add(kv.Key.ToVector3i());
            return list;
        }

        /// <summary>联机：整体替换（服务端下发快照时用），不写盘由调用方决定。</summary>
        internal static void ReplaceAll(List<Vector3i> positions, List<string> tags, bool persist)
        {
            s_map.Clear();
            int n = Math.Min(positions == null ? 0 : positions.Count, tags == null ? 0 : tags.Count);
            for (int i = 0; i < n; i++)
            {
                string t = TagCatalog.Normalize(tags[i]);   // v1.1.2：子类并入大类
                if (t == null) continue;
                s_map[new PosKey(positions[i])] = new Entry { Tag = t, Generation = CurrentGeneration(positions[i]) };
            }
            s_synced = true; // 收到的就是权威快照，之后不许再用本地文件盖掉
            if (persist)
            {
                s_dirty = true;
                Save();
            }
        }

        internal static void FlushIfDirty()
        {
            if (s_dirty) Save();
        }

        internal static void ResetSession()
        {
            s_map.Clear();
            s_lastGeneration = 0;
            s_loadedPath = "";
            s_dirty = false;
            s_synced = false;
        }
    }
}
