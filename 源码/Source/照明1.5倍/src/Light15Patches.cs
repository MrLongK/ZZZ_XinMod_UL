using System;
using System.Reflection;
using HarmonyLib;

namespace XinLight15
{
    // Patch classes: Harmony forbids two prefixes on one method, so a reflection-based prefix
    // for LightLOD (survives UL replacing the class as well) stays the only one mounted there,
    // and switching to the statically resolved one means disabling the other - never both.
    // ULM_LightLOD (UndeadLegacy.utf8.cs:72817, own SetRange at :73242-73259, own call sites at
    // :73016/:73111/:73129/:73265) lives in UndeadLegacy.dll and is therefore reflection-only.
    // Known and NOT fixed this round: on a dedicated server BlockLight.cs:166 SetRange(light2.range)
    // can compose with the server-side :270 pass and yield 1.5^2 for one light.
    internal static class LightPatchTargets
    {
        internal const string TypeName = "LightLOD";
        internal const string MethodName = "SetRange";
        internal const string RangeField = "lightRange";
        internal const string MasterField = "lightRangeMaster";

        private static bool _targetResolved;
        private static Type _targetType;
        private static FieldInfo _rangeField;

        internal static Type TargetType
        {
            get
            {
                if (!_targetResolved)
                {
                    _targetResolved = true;
                    _targetType = AccessTools.TypeByName(TypeName);
                }
                return _targetType;
            }
        }

        internal static FieldInfo RangeFieldInfo
        {
            get
            {
                if (_rangeField == null)
                {
                    Type type = TargetType;
                    if (type != null)
                    {
                        _rangeField = AccessTools.Field(type, RangeField) ?? AccessTools.Field(type, MasterField);
                    }
                }
                return _rangeField;
            }
        }

        private static MethodInfo _targetMethod;

        internal static MethodInfo TargetMethod
        {
            get
            {
                if (_targetMethod == null)
                {
                    Type type = TargetType;
                    if (type != null)
                    {
                        _targetMethod = AccessTools.DeclaredMethod(type, MethodName, new Type[] { typeof(float) }, (Type[])null);
                    }
                }
                return _targetMethod;
            }
        }
    }

    [HarmonyPatch(typeof(LightLOD), "SetRange")]
    public static class Light15StaticPatch
    {
        // Ordinal argument (__0), not the parameter name: Harmony binds __range by NAME and a
        // renamed parameter would fail the whole patch with "Parameter _range not found".
        [HarmonyPrefix]
        internal static void Prefix(LightLOD __instance, ref float __0)
        {
            Light15Plugin.Widen(__instance, ref __0, true, false);
        }
    }

    // UL's own light component, resolved by name only: UndeadLegacy.dll is not a compile-time
    // reference here, so a strongly typed patch on it cannot compile.
    internal static class UlmLightPatchTargets
    {
        internal const string TypeName = "ULM_LightLOD";
        internal const string MethodName = "SetRange";

        private static bool _resolved;
        private static Type _type;
        private static MethodInfo _method;

        internal static Type TargetType
        {
            get
            {
                if (!_resolved)
                {
                    _resolved = true;
                    _type = AccessTools.TypeByName(TypeName);
                }
                return _type;
            }
        }

        internal static MethodInfo TargetMethod
        {
            get
            {
                if (_method == null)
                {
                    Type type = TargetType;
                    if (type != null)
                    {
                        _method = AccessTools.Method(type, MethodName, new Type[] { typeof(float) });
                    }
                }
                return _method;
            }
        }
    }

    [HarmonyPatch]
    public static class UlmLight15Patch
    {
        internal static bool Prepare()
        {
            return UlmLightPatchTargets.TargetMethod != null;
        }

        internal static MethodInfo TargetMethod()
        {
            return UlmLightPatchTargets.TargetMethod;
        }

        [HarmonyPrefix]
        internal static void Prefix(object __instance, ref float __0)
        {
            Light15Plugin.Widen(__instance, ref __0, true, true);
        }
    }

    [HarmonyPatch]
    public static class Light15ReflectionPatch
    {
        internal const bool Enabled = false;

        internal static bool Prepare()
        {
            if (!Enabled)
            {
                return false;
            }
            if (LightPatchTargets.TargetType == null || LightPatchTargets.TargetMethod == null)
            {
                Light15Plugin.LogWarning("[XinLight15] LightLOD.SetRange not found, light range left untouched.");
                return false;
            }
            return true;
        }

        internal static MethodInfo TargetMethod()
        {
            return LightPatchTargets.TargetMethod;
        }

        [HarmonyPrefix]
        internal static void Prefix(object __instance, ref float __0)
        {
            Light15Plugin.Widen(__instance, ref __0, LightPatchTargets.RangeFieldInfo != null, true);
        }
    }
}
