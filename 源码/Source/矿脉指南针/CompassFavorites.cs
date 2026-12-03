using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 收藏夹：把玩家标记的矿脉坐标存到当前存档目录下的一个小文本文件，
    /// 下次进同一个世界直接可用，不必重新搜索。
    ///
    /// 落盘位置优先 GameIO.GetSaveGameDir()（随存档走，换世界不串），
    /// 拿不到时退回 GameIO.GetUserGameDataDir()（主菜单等无存档状态）。
    /// 纯自研，不碰游戏与 UL 的任何文件。
    /// </summary>
    internal static class CompassFavorites
    {
        const string FileName = "xinCompass_favorites.txt";

        static readonly List<Vector3i> items = new List<Vector3i>();
        static bool loaded;
        static string cachedPath;

        internal static List<Vector3i> Items
        {
            get { EnsureLoaded(); return items; }
        }

        internal static int Count
        {
            get { EnsureLoaded(); return items.Count; }
        }

        static string StorePath
        {
            get
            {
                if (cachedPath != null) return cachedPath;
                string dir = null;
                try { dir = GameIO.GetSaveGameDir(); } catch { }
                if (string.IsNullOrEmpty(dir))
                {
                    try { dir = GameIO.GetUserGameDataDir(); } catch { }
                }
                if (string.IsNullOrEmpty(dir)) return null;
                cachedPath = Path.Combine(dir, FileName);
                return cachedPath;
            }
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            Load();
        }

        static void Load()
        {
            items.Clear();
            try
            {
                string p = StorePath;
                if (p == null || !File.Exists(p)) return;
                string[] lines = File.ReadAllLines(p);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t[0] == '#') continue;
                    string[] parts = t.Split(',');
                    if (parts.Length < 3) continue;
                    int x, y, z;
                    if (int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y) && int.TryParse(parts[2], out z))
                        InsertUnique(new Vector3i(x, y, z));
                }
                XinLog.Info(" 收藏夹已载入 " + items.Count + " 条：" + p);
            }
            catch (Exception e)
            {
                XinLog.Warn(" 收藏夹载入失败：" + e.Message);
            }
        }

        internal static void Save()
        {
            try
            {
                string p = StorePath;
                if (p == null)
                {
                    XinLog.Warn(" 找不到可写目录，收藏没有保存");
                    return;
                }
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("# 矿脉指南针收藏夹（每行一条：x,y,z）");
                for (int i = 0; i < items.Count; i++)
                    sb.AppendLine(items[i].x + "," + items[i].y + "," + items[i].z);
                File.WriteAllText(p, sb.ToString());
            }
            catch (Exception e)
            {
                XinLog.Warn(" 收藏夹保存失败：" + e.Message);
            }
        }

        internal static bool Contains(Vector3i pos)
        {
            EnsureLoaded();
            for (int i = 0; i < items.Count; i++)
                if (items[i].x == pos.x && items[i].y == pos.y && items[i].z == pos.z) return true;
            return false;
        }

        /// <summary>加入收藏（已存在则返回 false）。默认立即落盘。</summary>
        internal static bool Add(Vector3i pos, bool save = true)
        {
            EnsureLoaded();
            if (Contains(pos)) return false;
            items.Add(pos);
            if (save) Save();
            return true;
        }

        internal static bool Remove(Vector3i pos, bool save = true)
        {
            EnsureLoaded();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].x == pos.x && items[i].y == pos.y && items[i].z == pos.z)
                {
                    items.RemoveAt(i);
                    if (save) Save();
                    return true;
                }
            }
            return false;
        }

        /// <summary>换世界/读档后目录会变，重新懒加载下次打开窗口时生效。</summary>
        internal static void ResetCache()
        {
            loaded = false;
            cachedPath = null;
            items.Clear();
        }

        static void InsertUnique(Vector3i pos)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].x == pos.x && items[i].y == pos.y && items[i].z == pos.z) return;
            items.Add(pos);
        }
    }
}
