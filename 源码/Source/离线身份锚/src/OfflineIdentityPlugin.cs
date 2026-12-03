// OfflineIdentityPlugin.cs -- 离线身份锚（XinOfflineIdentity）
// 目的：在禁用 EOS 跨平台（platform.cfg crossplatform=None）后，仍然把本地玩家身份
// 钉死为原来的跨平台 PUID，从而让存档文件名 / players.xml / 领地归属 / 锁与商店所有权
// 全部保持原样。依据（2026-11-10 反编译实证，Assembly-CSharp V2.6 b14）：
//   GameManager.getPersistentPlayerID(ClientInfo) => _cInfo?.InternalId ?? PlatformManager.InternalLocalUserIdentifier
//   PlatformManager.InternalLocalUserIdentifier  => CrossplatformPlatform?.User?.PlatformUserId ?? NativePlatform.User.PlatformUserId
//   UserIdentifierEos(string puid).CombinedString => "EOS_" + puid（与存档 Player\EOS_<puid>.ttp 同名）
// 只要把 getter 的返回值钉住，EOS 平台有没有初始化都不再影响身份。

using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Platform;
using Platform.EOS;

namespace XinOfflineIdentity
{
	[BepInPlugin("xin.offlineidentity", "离线身份锚 XinOfflineIdentity", "1.0.0")]
	public sealed class OfflineIdentityPlugin : BaseUnityPlugin
	{
		internal const string LogPrefix = "[离线身份锚] ";

		internal const string ModFolder = "ZZZ_XinMod_UL";

		internal const string ConfigFileName = "8_platform_offline.xml";

		internal static ManualLogSource Log;

		/// <summary>钉死后的本地玩家身份；null 表示不接管（走原版逻辑）。</summary>
		internal static PlatformUserIdentifierAbs Anchor;

		internal static string ConfiguredPuid = string.Empty;

		/// <summary>EOS PUID 的合法形态（见 UserIdentifierEos.puidMatcher）。</summary>
		private static readonly Regex PuidMatcher = new Regex("^[0-9a-fA-F]{8,32}$", RegexOptions.Compiled);


		private static bool s_reported;

		private void Awake()
		{
			Log = base.Logger;
			try
			{
				string gameRoot = AppDomain.CurrentDomain.BaseDirectory;
				string cfgPath = Path.Combine(gameRoot, "Mods", ModFolder, "Config", ConfigFileName);
				ReadConfig(cfgPath);
				if (Anchor == null && !string.IsNullOrEmpty(ConfiguredPuid))
				{
					Anchor = new UserIdentifierEos(ConfiguredPuid);
				}
				if (Anchor != null)
				{
					Harmony harmony = new Harmony("xin.offlineidentity");
					harmony.PatchAll(typeof(OfflineIdentityPlugin).Assembly);
					Log.LogInfo(LogPrefix + "v1.0.0 已加载：本地身份锚定 = " + Anchor.CombinedString + "（配置 " + cfgPath + "）");
				}
				else
				{
					Log.LogWarning(LogPrefix + "未锚定身份（配置缺失或 puid 为空），本次走游戏原生平台逻辑。配置：" + cfgPath);
				}
			}
			catch (Exception e)
			{
				Anchor = null;
				Log.LogError(LogPrefix + "初始化失败，已退回游戏原生平台逻辑：" + e.Message);
				Log.LogError(e.ToString());
			}
		}

		private static void ReadConfig(string _path)
		{
			if (!File.Exists(_path))
			{
				WriteDefaultConfig(_path);
				return;
			}
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.Load(_path);
			XmlElement documentElement = xmlDocument.DocumentElement;
			if (documentElement == null)
			{
				throw new XmlException("配置文件没有根节点：" + _path);
			}
			string attribute = documentElement.GetAttribute("enabled");
			if (attribute == "false" || attribute == "0")
			{
				Log.LogWarning(LogPrefix + "配置 enabled=false，不锚定身份。");
				return;
			}
			string attribute2 = documentElement.GetAttribute("puid").Trim();
			if (!string.IsNullOrEmpty(attribute2) && !PuidMatcher.IsMatch(attribute2))
			{
				throw new FormatException("puid 不是合法的 EOS PUID（应为 8~32 位十六进制）：" + attribute2);
			}
			ConfiguredPuid = attribute2;
		}

		private static void WriteDefaultConfig(string _path)
		{
			string directoryName = Path.GetDirectoryName(_path);
			if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string value = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<!-- 离线身份锚配置。puid 留空 = 不接管身份（走游戏原生逻辑）。 -->\r\n<offlineIdentity enabled=\"true\" puid=\"\" />\r\n";
			File.WriteAllText(_path, value);
			Log.LogWarning(LogPrefix + "未找到配置，已写出模板：" + _path + "（请在 puid 里填原来的 EOS PUID）");
		}

		/// <summary>首次真正接管时打一条“已生效”日志，之后不再刷屏。</summary>
		internal static void ReportOnce()
		{
			if (!s_reported)
			{
				s_reported = true;
				Log.LogInfo(LogPrefix + "已生效：本地玩家身份固定为 " + Anchor.CombinedString + "，EOS 在线平台不参与身份判定。");
			}
		}
	}

	/// <summary>把 PlatformManager.InternalLocalUserIdentifier 的返回值钉死。</summary>
	[HarmonyPatch(typeof(PlatformManager), "get_InternalLocalUserIdentifier")]
	internal static class Patch_InternalLocalUserIdentifier
	{
		private static bool Prefix(ref PlatformUserIdentifierAbs __result)
		{
			PlatformUserIdentifierAbs anchor = OfflineIdentityPlugin.Anchor;
			if (anchor == null)
			{
				return true;
			}
			OfflineIdentityPlugin.ReportOnce();
			__result = anchor;
			return false;
		}
	}
}
