using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;

public class XinSaveMetaGuardInit : IModApi
{
    public const string Version = "1.1.0";

    static readonly HashSet<string> warnedKeys = new HashSet<string>();
    static bool snapshotLogged = false;

    public void InitMod(Mod _modInstance)
    {
        int n = 0;
        try
        {
            var h = new Harmony("XinSaveMetaGuard");
            n += Patch(h, typeof(ItemValue), "SetMetadata", new Type[] { typeof(string), typeof(TypedMetadataValue) }, "PrefixTmv");
            n += Patch(h, typeof(ItemValue), "SetMetadata", new Type[] { typeof(string), typeof(object), typeof(TypedMetadataValue.TypeTag) }, "PrefixObjTag");
            n += Patch(h, typeof(ItemValue), "SetMetadata", new Type[] { typeof(string), typeof(object), typeof(string) }, "PrefixObjStr");
            n += Patch(h, typeof(PlayerDataFile), "Load", new Type[] { typeof(string), typeof(string) }, "PrefixLoad");
            XinLog.Info("v" + Version + " 已挂载：" + n + "/4 处钩子（metadata 判空×3 + 读档前 .ttp 快照×1）");
            if (n < 4) XinLog.Warn("有钩子未命中，功能可能不完整（请看上面的 Error 行）");
        }
        catch (Exception e)
        {
            XinLog.Err("挂载失败: " + e);
        }
    }

    static int Patch(Harmony h, Type t, string name, Type[] args, string prefixName)
    {
        try
        {
            var m = AccessTools.Method(t, name, args);
            if (m == null)
            {
                XinLog.Err("未找到 " + t.Name + "." + name + "(" + args.Length + " 参)");
                return 0;
            }
            h.Patch(m, prefix: new HarmonyMethod(typeof(XinSaveMetaGuardInit).GetMethod(prefixName)));
            return 1;
        }
        catch (Exception e)
        {
            XinLog.Err("打补丁失败 " + name + ": " + e.Message);
            return 0;
        }
    }

    static void WarnOnce(string key, string itemName, string what)
    {
        string k = key + "|" + itemName;
        if (warnedKeys.Add(k))
            XinLog.Warn("已生效：跳过 " + what + " metadata 键 '" + key + "'（物品 " + itemName + "），继续加载存档");
    }

    static string ItemName(ItemValue iv)
    {
        try { if (iv != null && iv.ItemClass != null) return iv.ItemClass.Name; } catch { }
        return "?";
    }

    /// <summary>Metadata 里已有该键但值为 null：先清掉，避免后面的 value.SetValue 空引用。</summary>
    static bool CleanNullEntry(ItemValue iv, string key)
    {
        try
        {
            if (iv != null && iv.Metadata != null && iv.Metadata.ContainsKey(key) && iv.Metadata[key] == null)
            {
                iv.Metadata.Remove(key);
                WarnOnce(key, ItemName(iv), "值为空");
                return true;
            }
        }
        catch { }
        return false;
    }

    public static bool PrefixTmv(ItemValue __instance, string key, TypedMetadataValue tmv)
    {
        CleanNullEntry(__instance, key);
        if (tmv != null) return true;
        WarnOnce(key, ItemName(__instance), "读不出");
        return false;
    }

    public static bool PrefixObjTag(ItemValue __instance, string key, object value, TypedMetadataValue.TypeTag typeTag)
    {
        CleanNullEntry(__instance, key);
        if (value != null) return true;
        WarnOnce(key, ItemName(__instance), "空值");
        return false;
    }

    public static bool PrefixObjStr(ItemValue __instance, string key, object value, string typeTag)
    {
        CleanNullEntry(__instance, key);
        if (value != null) return true;
        WarnOnce(key, ItemName(__instance), "空值");
        return false;
    }

    /// <summary>读档前把 Player\&lt;id&gt;.ttp 快照一份，保存最近 5 份。坏档被新人物覆盖后可从这里捞回。</summary>
    public static void PrefixLoad(string _dir, string _playerName)
    {
        try
        {
            string ttp = _dir + "/" + _playerName + ".ttp";
            if (!File.Exists(ttp)) return;
            string saveDir = Path.GetDirectoryName(_dir.TrimEnd('/', '\\'));
            string root = Path.Combine(saveDir, "_ttp_preload");
            Directory.CreateDirectory(root);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string dst = Path.Combine(root, _playerName + "_" + stamp + ".ttp");
            File.Copy(ttp, dst, true);
            string meta = ttp + ".meta";
            if (File.Exists(meta)) File.Copy(meta, dst + ".meta", true);
            string[] files = Directory.GetFiles(root, _playerName + "_*.ttp");
            Array.Sort(files);
            for (int i = 0; i < files.Length - 5; i++)
            {
                try { File.Delete(files[i]); } catch { }
                try { if (File.Exists(files[i] + ".meta")) File.Delete(files[i] + ".meta"); } catch { }
            }
            if (!snapshotLogged)
            {
                snapshotLogged = true;
                XinLog.Info("已生效：读档前已快照 .ttp（" + Path.GetFileName(dst) + "，保留最近 5 份于 _ttp_preload）");
            }
        }
        catch (Exception e)
        {
            XinLog.Warn(".ttp 快照失败（不影响读档）: " + e.Message);
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "SAVEMETAGUARD";
    internal const string FallbackVersion = "2.14.0";
    private static string s_prefix;

    internal static string Prefix
    {
        get
        {
            if (s_prefix != null) return s_prefix;
            s_prefix = "「XinMod_" + Key + "_V" + ResolveVersion() + "」";
            return s_prefix;
        }
    }

    internal static void Info(string msg) { Log.Out(Prefix + msg); }
    internal static void Warn(string msg) { Log.Warning(Prefix + msg); }
    internal static void Err(string msg) { Log.Error(Prefix + msg); }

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
        Log.Warning("「XinMod_SAVEMETAGUARD_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

