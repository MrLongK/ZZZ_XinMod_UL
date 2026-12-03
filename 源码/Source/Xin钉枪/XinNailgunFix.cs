using BepInEx;
using HarmonyLib;

namespace XinNailgunFix
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class XinNailgunFixPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "dsh.xinnailgunfix";
        public const string PluginName = "XinNailgunFix";
        public const string PluginVersion = "1.2.1";

        private Harmony harmony;

        // Harmony patches are static; keep one logger reference they can use.
        internal static BepInEx.Logging.ManualLogSource Log;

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

        private void Awake()
        {
            Log = Logger;
            harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(UnderwaterAmmoPatch));
            harmony.PatchAll(typeof(NoMagazineCanReloadPatch));
            harmony.PatchAll(typeof(NailgunRepairQualityPatch));
            harmony.PatchAll(typeof(NailgunNoDamageToLivingZombiePatch));
            Logger.LogInfo("[XinNailgunFix] v" + PluginVersion + " loaded; magazine-less ammo patch + quality-scaled repair patch + living-zombie zero-damage patch (animals excluded) active.");
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }

        // ItemActionRanged.IsAmmoUsableUnderwater dereferences MagazineItemNames[0].
        // Xin's Nailgun intentionally has no Magazine_items, so that array is null.
        // Treat a magazine-less gun as usable underwater instead of throwing.
        [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.IsAmmoUsableUnderwater))]
        private static class UnderwaterAmmoPatch
        {
            private static bool Prefix(ItemActionRanged __instance, ref bool __result)
            {
                string[] names = __instance.MagazineItemNames;
                if (names == null || names.Length == 0)
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        // ItemActionRanged.CanReload also dereferences MagazineItemNames[0] before
        // checking ammo. A magazine-less gun can never reload, so answer false
        // instead of throwing when the reload key or auto-reload path is reached.
        [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.CanReload))]
        private static class NoMagazineCanReloadPatch
        {
            private static bool Prefix(ItemActionRanged __instance, ref bool __result)
            {
                string[] names = __instance.MagazineItemNames;
                if (names == null || names.Length == 0)
                {
                    __result = false;
                    return false;
                }
                return true;
            }
        }

        // ItemActionRepair keeps one shared float (AC:172394 repairAmount, parsed
        // once at AC:172444 from Repair_amount) for every item that uses the class,
        // and GetRepairAmount returns it with no quality input (AC:172735-172738).
        // Xin's Nailgun needs repair amount to follow quality, so the shared value
        // is swapped for the duration of one ExecuteAction (AC:172550) and
        // restored in Postfix: other repair tools are untouched.
        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.ExecuteAction))]
        private static class NailgunRepairQualityPatch
        {
            // Logs once per quality change only: a repair tool fires this on every
            // swing, so an unconditional LogInfo would flood the console.
            private static int _lastLoggedQuality = int.MinValue;

            private static void Prefix(ItemActionRepair __instance, ItemActionData _actionData, out float __state)
            {
                __state = -1f;
                try
                {
                    if (__instance == null || __instance.item == null || __instance.item.Name != "gunXinNailgun")
                    {
                        return;
                    }
                    if (_actionData == null || _actionData.invData == null || _actionData.invData.itemValue == null)
                    {
                        return;
                    }
                    int quality = _actionData.invData.itemValue.Quality;
                    float amount = RepairAmountForQuality(quality);
                    __state = __instance.repairAmount;
                    __instance.repairAmount = amount;
                    if (quality != _lastLoggedQuality)
                    {
                        _lastLoggedQuality = quality;
                        XinNailgunFixPlugin.LogInfo("[XinNailgunFix] repair quality-scaled: quality=" + quality + ", repairAmount=" + amount);
                    }
                }
                catch (System.Exception e)
                {
                    __state = -1f;
                    XinNailgunFixPlugin.LogWarning("[XinNailgunFix] repair quality patch skipped: " + e.GetType().Name + ": " + e.Message);
                }
            }

            private static void Postfix(ItemActionRepair __instance, float __state)
            {
                if (__state >= 0f && __instance != null)
                {
                    __instance.repairAmount = __state;
                }
            }

            // Quality 1 -> 250, quality 80 -> 2000 (linear, mirrors the XML ramp),
            // quality 81-90 (UL grade S) -> one repair finishes the block.
            private static float RepairAmountForQuality(int quality)
            {
                if (quality <= 0)
                {
                    return 250f;
                }
                if (quality >= 81)
                {
                    return 999999f;
                }
                if (quality >= 80)
                {
                    return 2000f;
                }
                return 250f + (2000f - 250f) * (quality - 1) / 79f;
            }
        }

        // ItemActionAttack.cs:674 stamps the firing item onto the DamageSource, and
        // the hit lands at ItemActionAttack.cs:757 entity.DamageEntity(..., num6, ...).
        // Xin's Nailgun must leave living zombies untouched but keep hitting corpses,
        // so the per-target type is checked here: an ItemValue alone cannot split damage.
        // Returning __result = -1 / false reproduces DamageEntity's own "no damage"
        // early return (EntityAlive.cs:4497), so no hit response is played.
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.DamageEntity))]
        private static class NailgunNoDamageToLivingZombiePatch
        {
            // One line per distinct reason only: a hold-to-fire nailgun calls this
            // several times per second, so an unconditional LogInfo would flood the log.
            private static string _lastLoggedReason;

            // Parsing per hit would rebuild the tag set on every pellet; parse once.
            private static readonly FastTags<TagGroup.Global> ZombieTags = FastTags<TagGroup.Global>.Parse("zombie");

            // UL's scorpion (Mods\UndeadLegacy\Config\entityclasses.xml:851) also carries
            // the zombie tag, so an animal is excluded from the tag criterion.
            private static readonly FastTags<TagGroup.Global> AnimalTags = FastTags<TagGroup.Global>.Parse("animal");

            private static bool Prefix(EntityAlive __instance, DamageSource _damageSource, ref int __result)
            {
                try
                {
                    if (__instance == null || _damageSource == null || _damageSource.AttackingItem == null)
                    {
                        return true;
                    }
                    ItemClass itemClass = _damageSource.ItemClass;
                    if (itemClass == null || itemClass.GetItemName() != "gunXinNailgun")
                    {
                        return true;
                    }
                    // A corpse must still take nailgun damage (salvage/body handling),
                    // and Health alone can lag behind the death record, so both are checked.
                    if (__instance.Health <= 0 || __instance.IsDead())
                    {
                        return true;
                    }
                    bool byType = __instance is EntityZombie;
                    EntityClass entityClass = __instance.EntityClass;
                    bool byTag = entityClass != null && entityClass.Tags.Test_AnySet(ZombieTags)
                        && !entityClass.Tags.Test_AnySet(AnimalTags);
                    if (byTag && byType)
                    {
                        __result = -1;
                        return false;
                    }
                    // Type OR tag: UL re-skins entity classes, so one criterion alone
                    // can miss a zombie; each that does fire is logged once for follow-up.
                    if (byType || byTag)
                    {
                        __result = -1;
                        LogOnce("zero-damage to living zombie " + entityClass?.entityClassName + " (byType=" + byType + ", byTag=" + byTag + ")");
                        return false;
                    }
                    return true;
                }
                catch (System.Exception e)
                {
                    XinNailgunFixPlugin.LogWarning("[XinNailgunFix] living-zombie patch skipped, damage allowed: " + e.GetType().Name + ": " + e.Message);
                    return true;
                }
            }

            private static void LogOnce(string reason)
            {
                if (reason == _lastLoggedReason)
                {
                    return;
                }
                _lastLoggedReason = reason;
                XinNailgunFixPlugin.LogInfo("[XinNailgunFix] " + reason);
            }
        }
    }
}
