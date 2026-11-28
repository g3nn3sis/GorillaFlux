using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class KidPlayerDataTaskTimingPatch
{
    private static MethodBase? TargetMethod()
    {
        var manager = AccessTools.TypeByName("KIDManager");
        return manager == null ? null : AccessTools.DeclaredMethod(manager, "TryGetPlayerData", new[] { typeof(bool) });
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(Task __result, long __state)
    {
        PluginRuntime.Current?.Startup.ObserveTask(__result, "kid-player-data", __state);
    }
}

