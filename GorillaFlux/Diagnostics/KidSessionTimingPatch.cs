using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class KidSessionTimingPatch
{
    private const double SlowCallThresholdMs = 100d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var sessionType = AccessTools.TypeByName("TMPSession");
        if (sessionType == null)
            yield break;

        var setPermissions = AccessTools.DeclaredMethod(sessionType, "SetOptInPermissions", new[] { typeof(string[]) });
        if (setPermissions != null)
            yield return setPermissions;

        var getPermissions = AccessTools.DeclaredMethod(sessionType, "GetOptedInPermissions");
        if (getPermissions != null)
            yield return getPermissions;
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(MethodBase __originalMethod, long __state)
    {
        var elapsedMs = (Stopwatch.GetTimestamp() - __state) * 1000d / Stopwatch.Frequency;
        if (elapsedMs >= SlowCallThresholdMs)
            PluginRuntime.Current?.LogSlowKidMethod(__originalMethod.Name, elapsedMs);
    }
}
