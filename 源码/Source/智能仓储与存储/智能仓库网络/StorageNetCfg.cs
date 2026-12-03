using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 组合热键。支持 "RightControl"、"LeftAlt+N" 这类写法。
    /// 不用 Input.GetKeyDown(string)：那句对 "Alt+N" 这种组合会每帧抛
    /// "Input Key named: Alt+N is unknown"，必须拆成 GetKey(修饰) + GetKeyDown(主键)。
    /// </summary>
    internal sealed class KeyCombo
    {
        internal readonly KeyCode Modifier;
        internal readonly KeyCode Main;
        internal readonly bool Valid;
        internal readonly string Raw;

        private KeyCombo(string raw, KeyCode modifier, KeyCode main, bool valid)
        {
            Raw = raw ?? "";
            Modifier = modifier;
            Main = main;
            Valid = valid;
        }

        internal static readonly KeyCombo None = new KeyCombo("", KeyCode.None, KeyCode.None, false);

        internal static KeyCombo Parse(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return None;
            string text = raw.Trim();
            if (text.Length == 0) return None;
            KeyCode mod = KeyCode.None;
            string keyName = text;
            int plus = text.LastIndexOf('+');
            if (plus > 0 && plus < text.Length - 1)
            {
                string modName = text.Substring(0, plus).Trim();
                keyName = text.Substring(plus + 1).Trim();
                if (!TryParseKey(modName, out mod)) return new KeyCombo(raw, KeyCode.None, KeyCode.None, false);
            }
            KeyCode main;
            if (!TryParseKey(keyName, out main)) return new KeyCombo(raw, KeyCode.None, KeyCode.None, false);
            return new KeyCombo(raw, mod, main, true);
        }

        private static bool TryParseKey(string name, out KeyCode code)
        {
            code = KeyCode.None;
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.Trim();
            if (n.Equals("alt", StringComparison.OrdinalIgnoreCase)) { code = KeyCode.LeftAlt; return true; }
            if (n.Equals("ctrl", StringComparison.OrdinalIgnoreCase) || n.Equals("control", StringComparison.OrdinalIgnoreCase)) { code = KeyCode.LeftControl; return true; }
            if (n.Equals("shift", StringComparison.OrdinalIgnoreCase)) { code = KeyCode.LeftShift; return true; }
            try
            {
                code = (KeyCode)Enum.Parse(typeof(KeyCode), n, true);
                return code != KeyCode.None;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAlt(KeyCode k) { return k == KeyCode.LeftAlt || k == KeyCode.RightAlt; }
        private static bool IsCtrl(KeyCode k) { return k == KeyCode.LeftControl || k == KeyCode.RightControl; }
        private static bool IsShift(KeyCode k) { return k == KeyCode.LeftShift || k == KeyCode.RightShift; }

        /// <summary>本帧是否按下。每个热键每帧只应消费一次，调用方用 SnHotkeys 包裹。</summary>
        internal bool PressedDown()
        {
            if (!Valid) return false;
            if (!Input.GetKeyDown(Main)) return false;
            if (Modifier == KeyCode.None) return true;
            if (IsAlt(Modifier)) return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (IsCtrl(Modifier)) return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (IsShift(Modifier)) return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return Input.GetKey(Modifier);
        }
    }

    /// <summary>
    /// 仓库网络配置。Config\1_storage_net.xml 由本 DLL 自己读（不是 XPath 补丁，
    /// 与本模组 8_bank.xml / 5_turret_tuner.xml 同一惯例）。
    /// 改完重启生效；UI 里改热键会立即回写本文件。
    /// </summary>
    internal static class SnCfg
    {
        internal const string Version = "1.2.32";
        internal const string CfgRelPath = "Config\\1_storage_net.xml";

        internal static string ModPath = "";
        internal static string CfgPath = "";

        // 运行参数
        /// <summary>总开关（v1.0.1 新增）：Hub 控制中心「功能开关」页第一个开关。
        /// 关掉后本功能的热键立即停止监听、倾倒/搜索/取出全部拒绝，只留只读提示。</summary>
        internal static bool Enabled = true;
        internal static KeyCombo DumpKey = KeyCombo.None;
        internal static string DumpKeyRaw = "LeftAlt+D";
        internal static bool IncludeToolbelt = false;
        internal static bool EnableWithdraw = true;
        internal static bool IncludeTeammateClaims = false;

        /// <summary>
        /// v1.2.19（Bug5）：一键全量倾倒时，是否把背包/工具带里的货币（原版商人货币，
        /// UL/原版均为 casinoCoin，经 TraderInfo.CurrencyItem 精确识别）自动存入银行（XinBank）。
        /// 默认 true。货币永远不会被倒进任何箱子；关掉此项后货币也只是原样留在背包。
        /// 银行 DLL 缺席时本项无效（货币留背包，不报错）。局部倾倒（「放入该类」）从不自动存款。
        /// </summary>
        internal static bool BankEnabled = true;

        /// <summary>
        /// 取出诊断日志（v1.2.1 新增，默认 **关**）。
        /// 开启后 SearchService.Withdraw 输出 [DIAG] 明细：进入状态、每个背包槽写入前后的回读、
        /// 以及一行固定格式汇总（含 readbackOk=k/n）。
        /// 正常游玩不必开 —— 真正的写入失败已有 PlayerSlots 的限流 WARN 覆盖。
        /// </summary>
        internal static bool EnableWithdrawDiag = false;

        // 运行期状态
        internal static bool Loaded = false;
        internal static bool ConfigBroken = false;

        internal static void Load(string modPath)
        {
            ModPath = modPath ?? "";
            CfgPath = string.IsNullOrEmpty(ModPath) ? "" : Path.Combine(ModPath, CfgRelPath);
            // 先落默认值，配置缺失/坏掉也有可用默认
            Enabled = true;
            DumpKeyRaw = "LeftAlt+D";
            IncludeToolbelt = false;
            EnableWithdraw = true;
            IncludeTeammateClaims = false;
            EnableWithdrawDiag = false;
            BankEnabled = true;
            ConfigBroken = false;

            if (string.IsNullOrEmpty(CfgPath) || !File.Exists(CfgPath))
            {
                SnLog.Warn("未找到配置 " + CfgRelPath + "，全部使用默认值");
                ApplyParsedKeys();
                Loaded = true;
                return;
            }

            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(ReadAllTextUtf8(CfgPath));
                XmlElement root = doc.DocumentElement;
                if (root == null) throw new Exception("配置根节点为空");

                Enabled = GetBool(root, "enabled", Enabled);
                DumpKeyRaw = GetStr(root, "dump_key", DumpKeyRaw);
                IncludeToolbelt = GetBool(root, "include_toolbelt", IncludeToolbelt);
                EnableWithdraw = GetBool(root, "enable_withdraw", EnableWithdraw);
                IncludeTeammateClaims = GetBool(root, "include_teammate_claims", IncludeTeammateClaims);
                EnableWithdrawDiag = GetBool(root, "withdraw_diag", EnableWithdrawDiag);
                BankEnabled = GetBool(root, "bank_enabled", BankEnabled);

                // v1.2.1：旧 cfg 不会自动补新键 —— 缺键按默认值跑，但要在加载日志里说清楚一次。
                if (FindChild(root, "withdraw_diag") == null)
                {
                    SnLog.Info("配置缺键 withdraw_diag，使用默认值 false"
                        + "（需要排查取出问题时在 " + CfgRelPath + " 里加 <withdraw_diag value=\"true\" />）");
                }
                if (FindChild(root, "bank_enabled") == null)
                {
                    SnLog.Info("配置缺键 bank_enabled，使用默认值 true"
                        + "（倾倒时货币自动存银行；不想要就在 " + CfgRelPath + " 里加 <bank_enabled value=\"false\" />）");
                }
            }
            catch (Exception e)
            {
                ConfigBroken = true;
                SnLog.Err("配置解析失败，改用默认值: " + e.Message);
            }

            ApplyParsedKeys();
            Loaded = true;
        }

        private static void ApplyParsedKeys()
        {
            DumpKey = KeyCombo.Parse(DumpKeyRaw);
            if (!DumpKey.Valid)
                SnLog.Warn("dump_key=\"" + DumpKeyRaw + "\" 不是合法键名，倾倒热键不可用");
            // v2.3.0 架构修订：本功能不再有独立的搜索窗热键 —— 搜索 UI 已并入
            // Hub 控制中心「仓库网络」页签，那里由 Hub 自己的面板热键 K 打开。
        }

        /// <summary>改键后回写配置文件（保留文件里的注释以外的结构：这里直接重写成规范格式）。</summary>
        internal static bool Save()
        {
            if (string.IsNullOrEmpty(CfgPath)) return false;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                sb.AppendLine("<!--");
                sb.AppendLine("    仓库网络 XinStorageNet v" + Version + " —— 配置文件");
                sb.AppendLine("    位置：Mods\\ZZZ_XinMod_UL\\Config\\1_storage_net.xml");
                sb.AppendLine("    作者：Xinyu莘禹");
                sb.AppendLine("");
                sb.AppendLine("    这不是 XPath 补丁，是 1_XinStorageNet.dll 自己读取的纯配置。");
                sb.AppendLine("    服务范围不在这里配置：它严格跟随玩家的土地征用保护区（LandClaimSize）。");
                sb.AppendLine("    改完存盘后重进世界生效；游戏内改键会立即回写本文件。");
                sb.AppendLine("-->");
                sb.AppendLine("<StorageNet>");
                sb.AppendLine();
                sb.AppendLine("\t<!-- 总开关。关闭后热键不再响应，倾倒/搜索/取出全部拒绝 -->");
                sb.AppendLine("\t<enabled value=\"" + (Enabled ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine("\t<!-- 一键倾倒热键。写法示例：LeftAlt+D / RightControl / F8 -->");
                sb.AppendLine("\t<dump_key value=\"" + Esc(DumpKeyRaw) + "\" />");
                sb.AppendLine();

                sb.AppendLine("\t<!-- 一键倾倒是否搬运工具带（默认 false：工具带是随身装备，不动） -->");
                sb.AppendLine("\t<include_toolbelt value=\"" + (IncludeToolbelt ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine("\t<!-- 搜索窗是否允许「取出」 -->");
                sb.AppendLine("\t<enable_withdraw value=\"" + (EnableWithdraw ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine("\t<!-- 是否把队友（ACL 友军）的领地也纳入服务范围。默认 false：只认自己的 LCB -->");
                sb.AppendLine("\t<include_teammate_claims value=\"" + (IncludeTeammateClaims ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine("\t<!-- 取出诊断日志（默认 false）。排查「物品取出后背包看不到」时改成 true -->");
                sb.AppendLine("\t<withdraw_diag value=\"" + (EnableWithdrawDiag ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine("\t<!-- v1.2.19：全量倾倒时把货币（casinoCoin）自动存入银行 XinBank。默认 true。");
                sb.AppendLine("\t     货币任何情况下都不会倒进箱子；false = 不自动存，货币原样留在背包。银行 DLL 缺席时此项无效。 -->");
                sb.AppendLine("\t<bank_enabled value=\"" + (BankEnabled ? "true" : "false") + "\" />");
                sb.AppendLine();
                sb.AppendLine();
                sb.AppendLine("</StorageNet>");
                File.WriteAllText(CfgPath, sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch (Exception e)
            {
                SnLog.Err("回写配置失败: " + e.Message);
                return false;
            }
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        internal static string ReadAllTextUtf8(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            return Encoding.UTF8.GetString(bytes);
        }

        private static XmlElement FindChild(XmlElement root, string name)
        {
            foreach (XmlNode n in root.ChildNodes)
            {
                var e = n as XmlElement;
                if (e != null && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return e;
            }
            return null;
        }

        private static string GetStr(XmlElement root, string name, string def)
        {
            XmlElement e = FindChild(root, name);
            if (e == null) return def;
            string v = e.GetAttribute("value");
            if (string.IsNullOrEmpty(v)) v = e.InnerText;
            return string.IsNullOrEmpty(v) ? def : v.Trim();
        }

        private static int GetInt(XmlElement root, string name, int def, int min, int max)
        {
            string s = GetStr(root, name, null);
            int v;
            if (s == null || !int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return def;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float GetFloat(XmlElement root, string name, float def, float min, float max)
        {
            string s = GetStr(root, name, null);
            float v;
            if (s == null || !float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return def;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static bool GetBool(XmlElement root, string name, bool def)
        {
            string s = GetStr(root, name, null);
            if (s == null) return def;
            s = s.Trim();
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1" || s.Equals("yes", StringComparison.OrdinalIgnoreCase)) return true;
            if (s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0" || s.Equals("no", StringComparison.OrdinalIgnoreCase)) return false;
            return def;
        }
    }
}
