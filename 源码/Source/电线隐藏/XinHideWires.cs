// XinHideWires - 隐藏电线外观，保留电力传输（纯视觉修补）
// 署名：Xinyu莘禹
// 依据：WireManager.cs:7 USE_FAST_WIRE_NODES=true -> FastWireNode.cs:395-405 SetVisible(bool)
//       是所有"设备间电线"显隐的唯一出口；电力图在 PowerManager/PowerItem，与线体 GameObject 无关。
// v1.0.3：新增主动刷新驱动（Update 状态翻转 + 池内节点整批同步）与状态翻转日志。
//   起因：v1.0.2 只被动改写 SetVisible 的结果，而"收回接线钳"这条路径是否再发 SetVisible
//   取决于 ItemClass.StopHolding（ItemClass.cs:1402-1413）-> ItemAction.StopHolding -> UL 前缀
//   （UndeadLegacy.utf8.cs:46390-46449）这条链；一旦这条链没把线体刷一遍，renderer 就停在
//   上一次的可见状态。改为插件自己按判据整批同步，不再依赖该链是否触发。
// v1.0.4：按节点 canHide 区分线体用途——canHide=false 的是继电器线/绊线（承担开关与触发功能），
//   永远保持可见；canHide=true 的普通电力线才按 ShouldHide() 隐藏。两处渲染开关都加同一道闸门。
// v1.0.5：判据改为"这条线会不会伤害实体"——线体上挂着 ElectricWireController（原版/UL 版名含
//   ElectricWireController，TileEntityPowered.cs:315、UndeadLegacy.utf8.cs:79033）即电网围栏线，会电人，
//   常显；挂着 TripWireController（TileEntityPowered.cs:331、UndeadLegacy.utf8.cs:79052）即绊线，按用户
//   裁决同样常显；都不挂的才是普通供电线，按 ShouldHide() 处理。分类带缓存，节点回池后由当帧组件覆盖。
using BepInEx;
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace XinHideWires
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class XinHideWiresPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.xinhidewires";
        public const string PluginName = "XinHideWires";
        public const string PluginVersion = "1.0.7";

        internal static ConfigEntry<string> HideMode;
        internal static ManualLogSource Log;
        internal static bool FirstHideLogged;
        internal static bool FirstDamagingLogged;
        internal static bool FirstTriggerLogged;
        internal static int HiddenCount;
        internal static int DamagingCount;
        internal static int TriggerCount;

        private Harmony harmony;

        private static int lastHideState = -1;      // -1 未初始化 / 0 显示 / 1 隐藏
        private static ItemClass cachedItemClass;
        private static bool cachedIsWireTool;
        private static UnityEngine.Transform cachedWireRoot;
        private static FastWireNode[] cachedWireNodes;

        // 线体分类：0 未知 / 1 电网围栏线（会电人）/ 2 绊线 / 3 普通供电线 / 4 端点判不出（按普通线处理）。
        // 缓存值挂控制器实例做校验（见 wireKinds 声明），节点回池复用后旧控制器被 DestroyImmediate，
        // 新控制器是另一个实例 ⇒ 缓存失配并重算，不会把旧分类套到新线。
        internal const byte WireKindUnknown = 0;
        internal const byte WireKindDamaging = 1;
        internal const byte WireKindTrigger = 2;
        internal const byte WireKindPlain = 3;
        // 4 = 挂着 ElectricWireController 但端点凑不成"两端都是围栏继电器"（含围栏↔继电器这类无伤害连接、
        // 端点还没填的刚挂帧、反射失败）。闸门里按普通线处理（该隐藏就隐藏），日志里与纯 plain 区分开。
        internal const byte WireKindUnsure = 4;   // 挂着 ElectricWireController 但端点判不出围栏对；不当作伤害线
        internal static bool FirstEndpointUnsureLogged;   // 插件侧字段，端点判不出时只报一次

        // v1.0.7：缓存存"控制器组件实例 + 分类"，命中时 ReferenceEquals 校验。节点回池复用后
        // 旧控制器被 DestroyImmediate、新控制器是另一个实例，缓存自然失配（WireManager.cs:93-102
        // 与 FastWireNode.Reset(:412-417) 都不清本插件的表，只能靠自己校验）。
        private struct KindCache
        {
            internal UnityEngine.Component Controller;
            internal byte Kind;
        }

        private static readonly Dictionary<FastWireNode, KindCache> wireKinds =
            new Dictionary<FastWireNode, KindCache>();

        private void Awake()
        {
            Log = Logger;
            HideMode = Config.Bind(
                "General",
                "HideMode",
                "WhenNotWiring",
                "WhenNotWiring (default) = ordinary power wires are drawn only while the wire tool is the held item; hidden otherwise. Wires that can hurt or trigger entities are always visible: fence-to-fence electric wires (both ends are ElectricWireRelay) and tripwires. Fence-to-relay links carry no shock and follow the ordinary rule. Always = ordinary wires never drawn (fence and tripwire still visible). Fence wires: vanilla fence wires have no IsLive, so they stay visible even when unpowered; UL fence wires (ULM_ElectricWireController.IsLive = either end bs.meta==2) are hidden when unpowered. Visual only, gameplay unaffected.");
            harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(FastWireNodeSetVisiblePatch));
            Logger.LogInfo("[XinHideWires] v" + PluginVersion + " loaded; classification=damaging(fence-to-fence electric relay, both ends powered)/trigger(tripwire)/plain(no shock); mode=" + HideMode.Value +
                "; visual-only patch on FastWireNode.SetVisible + active refresh driver, power graph untouched." +
                " Vanilla fence wires have no IsLive -> visible even when unpowered; UL fence wires use IsLive (either end meta==2) -> hidden when unpowered.");
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }

        // 每帧只做一次状态比较；判据变化时整批同步一次渲染开关（有状态翻转日志）。
        private void Update()
        {
            RefreshWires(force: false);
        }

        internal static bool ShouldHide()
        {
            string mode = (HideMode != null) ? HideMode.Value : "Always";
            if (string.Equals(mode, "WhenNotWiring", System.StringComparison.OrdinalIgnoreCase))
            {
                return !IsHoldingConnectPowerTool();
            }
            return true;
        }

        // 判据：本地玩家手持接线工具（原版 ItemActionConnectPower / UL ItemActionULP_ConnectPower）。
        // 不使用 WireManager.WiresShowing：UL 的 ToggleAllWirePulse 前缀把它设为 ULM_Settings.ShowElectricalWires
        // （默认 true），恒为 true，不能代表"玩家是否正在接线"。用类型名匹配 UL 版本，避免引用 UL 程序集。
        private static bool IsHoldingConnectPowerTool()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return false;
            }
            World world = gameManager.World;
            if (world == null)
            {
                return false;
            }
            EntityPlayerLocal player = world.GetPrimaryPlayer();
            if (player == null)
            {
                return false;
            }
            Inventory inventory = player.inventory;
            if (inventory == null)
            {
                return false;
            }
            ItemClass holdingItem = inventory.holdingItem;
            if (holdingItem == null || holdingItem.Actions == null)
            {
                return false;
            }
            if (ReferenceEquals(holdingItem, cachedItemClass))
            {
                return cachedIsWireTool;
            }
            bool isWireTool = false;
            ItemAction[] actions = holdingItem.Actions;
            for (int i = 0; i < actions.Length; i++)
            {
                ItemAction action = actions[i];
                if (action == null)
                {
                    continue;
                }
                if (action is ItemActionConnectPower)
                {
                    isWireTool = true;
                    break;
                }
                System.Type actionType = action.GetType();
                string typeName = actionType.Name;
                if (typeName != null && typeName.Contains("ConnectPower"))
                {
                    isWireTool = true;
                    break;
                }
            }
            cachedItemClass = holdingItem;
            cachedIsWireTool = isWireTool;
            return isWireTool;
        }

        // force=true 时无视状态比较直接同步（用于兜住"判据没变、但某个渲染器被重新打开"的情况）。
        internal static void RefreshWires(bool force)
        {
            bool hide = ShouldHide();
            int state = hide ? 1 : 0;
            if (!force && state == lastHideState)
            {
                return;
            }
            lastHideState = state;
            if (Log != null)
            {
                Log.LogInfo("[XinHideWires] hide state -> " + (hide ? "hidden" : "shown") +
                    "; holding=" + HeldItemName() + "; mode=" + ((HideMode != null) ? HideMode.Value : "Always"));
            }
            FastWireNode[] nodes = GetWireNodes();
            if (nodes == null)
            {
                return;
            }
            for (int i = 0; i < nodes.Length; i++)
            {
                FastWireNode node = nodes[i];
                if (node == null)
                {
                    continue;
                }
                UnityEngine.MeshRenderer renderer = node.meshRenderer;
                if (renderer == null)
                {
                    continue;
                }
                // 池里的空闲节点在 ReturnToPool（WireManager.cs:93-101）里没有 Reset canHide，
                // 会带着上一条线的值；用 canHide=false 当"有功能"判据会把空闲节点也算进去。故以分类为准。
                byte kind = ClassifyWire(node);
                if (kind == WireKindDamaging)
                {
                    // 电网围栏线：挂着 ElectricWireController（会电人），常显；只恢复网格渲染，不断电、不改 GameObject。
                    renderer.enabled = true;
                    NoteDamaging(node);
                    continue;
                }
                if (kind == WireKindTrigger)
                {
                    // 绊线：挂着 TripWireController（触发开关），按用户裁决常显。
                    renderer.enabled = true;
                    NoteTrigger(node);
                    continue;
                }
                if (kind == WireKindUnsure)
                {
                    NoteEndpointsUnreadable(node);   // 端点读不出：按普通线处理，只报一次
                }
                bool wasEnabled = renderer.enabled;
                renderer.enabled = !hide;   // 双向同步：只动 MeshRenderer.enabled，不 SetActive(false)、不 Destroy
                if (hide && wasEnabled)
                {
                    NoteHidden(node);
                }
            }
        }

        // 节点池由 WireManager.Init 预生成（WireManager.cs:53-80，200 个，全部挂在 WireManager 根节点下），
        // 只取一次并缓存；池根变化（换世界/重建 WireManager）时重建缓存。
        private static FastWireNode[] GetWireNodes()
        {
            if (!WireManager.HasInstance)
            {
                cachedWireRoot = null;
                cachedWireNodes = null;
                return null;
            }
            UnityEngine.Transform root = WireManager.Instance.WireManagerRoot;
            if (root == null)
            {
                cachedWireRoot = null;
                cachedWireNodes = null;
                return null;
            }
            if (!ReferenceEquals(root, cachedWireRoot) || cachedWireNodes == null)
            {
                cachedWireRoot = root;
                cachedWireNodes = root.GetComponentsInChildren<FastWireNode>(true);
                wireKinds.Clear();   // v1.0.7：换世界/重建 WireManager 后旧键全是失效键，一律清空
            }
            return cachedWireNodes;
        }

        private static string HeldItemName()
        {
            try
            {
                EntityPlayerLocal player = GameManager.Instance.World.GetPrimaryPlayer();
                if (player == null || player.inventory == null)
                {
                    return "(no player)";
                }
                ItemClass itemClass = player.inventory.holdingItem;
                if (itemClass == null)
                {
                    return "(none)";
                }
                string name = itemClass.Name;
                return string.IsNullOrEmpty(name) ? "(unnamed)" : name;
            }
            catch (System.Exception)
            {
                return "(unavailable)";
            }
        }

        // 原版 TileEntityPowered.cs:307-343 与 UL UndeadLegacy.utf8.cs:79026-79066 在这里挂控制器：
        //   双 ElectricWireRelay → ElectricWireController / ULM_ElectricWireController（电网围栏线，会电人）
        //   双 TripWireRelay    → TripWireController / ULM_TripWireController（绊线，触发开关）
        //   其余                → Destroy 这两种控制器 + SetWireCanHide(true)（普通供电线）
        // 不引用 UndeadLegacy 类型，按类型名后缀判定。
        // v1.0.7 控制流：① 扫组件找控制器（无控制器 ⇒ 普通线，不读缓存）→ ② 缓存命中且存的控制器就是
        //   当前这个实例（ReferenceEquals）⇒ 直接用缓存分类 → ③ 否则跑端点判据并回写缓存。
        //   缓存键里带控制器实例，节点回池复用换了控制器时自动失配，不会串线。
        internal static byte ClassifyWire(FastWireNode node)
        {
            if (node == null)
            {
                return WireKindUnknown;
            }
            UnityEngine.Component controller = FindWireController(node);
            if (controller == null)
            {
                return WireKindPlain;   // 两种控制器都没挂：普通供电线，与缓存无关
            }
            KindCache cached;
            if (wireKinds.TryGetValue(node, out cached) && ReferenceEquals(cached.Controller, controller)
                && cached.Kind != WireKindUnknown)
            {
                return cached.Kind;
            }
            string controllerName = controller.GetType().Name;
            byte kind;
            if (controllerName != null && controllerName.EndsWith("TripWireController"))
            {
                kind = WireKindTrigger;   // 绊线维持常显（用户裁决）
            }
            else
            {
                kind = ClassifyElectricController(controller);
            }
            wireKinds[node] = new KindCache { Controller = controller, Kind = kind };
            return kind;
        }

        // 线体上挂的控制器（ElectricWireController / TripWireController 及其 UL 子类），一个线节点最多一个。
        private static UnityEngine.Component FindWireController(FastWireNode node)
        {
            UnityEngine.GameObject wireObject = node.gameObject;
            if (wireObject == null)
            {
                return null;
            }
            UnityEngine.Component[] components = wireObject.GetComponents<UnityEngine.Component>();
            if (components == null)
            {
                return null;
            }
            for (int i = 0; i < components.Length; i++)
            {
                UnityEngine.Component component = components[i];
                if (component == null)
                {
                    continue;
                }
                string typeName = component.GetType().Name;
                if (typeName == null || typeName.Length < 5)
                {
                    continue;
                }
                string suffix = typeName.EndsWith("ElectricWireController", System.StringComparison.Ordinal)
                    ? "ElectricWireController"
                    : (typeName.EndsWith("TripWireController", System.StringComparison.Ordinal) ? "TripWireController" : null);
                if (suffix != null)
                {
                    return component;
                }
            }
            return null;
        }

        // 电网围栏线控制器的分类：两端都是围栏继电器才算伤害线；否则（含只一端是围栏的围栏↔继电器、
        // 端点还没填的刚挂帧）一律 Unsure —— 不当伤害线（v1.0.5 的过宽判据正是这类线被错误常显的根因），
        // 缓存带控制器实例校验：控制器被回池销毁后自然失配，新分配就重算，不会沿用旧分类。
        private static byte ClassifyElectricController(UnityEngine.Component controller)
        {
            return IsFenceWireEndpoints(controller) ? WireKindDamaging : WireKindUnsure;
        }

        // 判据（v1.0.6 起）：线体上挂的控制器把两端的 tile entity 写在 TileEntityParent / TileEntityChild
        //   （原版 ElectricWireController.cs:11/13、UL ULM_ElectricWireController 同名字段；
        //     TripWireController 同法）。两端都是围栏继电器类（TileEntityPoweredMeleeTrap，
        //    BlockULM_ElectricWire.CreateTileEntity 用的也是它，UL :46671-46676）⇒ 真电网围栏线；
        //    UL 围栏线的 ULM_ElectricWireController 另有 IsLive（UL :67617）= 任一端 bs.meta==2（UL :67734-67735）
        //    且未断，读得到就再确认一次"会电人"。
        // v1.0.7 明确口径：两端都能读到、但只有一端是围栏（围栏↔继电器）也判 Unsure —— 这正是
        //   要识别的那类"无伤害连接"，不认命为伤害线；任一端读不出 / 反射抛异常同样 Unsure。
        //   Unsure 在两只闸门里都落到通用判据（该隐藏就隐藏），且只在日志里报一次。
        private static readonly HashSet<string> FenceTeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "TileEntityPoweredMeleeTrap",    // 原版围栏
            "TileEntityULM_PoweredMeleeTrap" // UL 围栏（UndeadLegacy.utf8.cs:75550）
        };

        // 反射读 TileEntityParent / TileEntityChild（不引用任何 UL 类型），两端都在围栏继电器类白名单里才算。
        private static bool IsFenceWireEndpoints(UnityEngine.Component controller)
        {
            try
            {
                object parentTe = ReadMember(controller, "TileEntityParent");
                object childTe = ReadMember(controller, "TileEntityChild");
                if (!IsFenceTe(parentTe) || !IsFenceTe(childTe))
                {
                    return false;
                }
                object isLive = ReadMember(controller, "IsLive");
                if (isLive is bool)
                {
                    return (bool)isLive;
                }
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static bool IsFenceTe(object tileEntity)
        {
            if (tileEntity == null)
            {
                return false;
            }
            UnityEngine.Object unityObject = tileEntity as UnityEngine.Object;
            if (unityObject != null && unityObject == null)
            {
                return false;   // Unity "null"（已销毁）
            }
            string typeName = tileEntity.GetType().Name;
            return typeName != null && FenceTeNames.Contains(typeName);
        }

        private static object ReadMember(object target, string memberName)
        {
            try
            {
                System.Type type = target.GetType();
                System.Reflection.PropertyInfo property = type.GetProperty(memberName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
                {
                    return property.GetValue(target, null);
                }
                System.Reflection.FieldInfo field = type.GetField(memberName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    return field.GetValue(target);
                }
            }
            catch (System.Exception)
            {
            }
            return null;
        }

        internal static void NoteDamaging(FastWireNode node)
        {
            DamagingCount++;
            if (FirstDamagingLogged)
            {
                return;
            }
            FirstDamagingLogged = true;
            if (Log != null && node != null)
            {
                Log.LogInfo("[XinHideWires] damaging wire kept visible (fence-to-fence ElectricWireRelay, both ends powered melee trap); " +
                    "electric fence wires are never hidden.");
            }
        }

        internal static void NoteTrigger(FastWireNode node)
        {
            TriggerCount++;
            if (FirstTriggerLogged)
            {
                return;
            }
            FirstTriggerLogged = true;
            if (Log != null && node != null)
            {
                Log.LogInfo("[XinHideWires] trigger wire kept visible (TripWireController); " +
                    "tripwires are never hidden.");
            }
        }

        internal static void NoteEndpointsUnreadable(FastWireNode node)
        {
            if (FirstEndpointUnsureLogged)
            {
                return;
            }
            FirstEndpointUnsureLogged = true;
            if (Log != null && node != null)
            {
                Log.LogInfo("[XinHideWires] plain wire with ElectricWireController but endpoints not a fence pair; " +
                    "follows the ordinary rule (hidden unless the wire tool is held).");
            }
        }

        internal static void NoteHidden(FastWireNode node)
        {
            HiddenCount++;
            if (FirstHideLogged)
            {
                return;
            }
            FirstHideLogged = true;
            if (Log != null && node != null)
            {
                Log.LogInfo("[XinHideWires] first wire mesh hidden (mode=" + HideMode.Value +
                    "); PowerManager graph untouched, transmission keeps running.");
            }
        }
    }

    // 出口改写：SetVisible 在 TileEntityPowered.DrawWires 每帧末调用
    // （TileEntityPowered.cs:350-352 BuildMesh -> TogglePulse -> SetVisible）。继电器线与绊线
    // 也走同一出口。v1.0.5 起不按 canHide 而是按线体上挂的控制器分流：电网围栏线与绊线强制
    // renderer.enabled = true，其余按 ShouldHide() 处理（分类逻辑见 XinHideWiresPlugin.ClassifyWire）。
    // 只关 MeshRenderer，不动 GameObject：控制器组件仍照常 Update，玩法不变。
    [HarmonyPatch(typeof(FastWireNode), nameof(FastWireNode.SetVisible))]
    internal static class FastWireNodeSetVisiblePatch
    {
        [HarmonyPostfix]
        private static void Postfix(FastWireNode __instance, bool _visible)
        {
            if (__instance == null)
            {
                return;
            }
            UnityEngine.MeshRenderer renderer = __instance.meshRenderer;
            if (renderer == null)
            {
                return;
            }
            byte kind = XinHideWiresPlugin.ClassifyWire(__instance);
            if (kind == XinHideWiresPlugin.WireKindUnsure)
            {
                XinHideWiresPlugin.NoteEndpointsUnreadable(__instance);   // 与闸门1对称：端点判不出只报一次
            }
            if (kind == XinHideWiresPlugin.WireKindDamaging)
            {
                renderer.enabled = true;
                XinHideWiresPlugin.NoteDamaging(__instance);
                return;
            }
            if (kind == XinHideWiresPlugin.WireKindTrigger)
            {
                renderer.enabled = true;
                XinHideWiresPlugin.NoteTrigger(__instance);
                return;
            }

            bool hide = XinHideWiresPlugin.ShouldHide();
            bool wasEnabled = renderer.enabled;
            renderer.enabled = !hide;
            if (hide && wasEnabled)
            {
                XinHideWiresPlugin.NoteHidden(__instance);
            }
        }
    }
}
