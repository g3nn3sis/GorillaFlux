using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;
[HarmonyPatch]
internal static class KidPlayerDataConstructorTimingPatch
{
    private static MethodBase? TargetMethod()
    {
        var data = AccessTools.TypeByName("GetPlayerData_Data");
        if (data == null)
            return null;
        foreach (var constructor in data.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            if (constructor.GetParameters().Length == 2)
                return constructor;
        return null;
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(long __state)
    {
        PluginRuntime.Current?.Startup.ObserveCall("kid-player-data-constructor", __state);
    }
}
