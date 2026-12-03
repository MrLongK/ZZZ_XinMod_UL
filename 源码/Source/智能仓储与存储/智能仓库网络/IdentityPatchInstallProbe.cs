// Offline install probe only. Loads game DLLs in the desktop CLR; never runs the game.
using System;
using System.Reflection;
using HarmonyLib;
using XinStorageNet;

internal static class IdentityPatchInstallProbe
{
    public static int Main()
    {
        try
        {
            var harmony = new Harmony("XinStorageNet.ContainerLabel.InstallProbe");
            int failed;
            int installed = ChestIdentityPatches.Install(harmony, out failed);
            if (installed != 4 || failed != 0)
                throw new Exception("unexpected install result " + installed + "/" + failed);
            var patched = harmony.GetPatchedMethods();
            int count = 0;
            foreach (MethodBase method in patched)
            {
                count++;
                Console.WriteLine("PATCHED " + method.DeclaringType.FullName + "." + method.Name);
            }
            if (count != 4) throw new Exception("patched method count " + count);
            Console.WriteLine("IDENTITY INSTALL PROBE PASSED: 4/4");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine(e.ToString());
            return 1;
        }
    }
}
