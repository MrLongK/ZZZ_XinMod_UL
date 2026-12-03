using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace XinCompass
{
    /// <summary>
    /// 矿脉指南针 · 插件入口（原生 7DTD Mod 写法，DLL 放 mod 根目录）。
    ///
    /// 当前版本 v1.0.0 只做「扫描内核 + 控制台命令」：
    ///   控制台 `ore iron` 之类 → 分帧扫描最近矿方块 → 日志输出坐标/距离/方向。
    /// 下一步（新会话继续）：IMGUI 选矿窗口（E 键）→ 指针实时转向 → 去掉左键扔出。
    ///
    /// 编译环境见交接文档第六节；本目录 build.ps1 已封装。
    /// </summary>
    public class XinCompassMod : IModApi
    {
        public const string Version = "1.4.7";
        const string HarmonyId = "XinMod.XinCompass";

        public void InitMod(Mod _modInstance)
        {
            XinLog.Info(" 矿脉指南针 v" + Version + " —— 插件加载（选矿界面 + 扫描内核 + 指针转向；v1.4.7：过渡帧已投影到盘面（b = ProjectOnPlane(blended, n)）、长轴探测折算节点旋转（世界→needle 本地方向）、补一条稳定后残差日志，Reset 可重新取证；上一版：指针转向轴改为显式重映射（LookRotation 后的局部轴随 NeedleAxis 自动探测），兜底不再换平面，法线优先取 shell_Compass，可在运行期用 `ore axis x|y|z` 切换）");
            XinLog.Info(" 指针转向 · 指向轴 = " + CompassNeedle.NeedleAxis.ToString() + "（自动探测，未进游戏前为 +Z 回退值；`ore axis x|y|z` 可现场切换）");
            CompassSelfTest.Run(_modInstance);
            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                harmony.PatchAll(Assembly.GetExecutingAssembly());
                XinLog.Info(" Harmony 补丁已应用（每帧驱动扫描）");

                // v1.4.0：开/关热键登记进控制中心 Hub 热键表（默认 LeftAlt+E，可在 Hub 里改键）。
                // 登记成功 ⇒ 判键权交给 HubKeys.PollAll（Config\2_hub_hotkeys.xml）；
                // Hub 缺席 ⇒ 退回内置默认键自判，功能不受影响。E 不再直接开关。
                CompassGui.RegisterWithHub();
            }
            catch (Exception e)
            {
                XinLog.Err(" Harmony 应用失败：" + e.Message);
            }
        }
    }

    /// <summary>每帧驱动：扫描推进 + 热键检测（GameManager.Update 是 MonoBehaviour 的 Update，Harmony 可按名挂）。
    /// v1.4.0 起热键由控制中心 Hub 统一驱动，TickKey 只在 Hub 缺席时降级自判。</summary>
    [HarmonyPatch(typeof(GameManager), "Update")]
    internal static class Patch_XinCompassTick
    {
        static bool _inWorldProbed;

        static void Postfix()
        {
            try
            {
                if (!_inWorldProbed && GameManager.Instance != null && GameManager.Instance.World != null)
                {
                    _inWorldProbed = true;
                    CompassSelfTest.RunInWorld();
                }
            }
            catch { }

            try { CompassScan.Tick(); } catch { }
            try { CompassGui.TickKey(); } catch { }
        }
    }

    /// <summary>控制台命令（引擎会自动发现 ConsoleCmdAbstract 子类，与 CorpseCleanup 同法）。</summary>
    public class ConsoleCmdOre : ConsoleCmdAbstract
    {
        public override string[] getCommands() { return new string[] { "ore", "xinore" }; }

        public override string getDescription() { return "矿脉指南针：扫描最近的矿脉（iron/lead/coal/nitrate/oil/titanium）"; }

        public override string getHelp()
        {
            return "ore <矿种>   扫描最近的该类矿方块，输出坐标/距离/方向\n"
                + "             矿种：iron(铁) lead(铅) coal(煤) nitrate(硝酸钾) oil(油页岩) titanium(钛)\n"
                + "ore gui      打开选矿界面（等于手持指南针按热键，默认 LeftAlt+E，可在控制中心改键）\n"
                + "ore stop     取消正在进行的扫描\n"
                + "ore status   查看扫描进度 + 手持/目标诊断\n"
                + "ore needle <度数>  指针角度的固定偏移（方向反了就填 180）\n"
                + "ore axis x|y|z      指针模型的「指向轴」（默认运行期自动探测；看不到针就换一个轴）";
        }

        static void DiagPlayer(EntityPlayerLocal player)
        {
            try
            {
                string item = (player.inventory != null && player.inventory.holdingItem != null)
                    ? player.inventory.holdingItem.GetItemName() : "<空手>";
                XinLog.Info("诊断 · 手持 = " + item
                    + " / 选定矿 = " + (CompassScan.CurrentOre == null ? "<未选>" : CompassScan.CurrentOre)
                    + " / 有目标 = " + CompassScan.HasTarget
                    + (CompassScan.HasTarget
                        ? "（" + CompassScan.TargetChinese + " " + Mathf.Round(CompassScan.TargetDist) + " 米 " + CompassScan.DirName(CompassScan.TargetDir) + "）"
                        : "")
                    + " / 指针偏移 = " + CompassNeedle.OffsetDeg + "°");
            }
            catch (Exception e)
            {
                XinLog.Warn("诊断异常：" + e.Message);
            }
        }

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            try
            {
                World world = GameManager.Instance != null ? GameManager.Instance.World : null;
                if (world == null) { XinLog.Info("世界未加载"); return; }
                EntityPlayerLocal player = world.GetPrimaryPlayer();
                if (player == null) { XinLog.Info("找不到本地玩家"); return; }

                string cmd = (_params == null || _params.Count == 0) ? "" : _params[0].ToLowerInvariant();
                if (cmd == "stop") { CompassScan.Cancel(); return; }
                if (cmd == "status") { CompassScan.LogStatus(); DiagPlayer(player); return; }
                if (cmd == "gui") { CompassGui.Open(player); return; }
                if (cmd == "needle")
                {
                    if (_params.Count >= 2)
                    {
                        float d;
                        if (float.TryParse(_params[1], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out d))
                        {
                            CompassNeedle.OffsetDeg = d;
                            XinLog.Info("指针角度偏移已设为 " + d + "°（方向反了就给 180，偏一点就微调）");
                        }
                        else XinLog.Info("用法：ore needle <度数>，例如 ore needle 180");
                        return;
                    }
                    XinLog.Info("当前指针角度偏移 = " + CompassNeedle.OffsetDeg + "°");
                    return;
                }
                if (cmd == "axis")
                {
                    if (_params.Count >= 2)
                    {
                        string ax = _params[1].Trim().ToLowerInvariant();
                        if (ax == "x") CompassNeedle.NeedleAxis = Vector3.right;
                        else if (ax == "y") CompassNeedle.NeedleAxis = Vector3.up;
                        else if (ax == "z") CompassNeedle.NeedleAxis = Vector3.forward;
                        else { XinLog.Info("用法：ore axis x|y|z，例如 ore axis y"); return; }
                        XinLog.Info("指针指向轴已设为 " + CompassNeedle.NeedleAxis.ToString() + "（下一帧起生效，不用重编）");
                        return;
                    }
                    XinLog.Info("当前指针指向轴 = " + CompassNeedle.NeedleAxis.ToString());
                    return;
                }
                if (cmd == "") { Log.Out(getHelp()); return; }
                CompassScan.Request(world, player, cmd);
            }
            catch (Exception e)
            {
                XinLog.Warn("ore 命令异常：" + e.Message);
            }
        }
    }

/// <summary>统一日志前缀「XinMod_&lt;KEY&gt;_V&lt;模组版本&gt;」+ 正文；版本取模组 ModInfo&lt;Version&gt;（懒加载三级兜底）。
/// 放在本文件里（构建脚本虽按目录扫 *.cs，但保持与 AXE/Hub 同一处模板，便于对照）。</summary>
internal static class XinLog
{
    internal const string Key = "COMPASS";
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
        Log.Warning("「XinMod_" + Key + "_V0.0.0」版本读取失败，回退常量");
        return FallbackVersion;
    }
}
}
