using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;
[HarmonyPatch]
internal static class ModioStartupTimingPatch
{
    private const double SlowCallThresholdMs = 50d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var mod = AccessTools.TypeByName("Modio.Mods.Mod");
        var modObject = AccessTools.TypeByName("Modio.API.SchemaDefinitions.ModObject");
        if (mod == null || modObject == null)
            yield break;
        var constructor = AccessTools.Constructor(mod, new[] { modObject });
        if (constructor != null)
            yield return constructor;
        var apply = AccessTools.DeclaredMethod(mod, "ApplyDetailsFromModObject", new[] { modObject });
        if (apply != null)
            yield return apply;
        var cache = AccessTools.TypeByName("Modio.Caching.ModCache");
        if (cache != null)
        {
            var getMod = AccessTools.DeclaredMethod(cache, "GetMod", new[] { modObject });
            if (getMod != null)
                yield return getMod;
        }
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(MethodBase __originalMethod, long __state)
    {
        var elapsedMs = (Stopwatch.GetTimestamp() - __state) * 1000d / Stopwatch.Frequency;
        if (elapsedMs >= SlowCallThresholdMs)
            PluginRuntime.Current?.LogSlowStartupCall(__originalMethod.DeclaringType?.FullName + "." + __originalMethod.Name, elapsedMs);
    }
}
