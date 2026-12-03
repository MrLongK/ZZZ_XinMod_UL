using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// XinStorageNet 入口。DLL 放在模组根目录，由引擎原生 Mod API 加载（LoadAssemblies 只扫根目录）。
    /// 规范铁律：入口类必须 public + 实现 IModApi，否则启动日志报 "No ModAPI found in mod DLLs"，
    /// 补丁一条都不会执行。
    /// </summary>
    public class XinStorageNetInit : IModApi
    {
        public const string Version = "1.3.7";

        public void InitMod(Mod _modInstance)
        {
            SnLog.Info("XinStorageNet v" + Version + " 开始加载（仓库网络 · 服务范围绑定土地征用保护区）");

            // 配置
            try
            {
                SnCfg.Load(_modInstance != null ? _modInstance.Path : "");
                SnLog.Info("配置读取完成：dump_key=" + SnCfg.DumpKeyRaw
                    + " include_toolbelt=" + SnCfg.IncludeToolbelt
                    + " enable_withdraw=" + SnCfg.EnableWithdraw
                    + " include_teammate_claims=" + SnCfg.IncludeTeammateClaims
                    + " withdraw_diag=" + SnCfg.EnableWithdrawDiag
                    + " bank_enabled=" + SnCfg.BankEnabled);
            }
            catch (Exception e)
            {
                SnLog.Err("配置读取失败，回退内置默认值：" + e.Message);
            }

            // 分类映射表（v1.2.0）：Config\1_storage_net_mapping.csv + Config\1_storage_net_manual.csv。
            // 两张表都可能只有表头（数据还没产出）：0 条必须安静退化成纯 Accepts 判定，
            // 不抛异常、不报 ERR —— 所以这里除了兜异常之外不做任何「表不存在就失败」的假设。
            try
            {
                TagCatalog.LoadTables(SnCfg.ModPath);
            }
            catch (Exception e)
            {
                SnLog.Err("分类映射表加载失败（退回 Accepts 兜底，功能不受影响）：" + e.Message);
            }

            // 拼音表（v1.2.3）：Config\1_storage_net_pinyin.csv，供搜索框支持全拼与首字母简写。
            // 文件可能还不存在（数据由另一路产出）：缺失/空表必须安静退回中文子串匹配。
            try
            {
                SearchService.LoadPinyinTable(SnCfg.ModPath);
            }
            catch (Exception e)
            {
                SnLog.Info("拼音表加载异常（退回中文子串匹配，功能不受影响）：" + e.Message);
            }

            // IMGUI 宿主（搜索窗 / 标签选择器）
            try
            {
                StorageNetUi.EnsureHost();
            }
            catch (Exception e)
            {
                SnLog.Err("UI 宿主创建失败：" + e.Message);
            }

            // Harmony 补丁：战利品窗「网络」按钮
            // 逐个 PatchAll + 独立 try/catch：一处失配不影响另一处（规范铁律 P41）。
            Harmony harmony = new Harmony("ZZZ_XinMod_UL.XinStorageNet");
            int patched = 0;
            int failed = 0;

            try
            {
                harmony.PatchAll(typeof(Patch_LootWindow_SetChest));
                patched++;
                SnLog.Info("已挂载 XUiC_LootWindow.SetTileEntityChest 补丁（战利品窗「网络」按钮绑定）。");
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("SetTileEntityChest 补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            // Harmony 补丁：准星提示里常驻显示箱子标签（v1.0.3）
            // 挂 UL 的 XUiC_ULM_InteractionPrompt.Update(float)，反射取类型（不引用 UndeadLegacy.dll）。
            // 纯原版没有这个窗口，Install 内部只记一条日志就返回，不影响其它功能。
            try
            {
                CrosshairTagHud.Install(harmony);
                patched++;
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("准星标签补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            // ESC 优先级（v1.0.5）：下拉面板开着时 ESC 只收面板，不关箱子窗口
            // 游戏 ESC 走 NGuiAction("Menu") → windowManager.CloseAllOpenWindows()；
            // 拦这个无参重载就等于拦下 ESC 的关窗行为，面板没开时行为完全不变。
            try
            {
                harmony.PatchAll(typeof(Patch_SwallowEscOnDrop));
                patched++;
                SnLog.Info("已挂载 CloseAllOpenWindows 补丁（ESC 先收下拉面板）。");
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("ESC 拦截补丁挂载失败（ESC 会连箱子窗一起关）！");
                SnLog.Err(e.ToString());
            }

            // v1.1.15：照搬参照模组的注入路径
            // patch XUiC_ContainerStandardControls.Init，从 __instance.Parent（= content）
            // 里 GetChildById 找到按钮再绑事件。这是参考实现走通的那条路。
            try
            {
                harmony.PatchAll(typeof(Patch_ContainerControlsInit));
                patched++;
                SnLog.Info("已挂载 ContainerStandardControls.Init 补丁（按钮事件绑定）。");
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("ContainerStandardControls.Init 补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            // v1.1.33：容器窗 OnOpen 时按统一闸门收按钮显隐，挡住工作站/载具窗口（对照 SN 的 OnOpen 可见性补丁）
            try
            {
                harmony.PatchAll(typeof(Patch_ContainerControlsOpen));
                patched++;
                SnLog.Info("已挂载 ContainerStandardControls.OnOpen 补丁（非箱子窗口隐藏网络按钮）。");
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("ContainerStandardControls.OnOpen 补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            // Bug 9：玩家放置分配持久世代，拆除按坐标+世代匹配删除。独立于其它补丁失败隔离。
            try
            {
                int identityFailed;
                int identityOk = ChestIdentityPatches.Install(harmony, out identityFailed);
                if (identityFailed == 0)
                {
                    patched++;
                    SnLog.Info("箱体身份生命周期补丁已挂载（放置/旧档迁移；拆除清理由按世代惰性扫描负责）。");
                }
                else
                {
                    failed++;
                    SnLog.Err("箱体身份生命周期部分入口挂载失败：成功 " + identityOk + "，失败 " + identityFailed);
                }
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("箱体身份生命周期补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            // v1.3.0：方块升级 / 方块修理 / 工具修理 缺料时从仓库网络补差额（AutoPullPatches.cs）。
            // 独立 try/catch：这组补丁挂不上时，搜索/取出/箱体身份等既有功能必须照常可用。
            try
            {
                int pullFailed;
                string pullDetail;
                int pullOk = AutoPullPatches.Install(harmony, out pullFailed, out pullDetail);
                if (pullFailed == 0)
                {
                    patched++;
                    SnLog.Info("自动取料补丁已挂载（升级 " + pullOk + " 个挂载点：升级扣料 / 修理判定 / 修理扣料 / 工具修理按钮 / 工具修理取料）。");
                }
                else
                {
                    failed++;
                    SnLog.Err("自动取料补丁部分挂载失败：成功 " + pullOk + "，失败 " + pullFailed + "（" + pullDetail + "）");
                }
            }
            catch (Exception e)
            {
                failed++;
                SnLog.Err("自动取料补丁挂载失败！");
                SnLog.Err(e.ToString());
            }

            if (failed == 0)
            {
                SnLog.Info("v" + Version + " 加载完成（补丁 " + patched + "/" + (patched + failed) + "）。");
            }
            else
            {
                SnLog.Err("v" + Version + " 加载不完整（补丁 " + patched + "/" + (patched + failed) + "，失败 " + failed + "）。");
            }
        }

        /// <summary>
        /// 把两个热键注册进 Hub 控制中心的热键总线（HubKeys.RegisterExternal）。
        /// 为什么用反射而不是直接引用 2_Hub.dll：两个 DLL 各自独立加载，编译期互相引用会形成
        /// 循环依赖（Hub 也要通过 DLL 名索引本功能做开关/建面板）；而且 Hub 缺席时本功能
        /// 仍要能用 —— 反射失败就保持自带轮询，只记一条日志，不报错。
        /// 注册成功后置 HubDrivesHotkey=true，本 DLL 停止自己判键（避免双触发）。
        /// </summary>
        private static void RegisterWithHub()
        {
            try
            {
                Type t = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    t = asm.GetType("HubKeys", false);
                    if (t != null) break;
                }
                if (t == null)
                {
                    SnLog.Info("未找到 Hub 控制中心，热键由本 DLL 自行轮询。");
                    return;
                }
                MethodInfo reg = t.GetMethod("RegisterExternal", BindingFlags.Public | BindingFlags.Static);
                if (reg == null)
                {
                    SnLog.Warn("Hub 版本过旧（无 RegisterExternal），热键由本 DLL 自行轮询。");
                    return;
                }

                // 第 6 个参数 = 启用判定：Hub 关掉本功能后，PollAll 直接跳过这个键，
                // 不必再进回调里自己拦（任务书「关闭功能 = 立即停止监听」）。
                Func<bool> on = delegate { return SnCfg.Enabled; };

                // v2.3.0 架构修订：本功能只保留「快捷动作」这一个热键。
                // 搜索 UI 已并入 Hub「仓库网络」页签（面板热键 K 打开），不再单独注册热键。
                reg.Invoke(null, new object[]
                {
                    "storagenet.dump", "仓库网络 · 一键倾倒",
                    SnCfg.DumpKeyRaw, "XinStorageNet", (Action)StorageNetUi.DumpFromHotkey, on
                });

                StorageNetUi.HubDrivesHotkey = true;
                SnLog.Info("倾倒热键已交给 Hub 控制中心统一驱动（" + SnCfg.DumpKeyRaw
                    + "）；搜索 UI 在 Hub「仓库网络」页签。");
            }
            catch (Exception e)
            {
                SnLog.Warn("注册到 Hub 失败（改走自带轮询，不影响使用）：" + e.Message);
            }
        }

        
    }

    /// <summary>
    /// 战利品窗拿到箱子 TE 的时机（打开箱子必经此处）。
    /// 为什么挂 SetTileEntityChest 而不是 OnOpen：UL 的 XUiC_ULM_LootWindow 重写了 OnOpen，
    /// Harmony 不会自动跟到派生类的 override；而 SetTileEntityChest 它没有重写，
    /// 继承的就是 XUiC_LootWindow 这一个方法，补丁在 UL 与原版下都能命中。
    /// 该方法签名 (string _lootContainerName, ITileEntityLootable _te)，_te 为 null 时代表关窗。
    /// </summary>
    [HarmonyPatch(typeof(XUiC_LootWindow), "SetTileEntityChest")]
    internal static class Patch_LootWindow_SetChest
    {
        private static void Postfix(XUiC_LootWindow __instance, ITileEntityLootable _te)
        {
            try
            {
                StorageNetUi.OnLootWindowChest(__instance, _te);
            }
            catch (Exception e)
            {
                SnLog.Err("战利品窗补丁异常：" + e.Message);
            }
        }
    }
}
