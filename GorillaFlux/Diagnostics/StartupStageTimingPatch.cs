using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class StartupStageTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var targets = new[]
        {
            "PersistLog|OnEnable",
            "PersistLog+<OnEnable>d__4|MoveNext",
            "LocalisationManager|Awake",
            "LocalisationManager|InitialiseLocTables",
            "LocalisationManager|CacheLocTables",
            "GorillaTagger|Awake",
            "GorillaTagger|Start",
            "GorillaNetworking.GorillaComputer|Awake",
            "GorillaNetworking.GorillaComputer|Initialise",
            "GorillaNetworking.PhotonNetworkController|Awake",
            "GorillaNetworking.PhotonNetworkController|Start",
            "GorillaNetworking.PlayFabAuthenticator|Awake",
            "GorillaNetworking.PlayFabTitleDataCache|LoadDataFromFile",
            "PropHuntPools|StartInitializingPropsList",
            "PropHuntPools|_HandleOnTitleDataPropsListLoaded",
            "GTFileLog+FLogInstance|PruneOldFlogFiles",
            "KIDManager|Awake",
            "KIDManager|Start"
        };
        foreach (var target in targets)
        {
            var separator = target.IndexOf('|');
            var type = AccessTools.TypeByName(target.Substring(0, separator));
            var method = type == null ? null : AccessTools.DeclaredMethod(type, target.Substring(separator + 1));
            if (method != null)
                yield return method;
        }
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(MethodBase __originalMethod, long __state)
    {
        var elapsed = (Stopwatch.GetTimestamp() - __state) * 1000d / Stopwatch.Frequency;
        if (__originalMethod.Name == "StartInitializingPropsList")
        {
            PluginRuntime.Current?.Startup.ObserveCall("prophunt-list-initialization", __state);
            return;
        }
        if (elapsed < 20d)
            return;
        PluginRuntime.Current?.LogSlowStartupCall($"{__originalMethod.DeclaringType?.FullName}.{__originalMethod.Name}", elapsed);
    }
}
