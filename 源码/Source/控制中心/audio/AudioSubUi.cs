// 音量页「细分」二级 UI 的纯逻辑层（cfg 读改写 + 小类表 + 状态缓存），无声学实现，全部走字符串键。
//
// 键格式与独立插件 02-006_XinAudioMix（源码\Source\音量混音\XinAudioMix.cs v1.1.0）严格对齐：
//   大类值   爆炸 / 枪声 / 丧尸 / 环境 / UI / 载具 / 音乐 = 0~100
//   模式     <大类>_模式 = 整类 | 细分（其它取值被引擎按「整类」处理）
//   小类值   <大类>_<小类名> = 0~100
//   注释行   # 或 // 开头；键名与值两侧空白会被忽略
// 插件侧的落读规则：细分模式下，cfg 里没有的小类键 = 100%（不回落到大类值）；整类模式下小类全部继承大类值。
// 插件 :367-372 / :387 按文件 mtime 轮询重载（0.5s 一轮）⇒ 本类写完文件后最多 0.5s 生效。
//
// 本类只被 Hub「音量」页签调用：
//   · 进入页面（OnShow 把 s_inited 置 false）或 cfg mtime 变化时 Load() 一次，OnGUI 每帧不读盘；
//   · 拖动只改内存（各条 set 回调），松手才 FileSave() 一次；
//   · FileSave() 是「读全文 → 只替换/追加目标键行 → 写回」的读-改-写，原有注释与其它键逐字保留；
//   · 插件从不写这份 cfg，Hub 是唯一写入方，所以读-改-写不会两边互相覆盖。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Hub.Audio
{
    public static class AudioSubUi
    {
        /// <summary>模式取值（写进 cfg 的原文，必须与引擎 MODE_NAMES 完全一致）。</summary>
        public const string ModeClass = "整类";
        public const string ModeSub = "细分";

        /// <summary>小类名与引擎 SUBCLS 一一对应，数组顺序即小类编号，禁止改名或调序。</summary>
        public const int SubMax = 6;

        /// <summary>一条大类（含它的小类表；Subs 长度为 0 ⇒ 该大类不做细分 UI）。</summary>
        public sealed class Group
        {
            public readonly string Key;        // cfg 里的大类键名
            public readonly string[] Subs;      // 小类名表（顺序即编号）
            public int[] Values;                // 小类值缓存（0 = cfg 里没有该键 ⇒ 显示 100%）
            public bool Sub;                    // 模式 = 细分

            public Group(string key, string[] subs)
            {
                Key = key;
                Subs = subs;
            }

            public bool HasSubs { get { return Subs.Length > 0; } }
            public int Get(int i) { return IsSet(i) ? Values[i] : 100; }
            public bool IsSet(int i) { return Values != null && Values.Length == Subs.Length && Values[i] > 0; }
        }

        public static readonly Group Explosion =
            new Group("爆炸", new[] { "其他", "手雷", "装药", "尸爆", "燃烧瓶", "自爆丧尸" });
        public static readonly Group Gunfire =
            new Group("枪声", new[] { "其他", "玩家枪械", "玩家抑制枪械", "炮塔", "丧尸远程" });
        public static readonly Group Zombie =
            new Group("丧尸", new[] { "其他", "僵尸", "动物" });
        public static readonly Group Vehicle =
            new Group("载具", new[] { "其他", "载具" });

        /// <summary>唯一一组带小类的大类（环境 / 音乐 / UI 无小类，不做细分 UI）。</summary>
        public static readonly Group[] Groups = { Explosion, Gunfire, Zombie, Vehicle };

        /// <summary>最近一次操作的结果，页面底部原样显示；失败时不静默吞掉。</summary>
        public static string LastMessage = "";

        private static string s_path;
        private static long s_mtime = -1;
        private static bool s_inited;
        private static List<string> s_lines;    // 最近一次读到的全文（读-改-写的底稿）

        public static void InvalidPath(string why)
        {
            s_path = null;
            s_inited = true;
            LastMessage = "找不到 9_audio_mix.cfg 的路径（" + why + "），细分改动不会落盘";
        }

        /// <summary>页面重新打开时调用：让下一次 Load() 无条件重读一次。</summary>
        public static void ForceReload()
        {
            s_inited = false;
            s_mtime = -1;
            s_lines = null;
        }

        /// <summary>进入页面 / cfg mtime 变化时重读一次；每帧调用也不会读盘。</summary>
        public static void Refresh()
        {
            string p = PathOf();
            if (p == null) { LastMessage = "找不到 9_audio_mix.cfg 的路径，细分改动不会落盘"; return; }
            if (s_inited && s_path == p && s_lines != null && s_mtime >= 0)
            {
                long m = -1;
                try { m = File.GetLastWriteTimeUtc(p).Ticks; }
                catch (Exception) { m = -1; }
                if (m == s_mtime) return;
            }
            Load(p);
        }

        private static void Load(string p)
        {
            try
            {
                if (File.Exists(p)) s_lines = Lines(File.ReadAllLines(p, new UTF8Encoding(false)));
                else s_lines = DefaultLines();              // 文件不存在时按「全是 100%、全整类」展示，首次落盘再生成
                Parse(s_lines);
                s_path = p;
                s_mtime = -1;
                try { s_mtime = File.GetLastWriteTimeUtc(p).Ticks; } catch (Exception) { s_mtime = -1; }
                s_inited = true;
            }
            catch (Exception e)
            {
                s_lines = DefaultLines();
                Parse(s_lines);
                LastMessage = "读 9_audio_mix.cfg 失败：" + e.Message;
                XinLog.Err(" 读 9_audio_mix.cfg 失败（细分沿用默认 100%）：" + e.Message);
            }
        }

        private static void Parse(List<string> lines)
        {
            foreach (Group g in Groups) { g.Sub = false; g.Values = new int[g.Subs.Length]; }
            foreach (string raw in lines)
            {
                Line l = KV(raw);
                if (l == null) continue;
                foreach (Group g in Groups)
                {
                    if (l.Key.Length <= g.Key.Length || !l.Key.StartsWith(g.Key, StringComparison.Ordinal)) continue;
                    string rest = l.Key.Substring(g.Key.Length);
                    if (rest == "_模式")
                    {
                        g.Sub = l.Val == ModeSub;            // 「整类」或其它任何取值 ⇒ 整类（与引擎一致）
                        break;
                    }
                    if (rest.Length <= 1 || rest[0] != '_') break;
                    int idx = Array.IndexOf(g.Subs, rest.Substring(1));
                    int n;
                    if (idx >= 0 && int.TryParse(l.Val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                        g.Values[idx] = Clamp(n);
                    break;
                }
            }
        }

        /// <summary>松手落盘一次：读全文 → 只改目标键行 → 写回。返回 false 时失败原因在 LastMessage 与日志里。</summary>
        public static bool FileSave()
        {
            string p = PathOf();
            if (p == null)
            {
                LastMessage = "找不到 9_audio_mix.cfg 的路径，本次改动未落盘";
                XinLog.Err(" 写 9_audio_mix.cfg 失败：路径未知");
                return false;
            }
            try
            {
                List<string> text = File.Exists(p) ? Lines(File.ReadAllLines(p, new UTF8Encoding(false))) : DefaultLines();
                List<string> list = new List<string>(text.Count + 16);
                foreach (string s in text) list.Add(s);

                List<string> want = new List<string>();
                List<string> wantk = new List<string>();
                foreach (Group g in Groups)
                {
                    wantk.Add(g.Key + "_模式");
                    want.Add(g.Key + "_模式=" + (g.Sub ? ModeSub : ModeClass));
                    if (!g.Sub) continue;                   // 整类模式下不新增小类键（引擎按继承处理）
                    for (int i = 0; i < g.Subs.Length; i++)
                    {
                        if (!g.IsSet(i)) continue;          // 从未设过的保持「没有该键 = 100%」
                        wantk.Add(g.Key + "_" + g.Subs[i]);
                        want.Add(g.Key + "_" + g.Subs[i] + "=" + g.Get(i).ToString(CultureInfo.InvariantCulture));
                    }
                }

                int changed = 0;
                for (int i = 0; i < wantk.Count; i++)
                    if (Put(ref list, wantk[i], want[i])) changed++;
                foreach (Group g in Groups)                 // 重复键折叠（引擎按最后一次取值）
                    changed += Dedup(ref list, g.Key + "_模式", want[wantk.IndexOf(g.Key + "_模式")]);
                for (int i = list.Count - 1; i >= 0; i--)
                    if (string.IsNullOrEmpty(list[i])) list.RemoveAt(i);

                File.WriteAllLines(p, list.ToArray(), new UTF8Encoding(false));   // 无 BOM；csc 侧读盘同样按无 BOM UTF-8
                s_lines = list;
                s_path = p;
                try { s_mtime = File.GetLastWriteTimeUtc(p).Ticks; } catch (Exception) { s_mtime = -1; }
                LastMessage = changed > 0
                    ? "已写入 9_audio_mix.cfg（" + changed + " 个键）；插件 0.5 秒内按 mtime 重载"
                    : "9_audio_mix.cfg 无需改动";
                return true;
            }
            catch (Exception e)
            {
                LastMessage = "写 9_audio_mix.cfg 失败：" + e.Message;
                XinLog.Err(" 写 9_audio_mix.cfg 失败：" + e.Message);
                return false;
            }
        }

        private static int Dedup(ref List<string> list, string key, string newLine)
        {
            if (list.Count == 0) return 0;
            int first = -1;
            int extra = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Line l = KV(list[i]);
                if (l == null || l.Key != key) continue;
                if (first < 0) { first = i; continue; }
                list.RemoveAt(i);
                extra++;
            }
            if (first >= 0 && extra > 0)
            {
                int eq = list[first].IndexOf('=');
                list[first] = (eq >= 0 ? list[first].Substring(0, eq + 1) : newLine.Substring(0, newLine.IndexOf('=') + 1))
                              + newLine.Substring(newLine.IndexOf('=') + 1);
            }
            return extra;
        }

        /// <summary>读过首尾空白的那一行里，这个键当前写的是什么值（读不到返回 null）。</summary>
        private static string Cur(List<string> list, string key)
        {
            string cur = null;
            foreach (string raw in list)
            {
                Line l = KV(raw);
                if (l == null || l.Key != key) continue;
                cur = l.Val;                             // 重复键以最后一次为准
            }
            return cur;
        }

        /// <summary>替换首个同键行（保留其缩进与行尾），没有则追加到末尾。返回是否真的改了内容。</summary>
        private static bool Put(ref List<string> list, string key, string newLine)
        {
            string cur = Cur(list, key);
            if (cur != null && cur == newLine.Substring(newLine.IndexOf('=') + 1)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                Line l = KV(list[i]);
                if (l == null || l.Key != key) continue;
                int eq = list[i].IndexOf('=');
                list[i] = (eq >= 0 ? list[i].Substring(0, eq + 1) : newLine.Substring(0, newLine.IndexOf('=') + 1))
                          + newLine.Substring(newLine.IndexOf('=') + 1);
                return true;
            }
            if (list.Count > 0 && list[list.Count - 1].Trim().Length > 0) list.Add("");
            list.Add(newLine);
            return true;
        }

        /// <summary>解析一行「键=值」；空行、# 与 // 注释行、无等号行都返回 null。</summary>
        private static Line KV(string raw)
        {
            if (raw == null) return null;
            int len = raw.Length;
            int a = 0;
            while (a < len && char.IsWhiteSpace(raw[a])) a++;
            if (a >= len) return null;
            if (raw[a] == '#' || raw[a] == '/') return null;
            int eq = raw.IndexOf('=', a);
            if (eq <= a) return null;
            int ke = eq - 1;
            while (ke >= a && char.IsWhiteSpace(raw[ke])) ke--;
            int vs = eq + 1;
            while (vs < len && char.IsWhiteSpace(raw[vs])) vs++;
            int ve = len - 1;
            while (ve >= vs && char.IsWhiteSpace(raw[ve])) ve--;
            Line l = new Line();
            l.Key = raw.Substring(a, ke - a + 1);
            l.Val = ve >= vs ? raw.Substring(vs, ve - vs + 1) : "";
            return l;
        }

        private sealed class Line
        {
            public string Key;
            public string Val;
        }

        private static List<string> Lines(string[] arr)
        {
            List<string> l = new List<string>(arr.Length);
            foreach (string s in arr) l.Add(s);
            return l;
        }

        private static List<string> DefaultLines()
        {
            List<string> list = new List<string>(16);
            list.Add("# 音量混音配置（细分键由 Hub「音量」页签写入；02-006_XinAudioMix 0.5 秒内按 mtime 轮询重载）");
            list.Add("爆炸=100");
            list.Add("枪声=100");
            list.Add("丧尸=100");
            list.Add("环境=100");
            list.Add("UI=100");
            list.Add("载具=100");
            list.Add("音乐=100");
            return list;
        }

        private static int Clamp(int v)
        {
            if (v < 0) return 0;
            if (v > 100) return 100;
            return v;
        }

        private static string PathOf()
        {
            try
            {
                if (string.IsNullOrEmpty(HubCfg.ModPath)) return null;
                return Path.Combine(HubCfg.ModPath, "9_audio_mix.cfg");
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
