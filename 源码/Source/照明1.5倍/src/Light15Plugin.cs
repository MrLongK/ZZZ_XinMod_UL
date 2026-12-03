using System;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace XinLight15
{
    // A single entry point widens every light's real radius by 1.5x: BlockLight.cs:143/:166,
    // the UL copies (UndeadLegacy.utf8.cs:53509/:53532/:55547) and XUiC_LightEditor.cs:836/:932
    // all end in LightLOD.SetRange(float), whose body assigns light.range (LightLOD.cs:464).
    //
    // SetRange is NOT idempotent by itself: it writes back its own field (LightLOD.cs:462-463)
    // and three call sites feed that field back in (LightLOD.cs:368, LightLOD.cs:386 in
    // CheckInitialBlock, LightLOD.cs:478 in TestRegistration). A blind multiplier compounds
    // 1.5^n, so each instance remembers the value this plugin produced (ConditionalWeakTable);
    // an input equal to that remembered Scaled is a feedback of our own output and passes
    // untouched, while every other input counts as a fresh raw range and is widened.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Light15Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.xinlight15";
        public const string PluginName = "XinLight15";
        public const string PluginVersion = "1.0.3";
        internal const string Author = "Xinyu莘禹";

        internal const float RangeScale = 1.5f;
        internal const float ScaleEpsilon = 0.001f;

        // Per-instance memory of what this plugin produced: (Raw -> Scaled). A call carrying
        // exactly Scaled is our own output fed back, anything else is a new raw range.
        internal sealed class State
        {
            public bool Has;
            public float Raw;
            public float Scaled;
        }

        private static readonly ConditionalWeakTable<object, State> States =
            new ConditionalWeakTable<object, State>();

        private static BepInEx.Logging.ManualLogSource Log;
        private static int _loggedLines;
        private static int _loggedSuppressed;
        private static bool _patchReported;

        private void Awake()
        {
            Log = Logger;
            try
            {
                Harmony harmony = new Harmony(PluginGuid);
                harmony.PatchAll(typeof(Light15Plugin));
                ReportPatchState();
            }
            catch (Exception e)
            {
                LogWarning("[XinLight15] patch failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        internal static void ReportPatchState()
        {
            if (_patchReported)
            {
                return;
            }
            _patchReported = true;
            string lightLod = ResolveState(LightPatchTargets.TargetType != null && LightPatchTargets.TargetMethod != null, PatchKind);
            string ulmLightLod = ResolveState(UlmLightPatchTargets.TargetMethod != null, "reflection");
            LogInfo("[XinLight15] v" + PluginVersion + " loaded; SetRange x" + RangeScale
                + " patched: LightLOD=" + lightLod + ", ULM_LightLOD=" + ulmLightLod + ".");
            if (lightLod != OkState)
            {
                LogWarning("[XinLight15] LightLOD.SetRange not patched (" + lightLod + "); vanilla lights keep their range.");
            }
            if (ulmLightLod != OkState)
            {
                LogWarning("[XinLight15] ULM_LightLOD.SetRange not patched (" + ulmLightLod + "); UL lights keep their range.");
            }
        }

        // "<kind>/ok" or "<kind>/missing" - one glance tells which target is actually hooked.
        private const string OkState = "ok";

        internal static string ResolveState(bool resolved, string kind)
        {
            return kind + "/" + (resolved ? OkState : "missing");
        }

        internal const string PatchKind = Light15ReflectionPatch.Enabled
            ? "reflection (LightPatchTargets)"
            : "strong type (typeof(LightLOD))";

        // Shared by both prefixes. The decision uses only what this plugin produced for this
        // instance; the light's own field is never consulted (it cannot tell whose output it is).
        internal static void Widen(object instance, ref float _range, bool byField, bool byClass)
        {
            try
            {
                if (instance == null || _range <= 0f)
                {
                    return;
                }
                State st = States.GetOrCreateValue(instance);
                if (st.Has && Mathf.Abs(_range - st.Scaled) <= ScaleEpsilon)
                {
                    return;
                }
                st.Raw = _range;
                st.Scaled = _range * RangeScale;
                st.Has = true;
                LogRange(_range, st.Scaled, byField, byClass);
                _range = st.Scaled;
            }
            catch (Exception e)
            {
                LogWarning("[XinLight15] range left untouched: " + e.GetType().Name + ": " + e.Message);
            }
        }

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

        // First 5 widenings verbatim, then one line every 100 widenings with a running count:
        // a large map has thousands of lights and each radius would otherwise get its own line.
        internal static void LogRange(float raw, float scaled, bool byField, bool byClass)
        {
            _loggedLines++;
            if (_loggedLines <= LogBurst)
            {
                LogInfo("[XinLight15] widened light range " + raw + " -> " + scaled
                    + " (lightRange=" + byField + ", LightLOD=" + byClass + ")");
                return;
            }
            _loggedSuppressed++;
            if (_loggedSuppressed % LogEvery == 0)
            {
                LogInfo("[XinLight15] widenings so far: " + _loggedLines
                    + " (last " + raw + " -> " + scaled + ")");
            }
        }

        internal const int LogBurst = 5;
        internal const int LogEvery = 100;
    }
}
