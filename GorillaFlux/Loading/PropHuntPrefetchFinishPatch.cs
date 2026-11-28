using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class PropHuntPrefetchFinishPatch
{
    private static MethodBase? TargetMethod()
    {
        var type = AccessTools.TypeByName("PropHuntPools");
        return type == null ? null : AccessTools.DeclaredMethod(type, "_HandleOnTitleDataPropsListLoaded");
    }

    private static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();
    private static void Postfix(long __state) => PluginRuntime.Current?.PropHuntPrefetch.FinishTitleData(__state);
}
