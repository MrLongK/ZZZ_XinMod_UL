// 实体降载（02-005_EntityLod）范围读写 + 默认值计算 —— 供 Hub 性能页「实体降载」区块调用。
// 全部走反射：运行时改 LodConfig 静态字段后，EntityAlive / EAIManager 的 Update Prefix 会重读该字段
// （代码结构推断，游戏内未实测；0.15s 来自 cfg 的「扫描间隔」字段），
// 落盘只调 LodConfig.Save()（整文件重写 2_EntityLod.cfg），绝不调 Load()（它会把磁盘旧值盖回内存）。
using System;
using System.Globalization;
using System.Reflection;

namespace Hub.Perf
{
    public static class PerfEntityLod
    {
        public const int MinMeter = 0;          // 0 = 关闭该档（不降载）
        public const int MaxMeter = 200;
        public const int StepMeter = 5;
        public const int DefaultLodAnim = 20;

        private const string AsmName = "02-005_EntityLod";
        private static Type _cfg;
        private static FieldInfo _fAnim, _fAi, _fFar, _fNear;
        private static MethodInfo _mSave;
        private static bool _resolved;
        private static bool _probed;

        /// <summary>EntityLod 桥接类型是否解析成功（失败时 Hub 显示「未检测到…」）。</summary>
        public static bool Available
        {
            get { Ensure(); return _resolved; }
        }

        private static void Ensure()
        {
            if (_probed) return;
            _probed = true;
            try
            {
                Assembly asm = null;
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    try { if (all[i] != null && all[i].GetName().Name == AsmName) { asm = all[i]; break; } }
                    catch { }
                }
                if (asm == null) asm = Assembly.Load(AsmName);
                if (asm == null) return;
                _cfg = asm.GetType("LodConfig");
                if (_cfg == null) return;
                const BindingFlags S = BindingFlags.Public | BindingFlags.Static;
                _fAnim = _cfg.GetField("LodAnim", S);
                _fAi = _cfg.GetField("LodAi", S);
                _fFar = _cfg.GetField("FarDistance", S);
                _fNear = _cfg.GetField("NearDistance", S);
                _mSave = _cfg.GetMethod("Save", S);
                _resolved = _fAnim != null && _fFar != null;
            }
            catch
            {
                _resolved = false;
            }
        }

        /// <summary>视野档位（EnumGamePrefs.OptionsGfxViewDistance，0~8）× 16 米。读不到时退回默认动画范围。</summary>
        public static int ViewMeters()
        {
            try
            {
                int v = GamePrefs.GetInt(EnumGamePrefs.OptionsGfxViewDistance);
                if (v < 0 || v > 12) return DefaultLodAnim;
                return Math.Max(8, v * 16);
            }
            catch
            {
                return DefaultLodAnim;
            }
        }

        /// <summary>默认动画范围（远距）= 视野档位×16。</summary>
        public static int DefaultAnimMeters()
        {
            return ClampMeter(ViewMeters());
        }

        /// <summary>默认 AI 范围（极远）= 视野档位×16×1.6，取整到 5 的倍数（档位 5 ⇒ 80 / 130）。</summary>
        public static int DefaultAiMeters()
        {
            return ClampMeter(Round5(ViewMeters() * 1.6f));
        }

        public static int Round5(float m)
        {
            return (int)(Math.Round(m / 5f) * 5f);
        }

        /// <summary>非法值（&lt;0 / &gt;200 / 非整数 / 999 之类超大哨兵）一律夹/回退，绝不抛异常。</summary>
        public static int ClampMeter(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return DefaultLodAnim;
            if (v <= 0f) return 0;                    // 0 与负数都按「关闭」处理
            if (v > MaxMeter) return MaxMeter;        // 999 这类血月哨兵不写回，夹到 200
            int r = Round5(v);
            if (r < StepMeter) r = StepMeter;
            if (r > MaxMeter) r = MaxMeter;
            return r;
        }

        /// <summary>同一份 cfg 文件里的字段读取；字段缺失 ⇒ 回退默认值。</summary>
        private static int ReadField(FieldInfo f, int fallback)
        {
            Ensure();
            if (!_resolved || f == null) return fallback;
            try
            {
                object o = f.GetValue(null);
                if (o == null) return fallback;
                float v = Convert.ToSingle(o, CultureInfo.InvariantCulture);
                return ClampMeter(v);
            }
            catch
            {
                return fallback;
            }
        }

        private static bool WriteField(FieldInfo f, int meters)
        {
            Ensure();
            if (!_resolved || f == null) return false;
            try
            {
                int v = ClampMeter(meters);
                f.SetValue(null, (float)v);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static int AnimMeters
        {
            get { return ReadField(_fFar, DefaultAnimMeters()); }
        }

        public static int AiMeters
        {
            get
            {
                // 血月豁免期间 AiDistance 被临时抬到 999（仅内存），此时按默认值显示，避免把哨兵画到 UI
                int v = ReadField(_fAi, DefaultAiMeters());
                return v >= MaxMeter ? DefaultAiMeters() : v;
            }
        }

        public static bool AiEnabled
        {
            get
            {
                Ensure();
                if (!_resolved || _fAi == null) return false;
                try { object o = _fAi.GetValue(null); return o is bool && (bool)o ? true : (o != null && Convert.ToBoolean(o, CultureInfo.InvariantCulture)); }
                catch { return false; }
            }
        }

        public static bool AnimIsOn
        {
            get
            {
                Ensure();
                if (!_resolved || _fAnim == null) return true;
                try { object o = _fAnim.GetValue(null); return o == null || Convert.ToBoolean(o, CultureInfo.InvariantCulture); }
                catch { return true; }
            }
        }

        /// <summary>写动画范围（远距）并落盘到 2_EntityLod.cfg。返回 false = 反射不可用或写入异常。</summary>
        public static bool SaveAnim(int meters)
        {
            if (!WriteField(_fFar, meters)) return false;
            return Save();
        }

        /// <summary>写 AI 范围（极远）并落盘。</summary>
        public static bool SaveAi(int meters)
        {
            if (!WriteField(_fAi, meters)) return false;
            return Save();
        }

        /// <summary>写「降AI」开关并落盘。</summary>
        public static bool SaveAiToggle(bool on)
        {
            Ensure();
            if (!_resolved || _fAi == null) return false;
            try { _fAi.SetValue(null, on); }
            catch { return false; }
            return Save();
        }

        /// <summary>落盘：只调 LodConfig.Save()，绝不调 Load()。</summary>
        public static bool Save()
        {
            Ensure();
            if (!_resolved || _mSave == null) return false;
            try
            {
                _mSave.Invoke(null, null);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
