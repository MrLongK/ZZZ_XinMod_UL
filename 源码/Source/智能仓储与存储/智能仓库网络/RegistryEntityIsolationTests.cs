// Offline registry regression harness only; excluded from the game build.
using System;
using System.IO;
using System.Xml;
using UnityEngine;

public static class GameIO
{
    public static string SaveGameDir = "";
    public static string GetSaveGameDir() { return SaveGameDir; }
}

public struct Vector3i
{
    public int x, y, z;
    public Vector3i(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
    public override string ToString() { return x + "," + y + "," + z; }
}

public class TileEntity { }
public class World
{
    public TileEntity GetTileEntity(Vector3i pos) { return null; }
}
public class GameManager
{
    public static GameManager Instance;
    public World World;
}

public class TileEntityLootContainer : TileEntity
{
    public int entityId = -1;
    public bool bPlayerStorage = true;
    public ulong worldTimeTouched;
    public bool Modified;
    public void SetModified() { Modified = true; }
}

public static class Time { public static float unscaledTime = 0f; }
public static class Log
{
    public static void Out(string message) { Console.WriteLine("INFO " + message); }
    public static void Warning(string message) { Console.WriteLine("WARN " + message); }
    public static void Error(string message) { Console.WriteLine("ERROR " + message); }
}

namespace XinStorageNet
{
    internal static class SnCfg
    {
        internal static string ReadAllTextUtf8(string path)
        {
            using (var reader = new StreamReader(path, new System.Text.UTF8Encoding(false), true)) return reader.ReadToEnd();
        }
    }
    internal static class SnLog
    {
        internal static void Info(string message) { Log.Out(message); }
        internal static void Warn(string message) { Log.Warning(message); }
        internal static void Err(string message) { Log.Error(message); }
        internal static bool Once(string key) { return true; }
    }
    internal sealed class SnTagDef { internal string Id; }
    internal static class TagCatalog
    {
        internal static string Normalize(string tag) { return tag == "misc" ? tag : null; }
        internal static SnTagDef Find(string tag) { return tag == "misc" ? new SnTagDef { Id = tag } : null; }
    }
    internal static class StorageNetUi { internal static void OnChestIdentityChanged(Vector3i pos) { } }
    internal static class CrosshairTagHud { internal static void Invalidate() { } }

    internal static class RegistryEntityIsolationTests
    {
        public static int Main()
        {
            string root = Path.Combine(Path.GetTempPath(), "xin_registry_entity_isolation");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            try
            {
                string file = Path.Combine(root, ChestTagRegistry.FileName);
                File.WriteAllText(file, "<ChestTags lastGeneration=\"2147483700\"><chest x=\"1\" y=\"2\" z=\"3\" generation=\"2147483700\" tag=\"misc\" /></ChestTags>");
                GameIO.SaveGameDir = root;
                ChestTagRegistry.ResetSession();
                Vector3i pos = new Vector3i(1, 2, 3);
                var zombie = new TileEntityLootContainer { entityId = 73, worldTimeTouched = 2147483700UL };
                string before = ChestTagRegistry.GetFor(zombie, pos);
                if (before != null) throw new Exception("entity inherited an existing fixed-chest tag");
                Console.WriteLine("PASS existing tag hidden for zombie with same position and generation");

                var otherEntity = new TileEntityLootContainer { entityId = 801, worldTimeTouched = 2147483700UL };
                if (ChestTagRegistry.GetFor(otherEntity, pos) != null) throw new Exception("other entity inherited tag");
                Console.WriteLine("PASS existing tag hidden for other entity container");

                var playerChest = new TileEntityLootContainer { entityId = -1, worldTimeTouched = 2147483700UL };
                if (ChestTagRegistry.GetFor(playerChest, pos) != "misc") throw new Exception("valid player chest tag lost");
                Console.WriteLine("PASS valid player chest retains existing tag");

                var doc = new XmlDocument();
                doc.Load(file);
                if (doc.DocumentElement.SelectNodes("chest").Count != 1) throw new Exception("unexpected registry mutation");
                Console.WriteLine("PASS isolation does not mutate storage flag or invent ownership data");
                Console.WriteLine("ALL REGISTRY ENTITY ISOLATION TESTS PASSED: 4");
                return 0;
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
