// Offline test doubles only; excluded from the game build.
using System;

namespace XinStorageNet
{
    internal static class SnLog
    {
        internal static void Info(string message) { Console.WriteLine(message); }
        internal static void Err(string message) { Console.Error.WriteLine(message); }
    }
    internal static class StorageNetUi
    {
        internal static void OnChestIdentityChanged(Vector3i pos) { }
    }
    internal static class ChestTagRegistry
    {
        internal static void OnPlaced(TileEntityLootContainer loot, Vector3i pos) { }
        internal static void EnsureLoaded(string who) { }
        internal static void RemoveIfGeneration(Vector3i pos, uint generation) { }
    }
}
