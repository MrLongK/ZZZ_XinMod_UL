using System;
using BepInEx;
using HarmonyLib;

namespace XinULNoCarryWeightIcon
{
    // UL lights a red background and a lock/weight icon on stacks whose own weight is 0
    // (`Mods\UndeadLegacy\Config\XUi\controls.xml` binds `binding="noCarryWeight"`, :1504/:1527,
    // :1546/:1570, :1583). This plugin answers that binding with "false" so a weightless
    // stack is drawn like any other one; UL's own encumbered warning
    // (`Mods\UndeadLegacy\Config\buffs.xml:901` buff ulmDebuffEncumbered on cvar
    // ulmStatEncumbered, :914) is untouched and still reports real overload.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ULCarryWeightIconPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.xinul.nocarryweighticon";
        public const string PluginName = "XinULNoCarryWeightIcon";
        public const string PluginVersion = "1.0.1";

        // The user's acceptance requires a weightless stack to never show the marker,
        // so the encumbered re-enable switch stays off; set it to true to make the marker
        // follow the player's own ulmStatEncumbered cvar again.
        private const bool ShowWhenEncumbered = false;

        // Computed once at Awake so each rebind pays no preprocessor test.
        private const string NormalValue = "false";
        private const string EncumberedValueText = "true";

        internal const string Author = "Xinyu莘禹";
        internal const string ZombieOfTargetType = "XUiC_ULM_ItemStack";
        internal const string TargetTypeRequired = "XUiC_ULM_ItemStackRequired";
        internal const string TargetBinding = "noCarryWeight";

        private static Harmony harmony;
        private static BepInEx.Logging.ManualLogSource Log;
        private static string _lastLoggedReason;

        internal static void LogInfo(string message)
        {
            if (Log != null)
            {
                Log.LogInfo(message);
            }
        }

        internal static void LogWarning(string message)
        {
            if (Log != null)
            {
                Log.LogWarning(message);
            }
        }

        // One line per distinct reason only: stack views rebind on every repaint.
        internal static void LogOnce(string reason)
        {
            if (reason == _lastLoggedReason)
            {
                return;
            }
            _lastLoggedReason = reason;
            LogInfo("[XinULNoCarryWeightIcon] " + reason);
        }

        private void Awake()
        {
            Log = Logger;
            harmony = new Harmony(PluginGuid);
            int patched = 0;
            patched += TryPatchType(TargetTypeRequired);
            patched += TryPatchType(ZombieOfTargetType);
            Logger.LogInfo("[XinULNoCarryWeightIcon] v" + PluginVersion + " loaded; author " + Author
                + ", noCarryWeight -> " + (ShowWhenEncumbered ? "encumbered-cvar" : "always false")
                + ", patched " + patched + "/2 UL stack types.");
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }

        // Reflection keeps the plugin independent of the UL assembly build; a missing
        // type (UL upgraded or removed) degrades to a warning instead of a load failure.
        private static int TryPatchType(string typeName)
        {
            try
            {
                Type type = AccessTools.TypeByName(typeName);
                if (type == null)
                {
                    LogWarning("[XinULNoCarryWeightIcon] type not found, binding left untouched: " + typeName);
                    return 0;
                }
                string methodName = "GetBindingValueInternal";
                System.Reflection.MethodInfo method = AccessTools.Method(type, methodName, new[] { typeof(string).MakeByRefType(), typeof(string) });
                if (method == null)
                {
                    LogWarning("[XinULNoCarryWeightIcon] method not found, binding left untouched: " + typeName + "." + methodName);
                    return 0;
                }
                HarmonyMethod prefix = new HarmonyMethod(typeof(ULCarryWeightIconPlugin), nameof(NoCarryWeightPrefix));
                harmony.Patch(method, prefix);
                return 1;
            }
            catch (Exception e)
            {
                LogWarning("[XinULNoCarryWeightIcon] patch skipped: " + typeName + ": " + e.GetType().Name + ": " + e.Message);
                return 0;
            }
        }

        // Core: "false" literally, so the XML's IsActive comparison fails and the
        // background/icon stay hidden. Every other bindingName falls through (return true).
        // ref bool __result: UL's own GetBindingValueInternal ends its noCarryWeight branch
        // with "return true" (= this binding name is claimed). Skipping the body without
        // writing __result would leave it false and make XUi treat the binding as unknown.
        internal static bool NoCarryWeightPrefix(ref string value, string bindingName, ref bool __result)
        {
            try
            {
                if (bindingName != TargetBinding)
                {
                    return true;
                }
                value = ShowWhenEncumbered ? EncumberedValue() : NormalValue;
                __result = true;
                LogOnce("noCarryWeight suppressed" + (ShowWhenEncumbered ? " (encumbered mode)" : ", stack marked as weight-bearing"));
                return false;
            }
            catch (Exception e)
            {
                LogWarning("[XinULNoCarryWeightIcon] binding left to UL: " + e.GetType().Name + ": " + e.Message);
                return true;
            }
        }

        private static string EncumberedValue()
        {
            GameManager manager = GameManager.Instance;
            World world = (manager != null) ? manager.World : null;
            EntityPlayerLocal player = (world != null) ? world.GetPrimaryPlayer() : null;
            if (player == null)
            {
                return NormalValue;
            }
            float encumbered = player.GetCVar("ulmStatEncumbered");
            return encumbered > 1f ? EncumberedValueText : NormalValue;
        }
    }
}
