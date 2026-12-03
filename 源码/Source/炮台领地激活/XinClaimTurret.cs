using System;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace XinClaimTurret
{
    // Junk turrets switch themselves off by two owner-centric rules in EntityTurret.OnUpdateEntity
    // (EntityTurret.cs:289): distance to owner (:344/:348) and how many turrets already fire
    // (:352/:364). This plugin lets the land claim decide instead - a turret inside its owner's
    // claim stays on regardless of those two rules.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class XinClaimTurretPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.xin.claimturret";
        public const string PluginName = "XinClaimTurret";
        public const string PluginVersion = "1.0.3";
        internal const string Author = "Xinyu莘禹";

        // One-word rollback: false restores vanilla behaviour completely.
        internal static bool EnableClaimActivation = true;
        // A claim shared with teammates counts as inside the claim.
        internal static bool AllowAllyClaims = true;
        // false (default): turrets outside the claim keep whatever vanilla decided.
        // true: turrets outside the claim are forced off.
        internal static bool DeactivateOutsideClaim = false;
        internal static bool LogVerbose = false;

        internal const int LogEvery = 100;

        internal static HarmonyLib.Harmony Harmony;
        internal static BepInEx.Logging.ManualLogSource Log;
        private static string _lastLoggedReason;
        private static bool _firstActivationLogged;
        private static int _activations;
        private static int _deactivations;

        // Per-turret decision memory: counts and log lines only move when the decision flips.
        internal sealed class DecisionState
        {
            public bool Has;
            public bool LastDecision;
        }

        private static readonly ConditionalWeakTable<EntityTurret, DecisionState> Decisions
            = new ConditionalWeakTable<EntityTurret, DecisionState>();

        internal static bool FlipDecision(EntityTurret turret, bool inside)
        {
            DecisionState state = Decisions.GetOrCreateValue(turret);
            if (state.Has && state.LastDecision == inside)
            {
                return false;
            }
            state.Has = true;
            state.LastDecision = inside;
            return true;
        }

        private void Awake()
        {
            Log = Logger;
            try
            {
                Harmony = new HarmonyLib.Harmony(PluginGuid);
                Harmony.PatchAll(typeof(ClaimTurretPatch));
                // Prepare() returned false, so PatchAll skipped this class on purpose.
                // The hook is applied here, once the game assembly is known to be loaded.
                ClaimTurretPatch.TryApply();
                LogInfo("[XinClaimTurret] v" + PluginVersion + " loaded; author " + Author
                    + "; hook EntityTurret.OnUpdateEntity = "
                    + (ClaimTurretPatch.PatchApplied ? "hooked EntityTurret.OnUpdateEntity (Postfix)." : "NOT hooked")
                    + " claim activation " + (EnableClaimActivation ? "on" : "off")
                    + ", ally claims " + (AllowAllyClaims ? "on" : "off")
                    + ", outside claim " + (DeactivateOutsideClaim ? "forced off" : "vanilla kept") + ".");
            }
            catch (Exception e)
            {
                LogWarning("[XinClaimTurret] patch failed: " + e.GetType().Name + ": " + e.Message);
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

        internal static void LogOnce(string reason)
        {
            if (reason == _lastLoggedReason)
            {
                return;
            }
            _lastLoggedReason = reason;
            LogInfo(reason);
        }

        internal static void NoteActivation(string detail)
        {
            _activations++;
            if (!_firstActivationLogged)
            {
                _firstActivationLogged = true;
                LogInfo("[XinClaimTurret] claim activation active: " + detail);
                return;
            }
            if (LogVerbose || _activations % LogEvery == 0)
            {
                LogInfo("[XinClaimTurret] claim activation kept turret on (#" + _activations + "): " + detail);
            }
        }

        internal static void NoteDeactivation(string detail)
        {
            _deactivations++;
            LogOnce("[XinClaimTurret] turret outside claim deactivated (#" + _deactivations + ") " + detail);
        }
    }

    [HarmonyPatch(typeof(EntityTurret), "OnUpdateEntity")]
    public static class ClaimTurretPatch
    {
        internal static bool PatchApplied;
        private static bool _mirrorsReady;

        // Returns false so PatchAll never fails on a missing target; TryApply() does the real work.
        internal static bool Prepare()
        {
            _mirrorsReady = Mirrors.TryInit();
            return false;
        }

        internal static void TryApply()
        {
            if (PatchApplied)
            {
                return;
            }
            if (!_mirrorsReady)
            {
                _mirrorsReady = Mirrors.TryInit();
            }
            if (!_mirrorsReady || XinClaimTurretPlugin.Harmony == null)
            {
                return;
            }
            Type turretType = AccessTools.TypeByName("EntityTurret");
            MethodInfo original = turretType == null
                ? null
                : AccessTools.Method(turretType, "OnUpdateEntity", new Type[0], (Type[])null);
            if (original == null)
            {
                return;
            }
            try
            {
                HarmonyMethod postfix = new HarmonyMethod(AccessTools.Method(typeof(ClaimTurretPatch), "Postfix"));
                XinClaimTurretPlugin.Harmony.Patch(original, null, postfix);
                PatchApplied = true;
                XinClaimTurretPlugin.LogInfo("[XinClaimTurret] v" + XinClaimTurretPlugin.PluginVersion
                    + " hooked EntityTurret.OnUpdateEntity (Postfix).");
            }
            catch (Exception e)
            {
                XinClaimTurretPlugin.LogWarning("[XinClaimTurret] hook failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        [HarmonyPostfix]
        internal static void Postfix(EntityTurret __instance)
        {
            try
            {
                if (!XinClaimTurretPlugin.EnableClaimActivation || __instance == null)
                {
                    return;
                }
                ConnectionManager connection = SingletonMonoBehaviour<ConnectionManager>.Instance;
                if (connection == null || !connection.IsServer)
                {
                    return;
                }
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.World == null)
                {
                    return;
                }
                EntityAlive owner = Mirrors.GetOwner(__instance);
                if (owner == null)
                {
                    return;                                     // vanilla: ownerless turret stays off
                }
                if (__instance.OriginalItemValue.PercentUsesLeft <= 0f || __instance.OriginalItemValue.Meta <= 0)
                {
                    return;                                     // dry or switched off: never revive
                }
                if (Mirrors.GetForceOn(__instance))
                {
                    return;                                     // deploy instant / auto takeover
                }
                PersistentPlayerData ownerData = gm.persistentPlayers == null
                    ? null
                    : gm.persistentPlayers.GetPlayerDataFromEntityID(owner.entityId);
                if (ownerData == null)
                {
                    return;
                }
                Vector3i turretPos = __instance.GetBlockPosition();
                // Explicit geometry instead of World.GetLandClaimOwner (World.cs:3701 returns Self
                // whenever GameModeId != 1, which would switch every turret on outside survival).
                bool inside = InsideClaim(gm, turretPos, ownerData);
                bool changed = XinClaimTurretPlugin.FlipDecision(__instance, inside);
                if (inside)
                {
                    if (!Mirrors.GetIsOn(__instance))
                    {
                        Mirrors.SetIsOn(__instance, true, true);
                    }
                    if (changed)
                    {
                        XinClaimTurretPlugin.NoteActivation("turret=" + __instance.entityId + " owner=" + owner.entityId
                            + " pos=" + turretPos.x + "," + turretPos.y + "," + turretPos.z);
                    }
                    return;
                }
                if (!XinClaimTurretPlugin.DeactivateOutsideClaim)
                {
                    return;                                     // vanilla distance/count rules keep deciding
                }
                if (Mirrors.GetIsOn(__instance))
                {
                    Mirrors.SetIsOn(__instance, false, true);
                    if (changed)
                    {
                        XinClaimTurretPlugin.NoteDeactivation("turret=" + __instance.entityId + " owner=" + owner.entityId
                            + " pos=" + turretPos.x + "," + turretPos.y + "," + turretPos.z);
                    }
                }
            }
            catch (Exception e)
            {
                XinClaimTurretPlugin.LogOnce("[XinClaimTurret] postfix skipped: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Land claims are XZ columns of halfSide=(LandClaimSize-1)/2 blocks (World.cs:3710-3711,
        // World.cs:3687). Own LPBlocks are always ours; ally LPBlocks count only with AllowAllyClaims,
        // matching the ACL test World.cs:3687 uses (blockOwner.ACL.Contains(lpRelative.PrimaryId)).
        internal static bool InsideClaim(GameManager gm, Vector3i turretPos, PersistentPlayerData ownerData)
        {
            int halfSide = (GameStats.GetInt(EnumGameStats.LandClaimSize) - 1) / 2;
            if (WithinAny(ownerData.LPBlocks, turretPos, halfSide))
            {
                return true;
            }
            if (!XinClaimTurretPlugin.AllowAllyClaims || gm.persistentPlayers == null)
            {
                return false;
            }
            foreach (PersistentPlayerData other in gm.persistentPlayers.Players.Values)
            {
                if (other == null || other == ownerData || !WithinAny(other.LPBlocks, turretPos, halfSide))
                {
                    continue;
                }
                HashSet<PlatformUserIdentifierAbs> acl = other.ACL;
                if (acl != null && ownerData.PrimaryId != null && acl.Contains(ownerData.PrimaryId))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool WithinAny(List<Vector3i> blocks, Vector3i pos, int halfSide)
        {
            if (blocks == null)
            {
                return false;
            }
            for (int i = 0; i < blocks.Count; i++)
            {
                Vector3i lp = blocks[i];
                if (Math.Abs(pos.x - lp.x) <= halfSide && Math.Abs(pos.z - lp.z) <= halfSide)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // EntityTurret members bound once by name; a null here means the game build changed.
    internal static class Mirrors
    {
        private static AccessTools.FieldRef<EntityTurret, EntityAlive> _owner;
        private static AccessTools.FieldRef<EntityTurret, bool> _isOn;
        private static AccessTools.FieldRef<EntityTurret, bool> _forceOn;
        private static AccessTools.FieldRef<EntityTurret, Transform> _laser;
        private static Func<EntityTurret, Vector3i> _blockPos;

        internal static bool TryInit()
        {
            try
            {
                if (_owner != null)
                {
                    return true;
                }
                _owner = AccessTools.FieldRefAccess<EntityTurret, EntityAlive>("Owner");
                _isOn = AccessTools.FieldRefAccess<EntityTurret, bool>("IsOn");
                _forceOn = AccessTools.FieldRefAccess<EntityTurret, bool>("ForceOn");
                // Laser (EntityTurret.cs:52 public Transform Laser) only drives the visual;
                // without it the beam activity simply lags one frame.
                _laser = AccessTools.FieldRefAccess<EntityTurret, Transform>("Laser");
                _blockPos = AccessTools.MethodDelegate<Func<EntityTurret, Vector3i>>(
                    AccessTools.Method(typeof(Entity), "GetBlockPosition", new Type[0], (Type[])null));
                XinClaimTurretPlugin.LogInfo("[XinClaimTurret] laser mirror = " + (_laser != null ? "ok" : "none") + ".");
                if (_owner == null || _isOn == null || _forceOn == null || _blockPos == null)
                {
                    XinClaimTurretPlugin.LogWarning("[XinClaimTurret] EntityTurret members missing; turret activation left untouched.");
                    _owner = null;
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                XinClaimTurretPlugin.LogWarning("[XinClaimTurret] mirror init failed: " + e.GetType().Name + ": " + e.Message);
                _owner = null;
                return false;
            }
        }

        internal static EntityAlive GetOwner(EntityTurret t) { return _owner(t); }
        internal static bool GetIsOn(EntityTurret t) { return _isOn(t); }
        internal static bool GetForceOn(EntityTurret t) { return _forceOn(t); }
        internal static Vector3i GetBlockPosition(EntityTurret t) { return _blockPos(t); }

        // EntityTurret.cs:389-391 syncs the laser only after OnUpdateEntity returns, so the
        // Postfix mirrors that line itself to avoid a one-frame visual lag.
        internal static void SetIsOn(EntityTurret t, bool on, bool syncLaser)
        {
            _isOn(t) = on;
            if (!syncLaser || _laser == null)
            {
                return;
            }
            Transform laser = _laser(t);
            if (laser != null && laser.gameObject.activeSelf != on)
            {
                laser.gameObject.SetActive(on);
            }
        }
    }
}
