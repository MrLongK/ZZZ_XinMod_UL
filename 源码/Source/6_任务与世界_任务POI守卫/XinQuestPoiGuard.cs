using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// ============================================================================
// ZZZ_XinMod_UL · 06-013 XinQuestPoiGuard v1.0.0
// 修「任务 POI 激活目标每秒空引用、且该目标永远无法初始化」。
//
// 反编译实证（DecompileCache\Assembly-CSharp.decompiled.cs）：
//   · ObjectivePOIBlockActivate.Update  :255906
//       if (!(Time.time > updateTime)) return;      // 每秒只跑一次
//       updateTime = Time.time + 1f;
//       if (neededCount != -1) return;              // setup 成功后就不再进
//       ... activateList = new List<Vector3i>();
//       QuestEventManager.Current.SetupActivateForMP(...)   // :255924
//       SetupActivationList(pos, activateList)              // 只有上一行不抛异常才会执行
//   · QuestEventManager.SetupActivateForMP  :263249（8 参 public）
//       第一行就 `GetPrefabFromWorldPos((int)prefabPos.x, (int)prefabPos.z)`，
//       下一行 `prefabFromWorldPos.prefab.size` —— prefabFromWorldPos 为 null 时立即空引用。
//   ⇒ POI 坐标失效（该处已无 prefab）时：SetupActivateForMP 抛 NullReference → SetupActivationList
//     不执行 → neededCount 保持 -1 → 下一秒再来一次 ⇒ 整局每秒一次异常，且该目标永远 setup 不了。
//
// 修法：在 SetupActivateForMP 前面加 Prefix。prefab 存在 ⇒ 放行原逻辑；prefab 不存在 ⇒ return false
//      （跳过原方法，不再抛异常）。跳过之后调用方手里的 activateList 是刚 new 的空列表，
//      原调用链的 SetupActivationList 会把它当成「需要激活 0 个方块」⇒ neededCount = 0 ⇒ 目标立即满足。
//      **这里绝不自己改 neededCount、也不在 return false 后手动调 SetupActivationList** —— 交给原调用链。
// ----------------------------------------------------------------------------
// DynamicPrefabDecorator.GetPrefabFromWorldPos(int x, int z) → PrefabInstance（:239313 public virtual）
// GameManager.GetDynamicPrefabDecorator() 返回 DynamicPrefabDecorator（:290984 起多个 override）
// ============================================================================

public class XinQuestPoiGuardInit : IModApi
{
    public const string Version = "1.1.0";
    internal const string Tag = "[XinQuestPoiGuard]";
    internal const string CfgName = "6_quest_poi_guard.cfg";

    static bool Enabled = true;
    static bool DebugLog = false;

    static bool Informed = false;         // 首次拦截行只打一次（SetupActivateForMP）
    static bool FetchInformed = false;    // 首次拦截行只打一次（SetupFetchForMP，v1.1.0）
    static bool ExceptionLogged = false;  // 异常只记一条

    // ========================================================================
    public void InitMod(Mod _modInstance)
    {
        try
        {
            string cfgPath = null;
            try { cfgPath = Path.Combine(_modInstance.Path, CfgName); }
            catch (Exception e) { Log.Warning(Tag + " 无法解析模组路径，使用内置默认配置：" + e.Message); }
            LoadConfig(cfgPath);

            MethodInfo m = AccessTools.Method(typeof(QuestEventManager), "SetupActivateForMP", new Type[]
            {
                typeof(int),          // entityID
                typeof(int),          // questCode
                typeof(string),       // completeEvent
                typeof(List<Vector3i>), // activateBlockList
                typeof(World),        // _world
                typeof(Vector3),      // prefabPos
                typeof(string),       // indexName
                typeof(int[])         // sharedWithList
            });
            if (m == null)
            {
                Log.Error(Tag + " 未找到 QuestEventManager.SetupActivateForMP(8 参)，未挂载");
                return;
            }

            Harmony h = new Harmony("zz.xin.questpoiguard");
            h.Patch(m, prefix: new HarmonyMethod(typeof(XinQuestPoiGuardInit).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static)));

            // v1.1.0：同一个病根的第二个方法 —— SetupFetchForMP（采集/搜刮容器任务）
            // 4 参，第 3 参是内嵌枚举 ObjectiveFetchFromContainer.FetchModeTypes，
            // 必须按「参数类型数组」定位（不能用字符串参数名匹配）。
            MethodInfo fetch = AccessTools.Method(typeof(QuestEventManager), "SetupFetchForMP", new Type[]
            {
                typeof(int),                                        // entityID
                typeof(Vector3),                                    // prefabPos
                typeof(ObjectiveFetchFromContainer.FetchModeTypes), // fetchMode（内嵌枚举）
                typeof(int[])                                       // sharedWithList
            });
            if (fetch == null)
            {
                Log.Error(Tag + " 未找到 QuestEventManager.SetupFetchForMP(4 参)，采集任务守卫未挂载（该目标仍会每秒空引用）");
            }
            else
            {
                h.Patch(fetch, prefix: new HarmonyMethod(typeof(XinQuestPoiGuardInit).GetMethod("FetchPrefix", BindingFlags.Public | BindingFlags.Static)));
            }

            if (!Enabled)
                Log.Warning(Tag + " 开启=false：补丁已挂载但一律放行原逻辑（等于关闭本修复）");

            Log.Out(Tag + " v" + Version + " 已加载：任务 POI 激活/采集目标空引用守卫"
                + "（开启=" + B(Enabled) + " / 调试日志=" + B(DebugLog) + "）；"
                + "当任务里的 POI 坐标已无 prefab 时跳过 SetupActivateForMP / SetupFetchForMP，"
                + "不再每秒空引用；激活目标按「0 个待激活方块」放行，采集目标按「无容器」放行");
        }
        catch (Exception e)
        {
            Log.Error(Tag + " 挂载失败：" + e);
        }
    }

    // ========================================================================
    // QuestEventManager.SetupActivateForMP Prefix
    //   参数按位置注入：__0=entityID __1=questCode __2=completeEvent __3=activateBlockList
    //                   __4=_world  __5=prefabPos  __6=indexName      __7=sharedWithList
    //   这里只用到 __1（任务码，日志用）与 __5（prefabPos，判定用）。
    // ========================================================================
    public static bool Prefix(int __1, Vector3 __5)
    {
        try
        {
            if (!Enabled) return true;

            // 取不到 decorator 时不干涉（宁可回到原版行为，也不把任务系统弄坏）
            GameManager gm = GameManager.Instance;
            if (gm == null) return true;
            DynamicPrefabDecorator dec = gm.GetDynamicPrefabDecorator();
            if (dec == null) return true;

            PrefabInstance pi = dec.GetPrefabFromWorldPos((int)__5.x, (int)__5.z);
            if (pi != null) return true;      // POI 还在 → 走原逻辑

            // POI 已失效：跳过原方法（否则下一行 prefabFromWorldPos.prefab.size 立即空引用）
            int qx = (int)__5.x;
            int qz = (int)__5.z;
            if (!Informed)
            {
                Informed = true;
                Log.Out(Tag + " 首次拦截：任务码 " + __1 + " 的 POI 坐标 (" + qx + ", " + qz
                    + ") 上已无 prefab；已跳过原方法，避免每秒空引用；"
                    + "该目标按「0 个待激活方块」放行（原调用链的 SetupActivationList 会把空列表算成 neededCount=0，目标立即满足）");
            }
            if (DebugLog)
                Log.Out(Tag + " 跳过 SetupActivateForMP：任务码 " + __1 + " 坐标 (" + qx + ", " + qz + ") 上无 prefab（本机可选日志）");
            return false;
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 守卫判定异常（已回退原版行为，不影响任务系统）：" + e.Message);
            }
            return true;
        }
    }

    // ========================================================================
    // v1.1.0：QuestEventManager.SetupFetchForMP Prefix —— 采集 / 搜刮容器任务的同一病根
    //   参数按位置注入：__0 = entityID、__1 = prefabPos（__2=fetchMode、__3=sharedWithList 不用）
    //   调用处 ObjectiveFetchFromContainer.GetPosition（AC:254649 附近）：
    //       if (IsServer) { if (SharedOwnerID == -1) { SetupFetchForMP(...); }  base.CurrentValue = 2; }
    //   原版抛异常 ⇒ CurrentValue = 2 那行执行不到 ⇒ 目标永远停在 UpdateStates.NeedSetup(0) ⇒ 每秒重试。
    //   我们 return false ⇒ 不抛异常 ⇒ CurrentValue = 2 得以执行 ⇒ 状态机进入 Update(2)，不再每秒重试。
    //
    //   ⚠ 语义边界（已核实状态机，务必保留）：跳过意味着 HandleContainerPositions 没执行 ⇒
    //     position / lootContainerPos 都没有被填充 ⇒ ObjectiveFetchFromContainer.UpdateState_Update
    //     不会在有效位置生成 fetchcontainer、Refresh() 也拿不到物品 ⇒ **该采集目标仍然无法完成**
    //     （原版在同样的失效 POI 下同样无法完成，而且还要每秒抛异常）。
    //     本修复只保证「不再每秒抛异常 + 不再刷屏」，绝不伪造容器位置、绝不改 CurrentValue。
    // ========================================================================
    public static bool FetchPrefix(int __0, Vector3 __1)
    {
        try
        {
            if (!Enabled) return true;

            GameManager gm = GameManager.Instance;
            if (gm == null) return true;
            DynamicPrefabDecorator dec = gm.GetDynamicPrefabDecorator();
            if (dec == null) return true;

            PrefabInstance pi = dec.GetPrefabFromWorldPos((int)__1.x, (int)__1.z);
            if (pi != null) return true;      // POI 还在 → 走原逻辑

            int qx = (int)__1.x;
            int qz = (int)__1.z;
            if (!FetchInformed)
            {
                FetchInformed = true;
                Log.Out(Tag + " 首次拦截（采集任务）：实体 id " + __0 + " 的 POI 坐标 (" + qx + ", " + qz
                    + ") 上已无 prefab；已跳过 SetupFetchForMP，避免每秒空引用；该采集目标按「无容器」放行"
                    + "（调用方的 CurrentValue=2 因此得以执行、不再每秒重试；但 POI 已失效时这个采集任务本身无法完成，与原版一致）");
            }
            if (DebugLog)
                Log.Out(Tag + " 跳过 SetupFetchForMP：实体 id " + __0 + " 坐标 (" + qx + ", " + qz + ") 上无 prefab（本机可选日志）");
            return false;
        }
        catch (Exception e)
        {
            if (!ExceptionLogged)
            {
                ExceptionLogged = true;
                Log.Warning(Tag + " 采集守卫判定异常（已回退原版行为）：" + e.Message);
            }
            return true;
        }
    }

    static string B(bool v) { return v ? "开" : "关"; }

    // ========================================================================
    // 配置
    // ========================================================================
    static void LoadConfig(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            if (!string.IsNullOrEmpty(path)) WriteDefaultConfig(path);
            return;
        }
        try
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Length == 0) continue;

                if (k == "开启") Enabled = ParseBool(v, true);
                else if (k == "调试日志") DebugLog = ParseBool(v, false);
            }
        }
        catch (Exception e)
        {
            Log.Warning(Tag + " 读取配置失败，使用默认值：" + e.Message);
        }
    }

    static bool ParseBool(string v, bool def)
    {
        if (string.IsNullOrEmpty(v)) return def;
        string s = v.Trim().ToLowerInvariant();
        if (s == "true" || s == "1" || s == "是" || s == "on" || s == "yes") return true;
        if (s == "false" || s == "0" || s == "否" || s == "off" || s == "no") return false;
        return def;
    }

    static void WriteDefaultConfig(string path)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# ZZZ_XinMod_UL · 任务 POI 激活目标空引用守卫（06-013 XinQuestPoiGuard）v" + Version + "\r\n");
            sb.Append("# 当任务里的 POI 坐标已经不存在 prefab 时，原版 SetupActivateForMP 会每秒抛一次空引用，\r\n");
            sb.Append("# 而且这个激活目标永远初始化不了（任务卡在「激活方块」类目标上）。\r\n");
            sb.Append("# 本插件把这种失效坐标的调用跳过，让该目标按「0 个待激活方块」立即满足。\r\n");
            sb.Append("\r\n");
            sb.Append("# true=启用（false=一律放行原逻辑，等于关闭本修复）\r\n");
            sb.Append("开启=true\r\n");
            sb.Append("# true=每次拦截打一行活动日志（排查用；日常建议 false，只保留首次拦截行）\r\n");
            sb.Append("调试日志=false\r\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            Log.Out(Tag + " 未找到配置文件，已写出默认配置：" + CfgName);
        }
        catch (Exception e)
        {
            Log.Warning(Tag + " 写出默认配置失败：" + e.Message);
        }
    }
}
