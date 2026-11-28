using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class PropHuntPrefetchStartPatch
{
    private static MethodBase? TargetMethod()
    {
        var type = AccessTools.TypeByName("PropHuntPools");
        return type == null ? null : AccessTools.DeclaredMethod(type, "StartInitializingPropsList");
    }

    private static void Postfix(object __1) => PluginRuntime.Current?.PropHuntPrefetch.Begin(__1);
}
