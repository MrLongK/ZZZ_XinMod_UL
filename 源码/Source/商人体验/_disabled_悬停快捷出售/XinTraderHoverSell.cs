using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

public class XinTraderHoverSellInit : IModApi
{
    public const string Version = "1.0.1";

    static bool enabled = true;
    static bool needAlt = true;
    static bool needCtrl = false;
    static bool needShift = false;
    static KeyCode keyCode = KeyCode.A;
    static bool informed = false;
    static string cfgPath = "";

    public void InitMod(Mod _modInstance)
    {
        try
        {
            cfgPath = Path.Combine(_modInstance.Path, "3_trader_hoversell.cfg");
            LoadConfig();
            var m = AccessTools.Method(typeof(XUiC_ItemInfoWindow), "Update", new Type[] { typeof(float) });
            if (m == null)
            {
                XinLog.Err("未找到 XUiC_ItemInfoWindow.Update(float)，未挂载");
                return;
            }
            var h = new Harmony("XinTraderHoverSell");
            h.Patch(m, postfix: new HarmonyMethod(typeof(XinTraderHoverSellInit).GetMethod("Postfix")));
            // 关键：按住 Alt 时吞掉原版出售入口的“长按重复”，否则鼠标扫过谁就卖谁
            var sell = AccessTools.Method(typeof(ItemActionEntrySell), "OnActivated", Type.EmptyTypes);
            if (sell == null)
            {
                XinLog.Warn("未找到 ItemActionEntrySell.OnActivated，长按抑制未生效");
            }
            else
            {
                h.Patch(sell, prefix: new HarmonyMethod(typeof(XinTraderHoverSellInit).GetMethod("SellPrefix")));
            }
            XinLog.Info("v" + Version + " 已挂载：商人界面内按 " + KeyName() + " 直接出售鼠标所指的物品（界面外不触发）");
        }
        catch (Exception e)
        {
            XinLog.Err("挂载失败: " + e);
        }
    }

    static string KeyName()
    {
        string s = "";
        if (needCtrl) s += "Ctrl+";
        if (needAlt) s += "Alt+";
        if (needShift) s += "Shift+";
        return s + keyCode.ToString();
    }

    static void LoadConfig()
    {
        try
        {
            if (!File.Exists(cfgPath))
            {
                File.WriteAllText(cfgPath,
                    "# ZZZ_XinMod_UL / 商人悬停快捷出售 配置 —— 改完重启游戏生效\r\n" +
                    "# 只在「商人交易界面打开时」触发；其他界面/场景按下同一组合键不会有任何动作。\r\n" +
                    "开启=true\r\n" +
                    "出售热键=Alt+A\r\n");
                return;
            }
            foreach (string raw in File.ReadAllLines(cfgPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k == "开启") enabled = v.ToLower() == "true" || v == "1";
                else if (k == "出售热键") ParseHotkey(v);
            }
        }
        catch (Exception e)
        {
            XinLog.Warn("读取配置失败，用默认 Alt+A: " + e.Message);
        }
    }

    static void ParseHotkey(string v)
    {
        needAlt = needCtrl = needShift = false;
        string[] parts = v.Split('+');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i].Trim().ToLower();
            if (p == "alt") needAlt = true;
            else if (p == "ctrl" || p == "control") needCtrl = true;
            else if (p == "shift") needShift = true;
            else if (p.Length > 0)
            {
                string ks = char.ToUpper(p[0]) + p.Substring(1);
                try { keyCode = (KeyCode)Enum.Parse(typeof(KeyCode), ks, true); }
                catch { XinLog.Warn("无法解析主键 '" + p + "'，退回 A"); keyCode = KeyCode.A; }
            }
        }
    }

    static bool ModifierOk()
    {
        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        return alt == needAlt && ctrl == needCtrl && shift == needShift;
    }

    static bool selfCall = false;
    static float lastSellAt = -100f;

    /// <summary>按住 Alt 时吞掉原版出售入口（含长按重复触发，避免鼠标扫过谁就卖谁）；本插件自己调用时放行。</summary>
    public static bool SellPrefix()
    {
        if (selfCall) return true;
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) return false;
        return true;
    }

    public static void Postfix(XUiC_ItemInfoWindow __instance)
    {
        if (!enabled) return;
        try
        {
            if (!ModifierOk()) return;
            if (!Input.GetKeyDown(keyCode)) return;
            var xui = __instance.xui;
            if (xui == null || xui.Trader == null || xui.Trader.TraderEntity == null) return;
            var ctl = __instance.selectedItemStack;
            if (ctl == null) return;
            var st = ctl.itemStack;
            if (st == null || st.IsEmpty()) return;
            // 同一按键窗口内只允许一次出售（防止同一帧被多次调用）
            if (Time.realtimeSinceStartup - lastSellAt < 0.2f) return;
            var entry = new ItemActionEntrySell(ctl);
            entry.RefreshEnabled();
            if (!entry.Enabled)
            {
                XinLog.Info("该物品不可出售：" + st.itemValue.ItemClass.GetItemName());
                return;
            }
            lastSellAt = Time.realtimeSinceStartup;
            selfCall = true;
            try { entry.OnActivated(); }
            finally { selfCall = false; }
            if (!informed)
            {
                informed = true;
                XinLog.Info("已生效：首次悬停出售成功（" + st.itemValue.ItemClass.GetItemName() + " ×" + st.count + "）");
            }
        }
        catch (Exception e)
        {
            XinLog.Err("出售异常: " + e);
        }
    }
}
/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。</summary>
internal static class XinLog
{
    internal const string Key = "TRADERHOVER";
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
        Log.Warning("「XinMod_TRADERHOVER_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}

