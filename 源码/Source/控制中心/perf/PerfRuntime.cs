// ULPerfTuner 运行时胶水层：读写游戏选项（GamePrefs）+ 应用 Unity 层参数 + 原始值备份/恢复
// 所有对外部环境的调用都包 try/catch，任何一项失败都不影响其它项，也绝不让游戏崩。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Hub.Perf
{
    public static class PerfRuntime
    {
        public static string LastMessage = "尚未应用任何改动（本插件默认什么都不改）";
        public static string LastError = "";
        // 当前「期望值」：预设或被用户手动调整后写在这里，持续保持循环据此重刷 Unity 层
        public static readonly Dictionary<string, int> Desired = new Dictionary<string, int>();

        private static string _backupPath;
        private static Dictionary<string, int> _prefCache = new Dictionary<string, int>();
        private static Dictionary<string, bool> _prefExists = new Dictionary<string, bool>();

        public static string BackupPath
        {
            get
            {
                if (_backupPath == null)
                {
                    string dir = null;
                    try { dir = Path.GetDirectoryName(typeof(PerfRuntime).Assembly.Location); }
                    catch (Exception) { }
                    if (dir == null || dir.Length == 0) dir = ".";
                    _backupPath = Path.Combine(dir, "2_Hub.Perf.backup.txt");
                }
                return _backupPath;
            }
        }

        public static bool WorldReady()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null) return false;
                return gm.World != null;
            }
            catch (Exception) { return false; }
        }

        private static bool TryParsePref(string _name, out EnumGamePrefs _pref)
        {
            _pref = EnumGamePrefs.OptionsGfxViewDistance;
            if (_name == null || _name.Length == 0) return false;
            try
            {
                _pref = (EnumGamePrefs)Enum.Parse(typeof(EnumGamePrefs), _name, false);
                return true;
            }
            catch (Exception) { return false; }
        }

        // 该旋钮在当前游戏版本里是否存在（不存在就灰掉，不写）
        public static bool PrefExists(PerfKnob _knob)
        {
            if (_knob == null) return false;
            if (!_knob.IsGamePref) return true;
            bool cached;
            if (_prefExists.TryGetValue(_knob.Id, out cached)) return cached;
            bool ok = false;
            try
            {
                EnumGamePrefs p;
                if (TryParsePref(_knob.Pref, out p))
                {
                    // 注意：GamePrefs 的 Exists/GetInt/Set/Save 都是静态方法（csc 报 CS0176 证实），不能经实例调用
                    if (GamePrefs.Instance != null) ok = GamePrefs.Exists(p);
                }
            }
            catch (Exception) { ok = false; }
            _prefExists[_knob.Id] = ok;
            return ok;
        }

        public static int ReadCurrent(PerfKnob _knob)
        {
            if (_knob == null) return -1;
            int cached;
            if (_prefCache.TryGetValue(_knob.Id, out cached)) return cached;
            cached = ReadLive(_knob);
            // 未命中要回写：WriteKnob 会 Remove 掉被调过的项，不回写的话它此后每事件都要 GamePrefs.GetObject。
            // 不影响失效语义 —— 写完先 Remove，下次这里重新读真值再缓存。
            if (cached >= 0) _prefCache[_knob.Id] = cached;
            return cached;
        }

        /// <summary>绕过缓存读真实值：只有 FillPrefCache / CurrentValues 该走这条路，否则自我递归。</summary>
        private static int ReadLive(PerfKnob _knob)
        {
            if (_knob == null) return -1;
            if (!_knob.IsGamePref) return ReadUnity(_knob.Id);
            try
            {
                EnumGamePrefs p;
                if (!TryParsePref(_knob.Pref, out p)) return -1;
                if (GamePrefs.Instance == null) return -1;
                if (!GamePrefs.Exists(p)) return -1;
                // 读的那一侧也必须按选项原本的类型读：OptionsGfxDOF / SSAO / SunShafts /
                // ReflectShadows / StreamMipmaps 这些是 bool，直接 GetInt 会抛
                // InvalidCastException —— 面板每帧读一次，日志会被刷爆（实测 15MB、
                // 十万行异常），游戏也跟着卡。
                object cur = GamePrefs.GetObject(p);
                if (cur is bool) return ((bool)cur) ? 1 : 0;
                if (cur is float) return (int)Math.Round((float)cur);
                if (cur is int) return (int)cur;
                if (cur is string)
                {
                    int parsed;
                    if (int.TryParse((string)cur, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) return parsed;
                    return -1;
                }
                return -1;
            }
            catch (Exception) { return -1; }
        }

        private static int ReadUnity(string _id)
        {
            try
            {
                if (_id == "PixelLightCount") return QualitySettings.pixelLightCount;
                if (_id == "DetailDensity")
                {
                    Terrain[] ts = Terrain.activeTerrains;
                    if (ts == null || ts.Length == 0) return -1;
                    return (int)Math.Round(ts[0].detailObjectDensity * 100f);
                }
            }
            catch (Exception) { }
            return -1;
        }

        private static bool WriteUnity(string _id, int _v)
        {
            try
            {
                if (_id == "PixelLightCount")
                {
                    QualitySettings.pixelLightCount = _v;
                    return true;
                }
                if (_id == "DetailDensity")
                {
                    float d = _v / 100f;
                    Terrain[] ts = Terrain.activeTerrains;
                    if (ts != null)
                    {
                        for (int i = 0; i < ts.Length; i++)
                        {
                            if (ts[i] != null) ts[i].detailObjectDensity = d;
                        }
                    }
                    return true;
                }
            }
            catch (Exception e)
            {
                LastError = _id + " 应用失败：" + e.Message;
                return false;
            }
            return false;
        }

        // 写一个旋钮（自动钳制）；返回是否成功
        public static bool WriteKnob(PerfKnob _knob, int _value)
        {
            if (_knob == null) return false;
            int v = _knob.ClampValue(_value);
            Desired[_knob.Id] = v;
            _prefCache.Remove(_knob.Id);   // 写过的项缓存作废，下次 ReadCurrent 读真实值
            if (!_knob.IsGamePref) return WriteUnity(_knob.Id, v);
            try
            {
                EnumGamePrefs p;
                if (!TryParsePref(_knob.Pref, out p))
                {
                    LastError = "无法解析选项名 " + _knob.Pref;
                    return false;
                }
                if (GamePrefs.Instance == null)
                {
                    LastError = "GamePrefs 尚未就绪";
                    return false;
                }
                if (!GamePrefs.Exists(p))
                {
                    LastError = "本版本没有该选项：" + _knob.Pref;
                    return false;
                }
                // 这里必须按选项原本的类型写：OptionsGfxDOF / SSAO / SunShafts /
                // ReflectShadows 这几个是 bool，直接用 Set(int) 塞整数会让游戏那边的
                // GetBool 抛 InvalidCastException（日志里就是一串 ERR GetBool），
                // 而且选项从此坏掉。所以先看当前值是什么类型，照原样写回去。
                object cur = GamePrefs.GetObject(p);
                if (cur is bool)
                {
                    GamePrefs.Set(p, v != 0);
                }
                else if (cur is float)
                {
                    GamePrefs.Set(p, (float)v);
                }
                else if (cur is string)
                {
                    GamePrefs.Set(p, v.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                else
                {
                    GamePrefs.Set(p, v);
                }
                if (_knob.Id == "Vsync")
                {
                    try { QualitySettings.vSyncCount = v; }
                    catch (Exception) { }
                }
                return true;
            }
            catch (Exception e)
            {
                LastError = _knob.Id + " 写入失败：" + e.Message;
                return false;
            }
        }

        private static MethodInfo _applyAll;

        // 让游戏自己把改过的选项应用一遍（阴影距离/地形/纹理等由引擎接管）
        // GameManager.ApplyAllOptions 是否为静态无法从签名 dump 看出，用反射两种都试，避免编译期押错。
        public static void ApplyGameSide()
        {
            try
            {
                if (_applyAll == null)
                {
                    _applyAll = typeof(GameManager).GetMethod("ApplyAllOptions",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance,
                        null, Type.EmptyTypes, null);
                }
                if (_applyAll != null)
                {
                    object target = null;
                    if (!_applyAll.IsStatic)
                    {
                        target = GameManager.Instance;
                        if (target == null) _applyAll = null;
                    }
                    if (_applyAll != null) _applyAll.Invoke(target, null);
                }
            }
            catch (Exception e)
            {
                LastError = "ApplyAllOptions 失败：" + e.Message;
            }
            try
            {
                // 注意：Set/GetInt/Exists 是静态方法，但 Save() 是实例方法（csc 报 CS0120 证实）
                if (GamePrefs.Instance != null) GamePrefs.Instance.Save();
            }
            catch (Exception) { }
        }

        // 解除一切限帧：游戏内垂直同步关 + Unity 侧不限帧
        public static void Uncap()
        {
            try { QualitySettings.vSyncCount = 0; }
            catch (Exception) { }
            try { Application.targetFrameRate = -1; }
            catch (Exception) { }
        }

        public static string ApplyPreset(PerfPreset _preset)
        {
            if (_preset == PerfPreset.Off)
            {
                LastMessage = "已切到「未应用」：不再持续刷参数（已有设置保留）";
                return LastMessage;
            }
            int ok = 0;
            int skip = 0;
            for (int i = 0; i < PerfTable.Knobs.Length; i++)
            {
                PerfKnob k = PerfTable.Knobs[i];
                if (k.IsGamePref && !PrefExists(k)) { skip++; continue; }
                if (WriteKnob(k, k.ValueFor(_preset))) ok++;
                else skip++;
            }
            Uncap();
            ApplyGameSide();
            LastMessage = string.Format(CultureInfo.InvariantCulture,
                "已应用预设「{0}」：成功 {1} 项，跳过 {2} 项", PerfTable.PresetLabel(_preset), ok, skip);
            return LastMessage;
        }

        // 持续保持：只重刷游戏不会自己管的参数（Unity 层），并顺手保证不限帧
        public static void ApplyKeepAlive()
        {
            int n = 0;
            for (int i = 0; i < PerfTable.Knobs.Length; i++)
            {
                PerfKnob k = PerfTable.Knobs[i];
                if (k.IsGamePref) continue;
                int v;
                if (!Desired.TryGetValue(k.Id, out v)) v = k.ValueFor(PerfPreset.Balanced);
                if (WriteUnity(k.Id, v)) n++;
            }
            Uncap();
            if (n > 0) LastMessage = "持续保持：已重刷 " + n.ToString(CultureInfo.InvariantCulture) + " 项 Unity 层参数";
        }

        // 首次改动前把用户原始值存下来（只写一次，不覆盖已有备份）
        public static string SnapshotIfMissing()
        {
            try
            {
                if (File.Exists(BackupPath)) return "已有备份：" + BackupPath;
                Dictionary<string, int> cur = CurrentValues();
                File.WriteAllText(BackupPath, PerfTable.Serialize(cur), Encoding.UTF8);
                return "已保存原始设置备份：" + BackupPath;
            }
            catch (Exception e)
            {
                LastError = "备份失败：" + e.Message;
                return LastError;
            }
        }

        public static Dictionary<string, int> CurrentValues()
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            for (int i = 0; i < PerfTable.Knobs.Length; i++)
            {
                PerfKnob k = PerfTable.Knobs[i];
                int v = ReadLive(k);   // 不能走 ReadCurrent：那会把缓存读成"真空表"
                if (v >= 0) d[k.Id] = v;
            }
            return d;
        }

        public static string RestoreBackup()
        {
            try
            {
                if (!File.Exists(BackupPath))
                {
                    LastMessage = "没有找到备份文件，无法恢复";
                    return LastMessage;
                }
                string text = File.ReadAllText(BackupPath, Encoding.UTF8);
                Dictionary<string, int> d = PerfTable.Deserialize(text);
                int ok = 0;
                int miss = 0;
                foreach (KeyValuePair<string, int> kv in d)
                {
                    PerfKnob k = PerfTable.Find(kv.Key);
                    if (k == null) { miss++; continue; }
                    if (k.IsGamePref && !PrefExists(k)) { miss++; continue; }
                    if (WriteKnob(k, kv.Value)) ok++;
                    else miss++;
                }
                ApplyGameSide();
                LastMessage = string.Format(CultureInfo.InvariantCulture,
                    "已恢复原始设置：成功 {0} 项，跳过 {1} 项", ok, miss);
                return LastMessage;
            }
            catch (Exception e)
            {
                LastError = "恢复失败：" + e.Message;
                return LastError;
            }
        }

        public static string DumpCurrent()
        {
            Dictionary<string, int> d = CurrentValues();
            return PerfTable.Serialize(d);
        }

        /// <summary>面板打开 / 切页签时清掉：下一次 ReadCurrent 才重新向游戏要真值。</summary>
        public static void InvalidateCache()
        {
            _prefCache.Clear();
            _prefExists.Clear();
        }

        /// <summary>面板打开 / 切回性能页签时灌一次：绘制期 N 个旋钮只读字典，不再逐个 GamePrefs.GetObject。</summary>
        public static void FillPrefCache()
        {
            _prefCache.Clear();
            for (int i = 0; i < PerfTable.Knobs.Length; i++)
            {
                PerfKnob k = PerfTable.Knobs[i];
                int v = ReadLive(k);
                if (v >= 0) _prefCache[k.Id] = v;
            }
        }
    }
}
