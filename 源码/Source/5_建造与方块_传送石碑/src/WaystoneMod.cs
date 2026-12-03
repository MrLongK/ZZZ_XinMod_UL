// WaystoneMod.cs -- game-facing half of the waystone teleport network.
//
//   BlockULMWaystone                : the block a player places; pressing E opens the menu
//   MinEventActionULMWaystoneRecall : what the recall potion does when it is drunk
//
// The menu itself is WaystoneGui.cs -- a self-drawn window that does not go
// through XUi at all. v3.2.0 deleted the old XUi controller class, its
// windows.xml, and the game-event action sequences that stopped being reachable
// once the recall charm began teleporting directly.
//
// Data lives in <savegame>\ulmWaystones.xml via WaystoneStore, so a teleport
// network is per-save and survives restarts. All the pure logic (parsing,
// naming, distances) is in WaystoneCore.cs.
//
// MinEventActionULMWaystoneRecall sits in the GLOBAL namespace on purpose --
// the engine resolves action= names with a bare "Type.GetType(name)" that does
// not search namespaces. See the banner in front of that class.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

// The two classes parked in the global namespace still need the data types that
// stayed inside ULWaystone (WaystoneEntry / WaystoneStore / WaystoneCore).
using ULWaystone;

// #if !STANDALONE -- the runtime switches and the hub API belong to the
// integrated build; the standalone mod has no control centre to talk to.
#if !STANDALONE
public sealed class ULWaystoneInit : IModApi
{
    public void InitMod(Mod mod)
    {
        WaystoneRuntimeConfig.Load(mod.Path);
        ULWaystone.BlockULMWaystone.EnsureSavePump();
        Log.Out("[ULWaystone] v3.7.3 运行时开关已加载（E 键直跳 Hub 页签，无旧面板回退）；传送菜单已改为控制中心主题（分页、每页 8 条），菜单、召回与传送可独立停用。");
    }
}

public static class WaystoneRuntimeConfig
{
    public static bool Enabled = true;
    public static bool Menu = true;
    public static bool Recall = true;
    public static bool Teleport = true;
    private static string path;
    public static void Load(string modPath)
    {
        path = Path.Combine(modPath, "5_waystone.cfg");
        try
        {
            if (!File.Exists(path)) { Save(); return; }
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] pair = lines[i].Split(new[] { '=' }, 2);
                if (pair.Length != 2) continue;
                bool value;
                if (!bool.TryParse(pair[1].Trim(), out value)) continue;
                switch (pair[0].Trim())
                {
                    case "enabled": Enabled = value; break;
                    case "menu": Menu = value; break;
                    case "recall": Recall = value; break;
                    case "teleport": Teleport = value; break;
                }
            }
        }
        catch (Exception ex) { Log.Warning("[ULWaystone] 开关配置读取失败：" + ex.Message); }
    }
    public static void Save()
    {
        if (path == null) return;
        try
        {
            File.WriteAllLines(path, new[] {
                "enabled=" + Enabled,
                "menu=" + Menu,
                "recall=" + Recall,
                "teleport=" + Teleport
            }, new UTF8Encoding(false));
        }
        catch (Exception ex) { Log.Warning("[ULWaystone] 开关配置保存失败：" + ex.Message); }
    }
}

public static class HubSwitchApi
{
    public static bool IsEnabled(string id)
    {
        switch (id)
        {
            case "waystone.enabled": return WaystoneRuntimeConfig.Enabled;
            case "waystone.menu": return WaystoneRuntimeConfig.Menu;
            case "waystone.recall": return WaystoneRuntimeConfig.Recall;
            case "waystone.teleport": return WaystoneRuntimeConfig.Teleport;
            default: return false;
        }
    }
    public static void SetEnabled(string id, bool value)
    {
        if (IsEnabled(id) == value) return;
        switch (id)
        {
            case "waystone.enabled": WaystoneRuntimeConfig.Enabled = value; break;
            case "waystone.menu": WaystoneRuntimeConfig.Menu = value; break;
            case "waystone.recall": WaystoneRuntimeConfig.Recall = value; break;
            case "waystone.teleport": WaystoneRuntimeConfig.Teleport = value; break;
            default: return;
        }
        WaystoneRuntimeConfig.Save();
        if (!value) WaystoneGui.Close();
        Log.Out("[ULWaystone] 运行时开关：" + id + "=" + value);
    }
}
#endif

#if STANDALONE
// The standalone build has no IModApi entry point (ULWaystoneInit is
// integrated-only), so the SPEC completion marker -- a version line in the
// game log -- is emitted here instead, once, when this assembly is loaded.
static class ULMWaystoneStandaloneBoot
{
    static ULMWaystoneStandaloneBoot()
    {
        Log.Out("[ULWaystone] v3.7.3 standalone built；圆角改真九宫格（同心环描边，不再整幅拉伸）；E 键直跳 Hub 页签，无旧面板回退");
    }

    internal static void Touch()
    {
    }
}
#endif

namespace ULWaystone
{
    // store

    /// <summary>Save-file backed list of registered waystones.</summary>
    public static class WaystoneStore
    {
        private const string FileName = "ulmWaystones.xml";
        private const string Tag = "[ULWaystone] ";

        private static List<WaystoneEntry> list;
        private static string cachedPath;

        public static string FilePath
        {
            get
            {
                if (cachedPath == null)
                {
                    string dir = GameIO.GetSaveGameDir();
                    cachedPath = Path.Combine(dir, FileName);
                }
                return cachedPath;
            }
        }

        public static List<WaystoneEntry> All
        {
            get
            {
                EnsureLoaded();
                return list;
            }
        }

        private static void EnsureLoaded()
        {
            if (list != null)
            {
                return;
            }

            list = new List<WaystoneEntry>();
            try
            {
                string p = FilePath;
                if (File.Exists(p))
                {
                    string xml = File.ReadAllText(p, Encoding.UTF8);
                    list = WaystoneCore.Deserialize(xml);
                    Log.Out(Tag + "loaded " + list.Count + " waystone(s) from " + p);
                }
                else
                {
                    Log.Out(Tag + "no store yet (" + p + ")");
                }
            }
            catch (Exception e)
            {
                Log.Warning(Tag + "load failed: " + e.Message);
                list = new List<WaystoneEntry>();
            }
        }

        public static void Save()
        {
            try
            {
                EnsureLoaded();
                string p = FilePath;
                string dir = Path.GetDirectoryName(p);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(p, WaystoneCore.Serialize(list), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Log.Warning(Tag + "save failed: " + e.Message);
            }
        }

        // v3.7.0: placing a waystone now registers it on the spot, and a prefab/POI
        // paste fires OnBlockAdded once per block -- that would be hundreds of writes
        // to one file inside a single frame. Everything that changes the list marks it
        // dirty; the actual write happens once per frame, on the server only, from the
        // GameManager.Update pump registered below.
        private static bool dirty;

        /// <summary>True when the list changed since the last write.</summary>
        public static bool Dirty
        {
            get { return dirty; }
        }

        // True only after the Update pump is really hooked. When the hook fails
        // (Harmony absent, GameManager.Update missing) the flag stays false and
        // MarkDirty writes immediately -- otherwise the change would sit in memory
        // and vanish with the process.
        private static bool pumpActive;

        public static void SetPumpActive(bool _active)
        {
            pumpActive = _active;
        }

        /// <summary>Mark the list as changed; the Update pump writes it out once.</summary>
        public static void MarkDirty()
        {
            dirty = true;
            if (!pumpActive)
            {
                SaveIfDirty();
            }
        }

        /// <summary>Write only when something changed. Called from the Update pump.</summary>
        public static void SaveIfDirty()
        {
            if (!dirty)
            {
                return;
            }
            dirty = false;
            Save();
        }

        /// <summary>Drop the in-memory copy so the next access re-reads the file
        /// (a different save game may have been loaded in the meantime).</summary>
        public static void Reset()
        {
            list = null;
            cachedPath = null;
            dirty = false;
        }
    }

    // block

    /// <summary>
    /// The waystone block.
    ///
    /// v2.1.0: switched to the activation-command model that every interactive
    /// vanilla/UL block uses (BlockULM_Decor, BlockULM_Campfire, ...). v2.0.0
    /// returned false from HasBlockActivationCommands and relied on the
    /// command-less OnBlockActivated overload; in game that never fired, so
    /// pressing E did nothing. Now the block publishes one command and handles
    /// it by name, which is the path the engine actually walks.
    /// </summary>
    public class BlockULMWaystone : Block
    {
#if STANDALONE
        /// <summary>Pins the standalone boot banner to the first block class touch.</summary>
        static BlockULMWaystone()
        {
            ULMWaystoneStandaloneBoot.Touch();
            EnsureSavePump();
        }
#endif

        /// <summary>Name of the single activation command.</summary>
        public const string CommandUse = "ulmWaystoneUse";

        /// <summary>
        /// v3.3.0: the "hold E" command. BlockWorkstation..ctor builds the same
        /// pair -- one plain command plus one take command -- and the engine turns
        /// the take entry into a hold-to-pick-up prompt once its activateTime is
        /// set. The text is our own key rather than vanilla's "take" because the
        /// base game ships no localization for that string.
        /// </summary>
        public const string CommandTake = "ulmWaystoneTake";

        /// <summary>Hold duration used when blocks.xml has no usable TakeDelay.</summary>
        private const float DefaultTakeDelay = 2f;

        /// <summary>
        /// v3.3.0: how long E must be held to take the stone back, in seconds.
        /// Block itself has no TakeDelay field -- each block class that wants one
        /// declares and parses its own (BlockWorkstation does exactly this), so
        /// this mirrors that: seed it, then let Properties override it.
        /// </summary>
        private float takeDelay = DefaultTakeDelay;

        // NOTE: deliberately no "cmds" field here. Block already declares
        // "BlockActivationCommand[] cmds" and Block.HasBlockActivationCommands /
        // GetBlockActivationCommands read it, so filling in the inherited field is
        // exactly what vanilla blocks do (declaring our own would just shadow it,
        // which is what compiler warning CS0108 flagged).
        public override void Init()
        {
            base.Init();

            // Same two lines BlockWorkstation.Init() uses for its own TakeDelay.
            takeDelay = DefaultTakeDelay;
            Properties.ParseFloat("TakeDelay", ref takeDelay);

            cmds = BuildCommands();

            // v3.0.0: this is the only entry point the engine is guaranteed to
            // call for us, so the self-drawn menu host is created from here.
            WaystoneGui.EnsureHost();

            Log.Out("[ULWaystone] BlockULMWaystone.Init() ok; takeDelay=" + takeDelay.ToString());
        }

        /// <summary>
        /// v2.2.0: publish that this block has an activation command.
        ///
        /// This is only half the story. For E to reach OnBlockActivated the block
        /// must ALSO be focusable, and focusability comes from the "sight" flag in
        /// the block's Collide property -- see Config\blocks.xml. graveStone01 ships
        /// Collide="movement,melee,bullet,arrow,rocket" without sight, which is why
        /// every version up to v2.1.0 opened nothing at all.
        /// </summary>
        public override bool HasBlockActivationCommands(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            return true;
        }

        /// <summary>
        /// v3.3.0: two commands, like the workbench.
        ///
        /// Short press E walks the first entry, holding E walks the second. The
        /// engine only offers a hold when activateTime is positive, so the take
        /// entry is seeded from TakeDelay in blocks.xml (<property name="TakeDelay"
        /// value="2" />, the same property ulmWorkstationMaster uses).
        /// </summary>
        private BlockActivationCommand[] BuildCommands()
        {
            BlockActivationCommand use = new BlockActivationCommand(CommandUse, "sign", true, false, "");
            BlockActivationCommand take = new BlockActivationCommand(CommandTake, "hand", false, false, "");
            take.activateTime = (takeDelay > 0f) ? takeDelay : DefaultTakeDelay;
            return new BlockActivationCommand[] { use, take };
        }

        public override string GetActivationText(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            return Localization.Get("ulmWaystoneUse");
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            if (cmds == null || cmds.Length < 2)
            {
                cmds = BuildCommands();
            }

            // GetBlockActivationCommands is polled while the block is focused, which
            // makes it the right place to keep the take option honest: no TakeDelay
            // in blocks.xml means the stone cannot be picked up.
            cmds[1].enabled = takeDelay > 0f;
            return cmds;
        }

        public override bool OnBlockActivated(string _commandName, WorldBase _world, int _clrIdx, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            if (_player == null)
            {
                return false;
            }
            if (!WaystoneGui.RunningMenuAllowed()) WaystoneGui.Close();
            if (_commandName == CommandUse)
            {
                return OpenMenu(_blockPos, _player);
            }
            if (_commandName == CommandTake)
            {
                return PickUp(_clrIdx, _blockPos, _blockValue, _player);
            }
            return false;
        }

        /// <summary>
        /// v3.3.0: hold E to take the stone back into the pack. Same three steps
        /// the vanilla workbench performs at the end of its timer -- hand the item
        /// over (dropping it if the pack is full), then clear the block. The
        /// network entry is reaped by OnBlockRemoved, which SetBlockRPC triggers.
        /// </summary>
        private static bool PickUp(int _clrIdx, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            World world = _player.world;
            if (world == null)
            {
                return false;
            }

            ItemValue give = _blockValue.ToItemValue();
            ItemStack stack = new ItemStack(give, 1);

            LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(_player);
            if (ui != null && ui.xui != null && ui.xui.PlayerInventory != null)
            {
                if (!ui.xui.PlayerInventory.AddItem(stack))
                {
                    ui.xui.PlayerInventory.DropItem(stack);
                }
            }

            Log.Out("[ULWaystone] picked up waystone at " + _blockPos.ToString()
                + " as " + ((give == null) ? "<null>" : give.ItemClass.Name));

            world.SetBlockRPC(_clrIdx, _blockPos, BlockValue.Air);
            return true;
        }

        /// <summary>
        /// v2.5.0: leaving a waystone in the network after the player picks it up was
        /// the second half of the "I removed the stone and it is still listed" report.
        /// Reaping it here -- at the moment the block actually leaves the world -- is
        /// exact, and avoids polling world blocks in Refresh() where an unloaded chunk
        /// would read back as air and quietly delete a distant, perfectly good stone.
        /// </summary>
        public override void OnBlockRemoved(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue)
        {
            base.OnBlockRemoved(_world, _chunk, _blockPos, _blockValue);

            Log.Out("[ULWaystone] block removed at " + _blockPos.ToString());
            if (ULWaystone.WaystoneCore.Remove(ULWaystone.WaystoneStore.All, _blockPos.x, _blockPos.y, _blockPos.z))
            {
                // v3.7.0: no longer one File.WriteAllText per block -- the list is
                // marked dirty and the Update pump writes it once, on the server.
                ULWaystone.WaystoneStore.MarkDirty();
                Log.Out("[ULWaystone] unregistered " + _blockPos.ToString() + " from the network");
            }
        }

        /// <summary>
        /// v3.7.0: a placed waystone registers itself the moment it lands.
        ///
        /// The engine calls this once on the server and once on the client for the
        /// same placement (Chunk.cs:2411-2420 fires it inside the block-change path
        /// that SetBlockRPC replays everywhere), so registration has to be
        /// idempotent -- WaystoneCore.Set (:350) returns the existing entry when the
        /// position is already listed (:358-366), which is what keeps the two calls
        /// from producing duplicates. No extra block check is needed: the engine
        /// invokes this override through the Block instance that the placed
        /// BlockValue resolves to, and the only instance of this class is the one
        /// built from our blocks.xml entry.
        ///
        /// Prefab/POI pasting calls this per block (Prefab.cs:5055); world generation
        /// does not. That is why the write is deferred to the Update pump instead of
        /// happening right here.
        /// </summary>
        public override void OnBlockAdded(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
        {
            base.OnBlockAdded(_world, _chunk, _blockPos, _blockValue, _addedByPlayer);

            List<WaystoneEntry> entries = ULWaystone.WaystoneStore.All;
            int before = entries.Count;
            ULWaystone.WaystoneCore.Set(entries, _blockPos.x, _blockPos.y, _blockPos.z, null);

            if (entries.Count != before)
            {
                Log.Out("[ULWaystone] placed-registered at " + _blockPos.ToString() + " (network now " + entries.Count + " stone(s))");
            }

            ULWaystone.WaystoneStore.MarkDirty();
        }

        // save pump

        private static bool pumpTried;

        /// <summary>
        /// v3.7.0: one hook, registered once, that flushes the dirty list on the
        /// server at the end of a frame -- the module has no per-frame tick of its
        /// own (WaystoneGui's Update only exists while the menu instance is alive),
        /// so GameManager.Update is the only always-on driver available.
        /// </summary>
        internal static void EnsureSavePump()
        {
            if (pumpTried)
            {
                return;
            }
            pumpTried = true;
            try
            {
                System.Reflection.MethodInfo tick = typeof(GameManager).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (tick == null)
                {
                    Log.Warning("[ULWaystone] GameManager.Update not found; waystone store writes are immediate");
                    return;
                }
                // Harmony is loaded into the game by 0_TFP_Harmony and is not in the
                // reference set of this build (build.ps1 stays untouched), so it is
                // reached by reflection: new HarmonyLib.Harmony(id).Patch(orig, null, postfix).
                Type harmonyType = FindHarmony();
                if (harmonyType == null)
                {
                    Log.Warning("[ULWaystone] HarmonyLib not loaded; waystone store writes are immediate");
                    return;
                }
                object harmony = Activator.CreateInstance(harmonyType, new object[] { "zzz.ulwaystone.savepump" });
                System.Reflection.MethodInfo patch = harmonyType.GetMethod("Patch", new Type[] { typeof(System.Reflection.MethodBase), typeof(System.Reflection.MethodInfo), typeof(System.Reflection.MethodInfo) });
                if (harmony == null || patch == null)
                {
                    Log.Warning("[ULWaystone] HarmonyLib.Patch not found; waystone store writes are immediate");
                    return;
                }
                patch.Invoke(harmony, new object[] { tick, null, typeof(BlockULMWaystone).GetMethod("AfterGameManagerUpdate", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic) });
                ULWaystone.WaystoneStore.SetPumpActive(true);
                Log.Out("[ULWaystone] store save pump hooked on GameManager.Update");
            }
            catch (Exception e)
            {
                Log.Warning("[ULWaystone] store save pump hook failed: " + e.Message);
            }
        }

        private static Type FindHarmony()
        {
            System.Reflection.Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType("HarmonyLib.Harmony", false);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static void AfterGameManagerUpdate()
        {
            if (!ULWaystone.WaystoneStore.Dirty)
            {
                return;
            }
            if (!SavingAllowed())
            {
                return;
            }
            ULWaystone.WaystoneStore.SaveIfDirty();
        }

        /// <summary>Only the server owns the save file; clients keep the list in memory.</summary>
        private static bool SavingAllowed()
        {
            ConnectionManager connection = SingletonMonoBehaviour<ConnectionManager>.Instance;
            return connection != null && connection.IsServer;
        }

        /// <summary>Opens the waystone menu. Shared with the legacy overload.</summary>
        public static bool OpenMenu(Vector3i _blockPos, EntityPlayerLocal _player)
        {
            // v3.0.0: the XUi window is no longer used. Opening it worked, but
            // no click ever reached a handler inside it, so the menu is drawn
            // with immediate-mode GUI instead -- see WaystoneGui.cs.
            if (_player == null || !WaystoneGui.RunningMenuAllowed())
            {
                WaystoneGui.Close();
                return false;
            }

            // v3.7.3: the control centre owns the window. Point the module at the
            // block first, then ask the Hub to show its own waystone tab. There is
            // deliberately NO fallback to the in-world panel: with a fallback the
            // root cause of a broken hand-over stayed invisible (the module kept
            // opening its own window and looked healthy while the E key never
            // reached the Hub). A missing entry point is now a loud error.
            WaystoneGui.HubAttachPlayer(_player);
            string why;
            if (!WaystoneGui.HubEnter(_blockPos.x, _blockPos.y, _blockPos.z, out why))
            {
                Log.Error("[ULWaystone] waystone menu cannot open: " + why);
                return false;
            }
            if (!TryRequestHubTab(HubTabId))
            {
                Log.Error("[ULWaystone] Hub entry point missing; the waystone menu cannot open");
                return false;
            }
            Log.Out("[ULWaystone] menu handed over to hub tab '" + HubTabId + "' for " + _blockPos.ToString());
            return true;
        }

        /// <summary>Hub entry point id used both here and by the provider.</summary>
        public const string HubTabId = "waystone";

        // v3.7.3: only HITS are cached. A miss must never be cached either, because
        // the Hub assembly is loaded by the mod loader in its own order and may not
        // exist yet on the first press -- a cached "not found" would then poison the
        // rest of the session.
        private static MethodInfo hubRequestTab;
        private static string hubRequestTabAsm;

        /// <summary>
        /// Reflects HubApi.RequestTab(string) and calls it. The Hub is a separate
        /// assembly this module must not reference at compile time (it may be
        /// absent), so the lookup is done by SIMPLE type name: the Hub side declares
        /// it as Hub.Api.HubApi, and Assembly.GetType("HubApi") -- the full-name
        /// lookup used in v3.7.2 -- could never match that.
        /// </summary>
        private static bool TryRequestHubTab(string _id)
        {
            try
            {
                if (hubRequestTab == null)
                {
                    hubRequestTab = FindHubRequestTab();
                }
                if (hubRequestTab == null)
                {
                    return false;
                }
                hubRequestTab.Invoke(null, new object[1] { _id });
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("[ULWaystone] hub tab request failed: " + ex.Message);
                hubRequestTab = null;
                return false;
            }
        }

        /// <summary>
        /// Scans every loaded assembly for a class whose SIMPLE name is HubApi and
        /// takes its public static RequestTab(string). GetTypes() throws
        /// ReflectionTypeLoadException when an assembly cannot resolve some of its
        /// references; the partially loaded types (ex.Types) are still usable, so the
        /// scan continues instead of giving up on that assembly.
        /// </summary>
        private static MethodInfo FindHubRequestTab()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (asm == null)
                {
                    continue;
                }
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch (Exception)
                {
                    continue;
                }
                if (types == null)
                {
                    continue;
                }
                for (int j = 0; j < types.Length; j++)
                {
                    Type t = types[j];
                    if (t == null || !t.IsClass || t.Name != "HubApi")
                    {
                        continue;
                    }
                    MethodInfo m = t.GetMethod("RequestTab", BindingFlags.Public | BindingFlags.Static, null, new Type[1] { typeof(string) }, null);
                    if (m != null)
                    {
                        hubRequestTabAsm = asm.GetName().Name;
                        Log.Out("[ULWaystone] hub entry point found in assembly " + hubRequestTabAsm + "");
                        return m;
                    }
                }
            }
            return null;
        }
    }

}

// Deliberately OUTSIDE namespace ULWaystone.
//
// buffs.xml references this class as
//     action="MinEventActionULMWaystoneRecall,ULWaystone"
// The engine resolves buff actions with Type.GetType("<name>,<assembly>"),
// which does NOT search namespaces. While the class sat inside
// namespace ULWaystone the lookup failed and the game logged
//     WRN Type:ULMWaystoneRecall,ULWaystone was missing when we looked it up
//         via Type.GetType()
//     INF Unable to find class: MinEventActionULMWaystoneRecall,ULWaystone
// so the recall charm was completely inert -- not even the screen fade that
// v2.0.0's CallGameEvent produced. UL's own actions (ULM_NotifyMissingItem,
// ULM_SkillUp, ...) all live in the global namespace for exactly this reason.

/// <summary>
/// Custom buff action behind the recall charm.
///
/// v2.0.0 used the vanilla gameevent action TeleportToSpecial/Bedroll, which
/// bailed out silently whenever the player had no respawn point -- that is why
/// the screen faded to black and the player stayed put. This action does the
/// lookup itself: the home stone first, then the oldest waystone still standing.
/// </summary>
public class MinEventActionULMWaystoneRecall : MinEventActionBase
{
    private const string Tag = "[ULWaystone] ";

    public override void Execute(MinEventParams _params)
    {
        if (!WaystoneGui.RunningRecallAllowed()) return;
        EntityPlayerLocal p = _params.Self as EntityPlayerLocal;
        if (p == null)
        {
            return;
        }

        Vector3 dest;
        if (!TryFindRecallTarget(p, out dest))
        {
            Log.Out(Tag + "recall failed: no waystone registered");
            return;
        }

        // v3.4.1: pull the destination chunk up before moving. A block in an
        // unloaded chunk reads back as air, so the landing column can only be
        // guessed from the stone's own Y -- and the vertical snap that runs
        // right after the teleport needs a real ground height to snap to.
        p.world.GetChunkSync(new Vector3i(((int)dest.x) >> 4, 0, ((int)dest.z) >> 4));

        // v3.4.1: the second parameter is _onlyIfNotFlying, and passing true
        // made the whole teleport a no-op whenever the player was flying --
        // EntityPlayerLocal::TeleportToPosition reads it first and returns
        // before moving anything (IL_0000 ldarg.2 / brfalse IL_0010 /
        // ldfld Entity::IsFlyMode / brtrue IL_0068). The log line below still
        // printed, so the charm looked like it had worked while the player
        // never moved -- reported as "drank the potion and stayed put, ended up
        // flying back myself". A recall means "take me home from wherever I am,
        // flying or not", so this has to be false.
        p.TeleportToPosition(dest, false, null);
        Audio.Manager.PlayInsidePlayerHead("ui_waypoint_add", -1, 0f, false, false);
        Log.Out(Tag + "recalled to " + dest.ToString() + " (chunk loaded, fly mode ignored)");
    }

    /// <summary>
    /// v3.2.0 priority order: the stone the player marked as home, then the
    /// oldest waystone still standing. Nothing else.
    ///
    /// v3.1.0 slid the respawn point in between those two and that turned out to
    /// be the opposite of what the player wanted: they marked a home stone, drank
    /// the charm, and were flown to a bed somewhere else instead. The network
    /// exists so the player decides where it lands, so the bed is gone from this
    /// code path entirely.
    /// </summary>
    public static bool TryFindRecallTarget(EntityPlayerLocal _player, out Vector3 _dest)
    {
        if (!WaystoneGui.RunningRecallAllowed()) { _dest = Vector3.zero; return false; }
        _dest = Vector3.zero;

        List<ULWaystone.WaystoneEntry> all = ULWaystone.WaystoneStore.All;

        // 1. Explicit home. It still has to be standing -- a home the player tore
        //    down falls through to the next stone instead of teleporting them into air.
        if (all != null)
        {
            for (int i = 0; i < all.Count; i++)
            {
                ULWaystone.WaystoneEntry e = all[i];
                if (e == null || !e.Home)
                {
                    continue;
                }

                if (BlockAlive(_player, e.X, e.Y, e.Z))
                {
                    Log.Out(Tag + "recall target: home " + e.Name + " " + e.Key);
                    _dest = FindLanding(_player.world, e.X, e.Y, e.Z);
                    return true;
                }

                Log.Out(Tag + "home waystone " + e.Name + " is gone; falling through to the next stone");
            }
        }

        // 2. Oldest waystone that is still there.
        //    v2.4.0 bug 2: the player was recalled to a waystone they had already
        //    torn down. A saved entry is only a coordinate -- nothing revalidates it
        //    against the world -- so walk the list and take the first block that is
        //    actually still there.
        if (all != null)
        {
            for (int i = 0; i < all.Count; i++)
            {
                ULWaystone.WaystoneEntry e = all[i];
                if (e == null)
                {
                    continue;
                }
                if (!BlockAlive(_player, e.X, e.Y, e.Z))
                {
                    Log.Out(Tag + "skipping dead waystone " + e.Name + " at " + e.X + ", " + e.Y + ", " + e.Z);
                    continue;
                }
                _dest = FindLanding(_player.world, e.X, e.Y, e.Z);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// v2.4.0: is a waystone block still standing at those coordinates?
    /// Returns true when the question cannot be answered (no world yet) so a
    /// transient failure never silently swallows a recall.
    ///
    /// v3.4.0: that same courtesy now covers stones that are merely far away.
    /// A block in an unloaded chunk reads back as air, so the old check called
    /// every distant stone "torn down" and the recall charm did nothing at all
    /// when the player was out in the field -- which is exactly the moment a
    /// recall is wanted. The store already reaps stones as they are removed
    /// (see OnBlockRemoved), so a stone too far away to judge is trusted, and
    /// only a stone close enough that its chunk must be loaded is checked
    /// against the world.
    /// </summary>
    public static bool BlockAlive(EntityPlayerLocal _player, int _x, int _y, int _z)
    {
        if (_player == null || _player.world == null)
        {
            return true;
        }

        if (!CloseEnoughToJudge(_player, _x, _z))
        {
            return true;
        }

        BlockValue bv = _player.world.GetBlock(new Vector3i(_x, _y, _z));
        if (bv.isair || bv.Block == null)
        {
            return false;
        }
        return bv.Block.GetBlockName() == "ulmWaystonePlace";
    }

    /// <summary>
    /// v3.4.0: how close a stone has to be before its block is worth reading,
    /// in blocks. Kept well under the smallest sane view distance (4 chunks =
    /// 64 blocks), so "yes" means the chunk is loaded for certain and the block
    /// read can be believed. Everything beyond falls back to the registry.
    /// </summary>
    private const float JudgeRadius = 48f;

    private static bool CloseEnoughToJudge(EntityPlayerLocal _player, int _x, int _z)
    {
        Vector3 pp = _player.position;
        return WaystoneCore.IsNear(_x, _z, pp.x, pp.z, JudgeRadius);
    }

    /// <summary>Land the player just above the centre of a block.</summary>
    public static Vector3 Landing(int _x, int _y, int _z)
    {
        return new Vector3(_x + 0.5f, _y + 1.02f, _z + 0.5f);
    }

    /// <summary>How many rings of neighbours FindLanding searches.</summary>
    private const int LandingSearchRadius = 3;

    /// <summary>How far up and down each candidate column is probed.</summary>
    private const int LandingVerticalRange = 3;

    /// <summary>
    /// v3.3.0: recalls used to drop the player onto the stone itself, so they
    /// arrived standing on the monument (and the stone is solid, so it read as
    /// being teleported into it). Walk outwards ring by ring and take the first
    /// neighbouring column that has solid ground under it and two clear blocks of
    /// headroom, landing the player there instead.
    ///
    /// Falls back to the stone's own column if nothing nearby qualifies, so a
    /// recall is never quietly cancelled.
    /// </summary>
    public static Vector3 FindLanding(WorldBase _world, int _x, int _y, int _z)
    {
        if (!WaystoneGui.RunningTravelAllowed()) return Vector3.zero;
        // v3.4.0: when the stone's chunk is not loaded every column reads back
        // as air, so the ring search below would grind through 343 block reads
        // and reject all of them before falling back anyway. Skip straight to
        // the fallback in that case -- and skip it loudly, because "landed on
        // the stone" and "found a nice spot beside it" are worth telling apart
        // in the log.
        if (_world != null && _world.GetBlock(new Vector3i(_x, _y, _z)).isair)
        {
            Log.Out(Tag + "waystone chunk not loaded; landing on the stone");
            return Landing(_x, _y, _z);
        }

        if (_world != null)
        {
            for (int r = 1; r <= LandingSearchRadius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        // Only the outer ring is new; the inner one was searched already.
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
                        {
                            continue;
                        }

                        int px = _x + dx;
                        int pz = _z + dz;

                        for (int dy = LandingVerticalRange; dy >= -LandingVerticalRange; dy--)
                        {
                            int py = _y + dy;
                            if (CanStandAt(_world, px, py, pz))
                            {
                                Log.Out(Tag + "landing at " + px + ", " + py + ", " + pz
                                    + " (stone " + _x + ", " + _y + ", " + _z + ")");
                                return Landing(px, py, pz);
                            }
                        }
                    }
                }
            }
        }

        Log.Out(Tag + "no clear spot near " + _x + ", " + _y + ", " + _z + "; landing on the stone");
        return Landing(_x, _y, _z);
    }

    /// <summary>
    /// Can a player stand with their feet at this block? Solid ground below, two
    /// blocks of air above. Grass, flowers and the like report as solid blocks but
    /// are terrain decoration and cannot actually be stood on, so they are out.
    /// Unloaded chunks read back as air and are therefore never chosen, which is
    /// the safe direction to fail in.
    /// </summary>
    private static bool CanStandAt(WorldBase _world, int _x, int _y, int _z)
    {
        BlockValue ground = _world.GetBlock(_x, _y - 1, _z);
        if (ground.isair || ground.Block == null || ground.Block.IsTerrainDecoration)
        {
            return false;
        }

        if (!_world.GetBlock(_x, _y, _z).isair)
        {
            return false;
        }

        if (!_world.GetBlock(_x, _y + 1, _z).isair)
        {
            return false;
        }

        return true;
    }
}
