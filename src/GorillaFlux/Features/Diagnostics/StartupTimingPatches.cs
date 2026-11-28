using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GorillaFlux.Core;
using HarmonyLib;

namespace GorillaFlux.Features.Diagnostics;

[HarmonyPatch]
internal static class KidPlayerDataTaskTimingPatch
{
    private static MethodBase? TargetMethod()
    {
        var manager = AccessTools.TypeByName("KIDManager");
        return manager == null ? null : AccessTools.DeclaredMethod(manager, "TryGetPlayerData", new[] { typeof(bool) });
    }

    private static void Prefix(out long __state) => __state = Clock.Now;
    private static void Postfix(Task __result, long __state) => StartupTimingFeature.Active?.ObserveTask(__result, "kid-player-data", __state);
}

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

    private static void Prefix(out long __state) => __state = Clock.Now;
    private static void Postfix(long __state) => StartupTimingFeature.Active?.ObserveCall("kid-player-data-constructor", __state);
}

[HarmonyPatch]
internal static class KidSessionTimingPatch
{
    private const double SlowMs = 100d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var session = AccessTools.TypeByName("TMPSession");
        if (session == null)
            yield break;
        if (AccessTools.DeclaredMethod(session, "SetOptInPermissions", new[] { typeof(string[]) }) is { } set)
            yield return set;
        if (AccessTools.DeclaredMethod(session, "GetOptedInPermissions") is { } get)
            yield return get;
    }

    private static void Prefix(out long __state) => __state = Clock.Now;
    private static void Postfix(MethodBase __originalMethod, long __state) => StartupTimingFeature.Active?.ReportKidIfSlow(__originalMethod, __state, SlowMs);
}

[HarmonyPatch]
internal static class MainThreadWorkTimingPatch
{
    private const double SlowMs = 50d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        if (AccessTools.TypeByName("PlayerLoopPruning") is { } loop && AccessTools.DeclaredMethod(loop, "PhaseSyncDestroyer3000End") is { } phase)
            yield return phase;
        var worker = AccessTools.TypeByName("IGorillaSimpleBackgroundWorker");
        if (worker == null)
            yield break;
        foreach (var type in worker.Assembly.GetTypes())
        {
            if (type.IsAbstract || !worker.IsAssignableFrom(type))
                continue;
            if (AccessTools.DeclaredMethod(type, "SimpleWork") is { } work)
                yield return work;
        }
    }

    private static void Prefix(out long __state) => __state = Clock.Now;
    private static void Postfix(MethodBase __originalMethod, long __state) => StartupTimingFeature.Active?.ReportIfSlow(__originalMethod, __state, SlowMs);
}

[HarmonyPatch]
internal static class ModioStartupTimingPatch
{
    private const double SlowMs = 50d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var mod = AccessTools.TypeByName("Modio.Mods.Mod");
        var modObject = AccessTools.TypeByName("Modio.API.SchemaDefinitions.ModObject");
        if (mod == null || modObject == null)
            yield break;
        if (AccessTools.Constructor(mod, new[] { modObject }) is { } constructor)
            yield return constructor;
        if (AccessTools.DeclaredMethod(mod, "ApplyDetailsFromModObject", new[] { modObject }) is { } apply)
            yield return apply;
        if (AccessTools.TypeByName("Modio.Caching.ModCache") is { } cache && AccessTools.DeclaredMethod(cache, "GetMod", new[] { modObject }) is { } getMod)
            yield return getMod;
    }

    private static void Prefix(out long __state) => __state = Clock.Now;
    private static void Postfix(MethodBase __originalMethod, long __state) => StartupTimingFeature.Active?.ReportIfSlow(__originalMethod, __state, SlowMs);
}

[HarmonyPatch]
internal static class StartupStageTimingPatch
{
    private const double SlowMs = 20d;
    private const string PropHuntListInit = "StartInitializingPropsList";

    private static readonly string[] Targets =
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
        "PropHuntPools|" + PropHuntListInit,
        "PropHuntPools|_HandleOnTitleDataPropsListLoaded",
        "GTFileLog+FLogInstance|PruneOldFlogFiles",
        "KIDManager|Awake",
        "KIDManager|Start"
    };

    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var target in Targets)
        {
            var separator = target.IndexOf('|');
            var type = AccessTools.TypeByName(target.Substring(0, separator));
            if (type != null && AccessTools.DeclaredMethod(type, target.Substring(separator + 1)) is { } method)
                yield return method;
        }
    }

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(MethodBase __originalMethod, long __state)
    {
        if (StartupTimingFeature.Active is not { } feature)
            return;
        if (__originalMethod.Name == PropHuntListInit)
            feature.ObserveCall("prophunt-list-initialization", __state);
        else
            feature.ReportIfSlow(__originalMethod, __state, SlowMs);
    }
}
