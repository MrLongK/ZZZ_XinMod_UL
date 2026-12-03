//  EntityLodBridge.cs —— 把 02-005_EntityLod 接进控制中心 Hub，并加血月自动豁免
//  不改 EntityLod / 02-001_Hub 的任何源码或 DLL，全部通过反射读写。
//  根因见 Reference\血月丧尸不动-取证.md：EntityLod.Scan() 在 >远距时只写 Animator.enabled=false，
//  原版僵尸 RootMotion=true ⇒ 位移恒 0 ⇒ 走不回 40m 内 ⇒ 永久自锁。
using System;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

[BepInPlugin("xin.entitylod.bridge", "EntityLodBridge", EntityLodBridgePlugin.Version)]
public class EntityLodBridgePlugin : BaseUnityPlugin
{
    public const string Version = "1.0.1";
    public const string Tag = "EntityLodBridge";

    private const string Owner = "EntityLodBridge";
    private const string Category = "生存与性能";   // Hub 分类表已有；避开「尸体与实体」黑洞
    private const float PollInterval = 0.5f;

    // ---- EntityLod 反射面：程序集名 = EntityLod（≠ 文件名），类型在全局命名空间 ----
    private Type _lodConfig;
    private Type _lodHubSwitch;
    private Type _entityLod;
    private FieldInfo _fEnabled, _fAnim, _fAi, _fAnimals, _fFarDistance, _fAiDistance, _fModPath;
    private MethodInfo _mSave, _mRestoreAll, _mSetEnabled;
    private bool _lodResolved;

    // ---- Hub 反射面 ----
    private Type _hubSwitches;
    private MethodInfo _mRegister;
    private bool _registered;
    private bool _hubMissingLogged;
    private bool _partialLogged;
    private bool _cfgBackedUp;

    private float _nextPoll;

    // ---- 血月豁免（本插件自有开关，默认开）----
    private bool _exempt = true;
    private bool _sampled;
    private bool _lastBloodMoon;
    private bool _applied;
    private float _origFarDistance;
    private float _origAiDistance;

    private void Awake()
    {
            XinLog.Bind(Logger);
        ResolveEntityLod();
        int n = TryRegisterAll();
        XinLog.Info("v" + Version + " 已加载（Hub 开关 " + n + " 项 + 血月豁免；v1.0.1 起 Hub 性能页可直接读写 AnimationRange/AiRange 并落盘 2_EntityLod.cfg，范围字段运行时改动即时生效）");
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextPoll) return;
        _nextPoll = Time.unscaledTime + PollInterval;

        if (!_registered)
        {
            try { ResolveEntityLod(); TryRegisterAll(); }
            catch (Exception e) { XinLog.Warn("开关登记异常：" + e.Message); }
        }

        try { MonitorBloodMoon(); }
        catch (Exception e) { XinLog.Warn("血月监听异常：" + e.Message); }
    }

    // ================= EntityLod 解析 =================

    private void ResolveEntityLod()
    {
        if (_lodResolved) return;
        try
        {
            Assembly asm = FindAssembly("EntityLod");
            _lodConfig = asm != null ? asm.GetType("LodConfig") : FindType("LodConfig");
            _lodHubSwitch = asm != null ? asm.GetType("EntityLodHubSwitch") : FindType("EntityLodHubSwitch");
            _entityLod = asm != null ? asm.GetType("EntityLod") : FindType("EntityLod");
            if (_lodConfig == null || _entityLod == null)
            {
                XinLog.Warn("未找到 EntityLod 程序集/类型，开关与血月豁免暂不生效");
                return;
            }

            const BindingFlags S = BindingFlags.Public | BindingFlags.Static;
            _fEnabled = _lodConfig.GetField("Enabled", S);
            _fAnim = _lodConfig.GetField("LodAnim", S);
            _fAi = _lodConfig.GetField("LodAi", S);
            _fAnimals = _lodConfig.GetField("IncludeAnimals", S);
            _fFarDistance = _lodConfig.GetField("FarDistance", S);
            _fAiDistance = _lodConfig.GetField("AiDistance", S);
            _fModPath = _lodConfig.GetField("ModPath", S);
            _mSave = _lodConfig.GetMethod("Save", S);
            if (_lodHubSwitch != null)
                _mSetEnabled = _lodHubSwitch.GetMethod("SetEnabled", S);
            _mRestoreAll = _entityLod.GetMethod("RestoreAll", BindingFlags.Static | BindingFlags.NonPublic);
            _lodResolved = true;
            // ⚠ 全程不调 LodConfig.Load()：它会把磁盘旧值盖回内存
        }
        catch (Exception e)
        {
            XinLog.Warn("EntityLod 反射解析失败：" + e.Message);
        }
    }

    // ================= Hub 登记 =================

    private int TryRegisterAll()
    {
        if (_registered) return 5;
        if (!_lodResolved) return 0;

        if (_hubSwitches == null)
        {
            _hubSwitches = FindType("HubSwitches");
            if (_hubSwitches != null)
            {
                _mRegister = _hubSwitches.GetMethod("RegisterExternal",
                    BindingFlags.Public | BindingFlags.Static, null,
                    new Type[]
                    {
                        typeof(string), typeof(string), typeof(string), typeof(string),
                        typeof(string), typeof(bool), typeof(Func<bool>), typeof(Action<bool>)
                    }, null);
                if (_mRegister == null)
                    XinLog.Warn("找到 HubSwitches 但 RegisterExternal 签名不符，跳过登记");
            }
            else
            {
                if (!_hubMissingLogged)
                {
                    _hubMissingLogged = true;
                    XinLog.Info("控制中心 Hub 尚未加载，等其上线后自动登记开关");
                }
                return 0;
            }
        }
        if (_mRegister == null) return 0;

        int n = 0;
        if (Reg("entitylod.enabled", "实体降载", "远处实体降载总控",
                () => GetBool(_fEnabled), v => SetBool("entitylod.enabled", _fEnabled, v))) n++;
        if (Reg("entitylod.anim", "关动画", "血月外远处停动画",
                () => GetBool(_fAnim), v => SetBool("entitylod.anim", _fAnim, v))) n++;
        if (Reg("entitylod.ai", "降AI", "极远处跳过AI计算",
                () => GetBool(_fAi), v => SetBool("entitylod.ai", _fAi, v))) n++;
        if (Reg("entitylod.animals", "含动物", "动物一并降载",
                () => GetBool(_fAnimals), v => SetBool("entitylod.animals", _fAnimals, v))) n++;
        if (Reg("entitylod.bloodmoon", "血月豁免", "血月暂停降载",
                () => _exempt, SetExempt)) n++;

        if (n == 5)
        {
            _registered = true;
            XinLog.Info("已登记 5 个开关");
        }
        else if (n > 0 && !_partialLogged)
        {
            _partialLogged = true;
            XinLog.Warn("只登记成功 " + n + "/5 个开关，下个周期重试");
        }
        return n;
    }

    private bool Reg(string id, string name, string desc, Func<bool> get, Action<bool> set)
    {
        try
        {
            object r = _mRegister.Invoke(null,
                new object[] { id, name, desc, Owner, Category, false, get, set });
            return r is bool && (bool)r;
        }
        catch (Exception e)
        {
            XinLog.Warn("登记 " + id + " 失败：" + e.Message);
            return false;
        }
    }

    // EntityLod 的 Save() 会整文件重写 cfg（自带表头），首次落盘前先备份用户那份带注释的原件
    private void BackupCfgOnce()
    {
        if (_cfgBackedUp) return;
        _cfgBackedUp = true;
        try
        {
            string dir = null;
            if (_fModPath != null) dir = _fModPath.GetValue(null) as string;
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Paths.GameRootPath, "Mods", "ZZZ_XinMod_UL");
            string cfg = Path.Combine(dir, "2_EntityLod.cfg");
            if (!File.Exists(cfg)) return;
            string bak = cfg + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            File.Copy(cfg, bak, false);
            XinLog.Info("首次落盘前已备份原 cfg：" + bak);
        }
        catch (Exception e)
        {
            XinLog.Warn("备份原 cfg 失败：" + e.Message);
        }
    }

    private void SetBool(string id, FieldInfo f, bool v)
    {
        try
        {
            BackupCfgOnce();
            // 总开关走 EntityLod 自带桥接：改字段 + Save + 关闭时 RestoreAll
            if (id == "entitylod.enabled" && _mSetEnabled != null)
            {
                _mSetEnabled.Invoke(null, new object[] { v });
                return;
            }
            if (f == null)
            {
                XinLog.Warn("字段缺失，无法写 " + id);
                return;
            }
            f.SetValue(null, v);
            if (_mSave != null) _mSave.Invoke(null, null);   // 落盘；绝不 Load
        }
        catch (Exception e)
        {
            XinLog.Warn("写 " + id + " 失败：" + e.Message);
        }
    }

    private static bool GetBool(FieldInfo f)
    {
        try { return f != null && (bool)f.GetValue(null); }
        catch { return false; }
    }

    private void SetExempt(bool v)
    {
        if (_exempt == v) return;
        _exempt = v;
        XinLog.Info("血月豁免已" + (v ? "开启" : "关闭"));
        if (!v && _applied) ApplyBloodMoon(false);
        else if (v && _lastBloodMoon) ApplyBloodMoon(true);
    }

    // ================= 血月豁免 =================

    private void MonitorBloodMoon()
    {
        bool bm = ReadBloodMoon();
        if (!_sampled)
        {
            _sampled = true;
            _lastBloodMoon = bm;
            if (bm) ApplyBloodMoon(true);
            return;
        }
        if (bm == _lastBloodMoon) return;
        _lastBloodMoon = bm;
        ApplyBloodMoon(bm);
    }

    private static bool ReadBloodMoon()
    {
        try
        {
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w != null && w.aiDirector != null && w.aiDirector.BloodMoonComponent != null)
                return w.aiDirector.BloodMoonComponent.BloodMoonActive;
        }
        catch { }
        try { return SkyManager.IsBloodMoonVisible(); }
        catch { return false; }
    }

    private void ApplyBloodMoon(bool on)
    {
        if (on)
        {
            if (!_exempt || _applied) return;
            if (_fFarDistance == null)
            {
                XinLog.Warn("缺少 FarDistance 字段，血月豁免不可用");
                return;
            }
            try
            {
                // 远距抬到 999 挡住「关动画」自锁；极远同步抬到 999 挡住 Hub 里可能被打开的「降AI」闸门
                _origFarDistance = (float)_fFarDistance.GetValue(null);
                _fFarDistance.SetValue(null, 999f);   // 只改内存，不 Save（不污染用户 cfg）
                _origAiDistance = _fAiDistance != null ? (float)_fAiDistance.GetValue(null) : -1f;
                if (_fAiDistance != null) _fAiDistance.SetValue(null, 999f);
                _applied = true;
                if (_mRestoreAll != null) _mRestoreAll.Invoke(null, null);
                XinLog.Info("血月开始：远距 " + _origFarDistance + " -> 999"
                    + (_fAiDistance != null ? "、极远 " + _origAiDistance + " -> 999" : "")
                    + "（仅内存，未落盘）");
            }
            catch (Exception e)
            {
                XinLog.Warn("血月豁免施加失败：" + e.Message);
            }
            return;
        }

        if (!_applied) return;
        try
        {
            if (_fFarDistance != null) _fFarDistance.SetValue(null, _origFarDistance);
            if (_fAiDistance != null && _origAiDistance >= 0f) _fAiDistance.SetValue(null, _origAiDistance);
            _applied = false;
            XinLog.Info("血月结束：远距已还原为 " + _origFarDistance + "（仅内存）");
        }
        catch (Exception e)
        {
            XinLog.Warn("远距还原失败：" + e.Message);
        }
    }

    // ================= 反射工具 =================

    private static Assembly FindAssembly(string simpleName)
    {
        Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < asms.Length; i++)
        {
            Assembly a = asms[i];
            if (a == null) continue;
            try { if (a.GetName().Name == simpleName) return a; }
            catch { }
        }
        return null;
    }

    private static Type FindType(string typeName)
    {
        Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < asms.Length; i++)
        {
            Assembly a = asms[i];
            if (a == null) continue;
            try
            {
                Type t = a.GetType(typeName, false);
                if (t != null) return t;
            }
            catch { }
        }
        return null;
    }
}

/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。
/// 放在已有源文件里（该插件构建脚本用固定源清单/单文件，新建 .cs 不会被编译）。</summary>
internal static class XinLog
{
    internal const string Key = "ENTITYLOD";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;
    private static BepInEx.Logging.ManualLogSource s_log;
    internal static void Bind(BepInEx.Logging.ManualLogSource log) { s_log = log; }

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { if (s_log != null) s_log.LogInfo(Prefix + msg); }
    internal static void Warn(string msg) { if (s_log != null) s_log.LogWarning(Prefix + msg); }
    internal static void Err(string msg) { if (s_log != null) s_log.LogError(Prefix + msg); }

    private static string ResolveVersion()
    {
        try
        {
            foreach (Mod m in ModManager.GetLoadedMods())
            {
                if (m == null) continue;
                if (m.FolderName == "ZZZ_XinMod_UL" || m.Name == "ZZZ_XinMod_UL")
                    if (!string.IsNullOrEmpty(m.VersionString)) return m.VersionString;
            }
        }
        catch (Exception) { }
        try
        {
            string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string p = System.IO.Path.Combine(root, "Mods", "ZZZ_XinMod_UL", "ModInfo.xml");
            if (System.IO.File.Exists(p))
            {
                string text = System.IO.File.ReadAllText(p);
                int i = text.IndexOf("<Version", StringComparison.Ordinal);
                if (i >= 0)
                {
                    int v = text.IndexOf("value=\"", i, StringComparison.Ordinal);
                    if (v >= 0)
                    {
                        v += 7;
                        int e = text.IndexOf('"', v);
                        if (e > v) return text.Substring(v, e - v);
                    }
                }
            }
        }
        catch (Exception) { }
        if (s_log != null) s_log.LogWarning("「XinMod_" + Key + "_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

