using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GorillaFlux.Core;
using HarmonyLib;

namespace GorillaFlux.Features.Networking;

internal static class NetworkJoinTargets
{
    internal static readonly string[] MainTargetNames = { "ConnectToRoom" };

    internal static readonly string[] StageTargetNames =
    {
        "CacheRegionInfo", "MakeOrFindRoom", "TryJoinRoom", "TryJoinRoomInRegion", "TryCreateRoom",
        "JoinRandomPublicRoom", "AwaitSceneReady",
    };

    internal static IEnumerable<MethodBase> Find(string[] methodNames)
    {
        foreach (var name in methodNames)
        {
            var method = AccessTools.DeclaredMethod(typeof(NetworkSystemPUN), name);
            if (method != null && typeof(Task).IsAssignableFrom(method.ReturnType))
                yield return method;
        }
    }

    internal static string Describe(MethodBase method) => $"{method.DeclaringType?.Name}.{method.Name}";
}

[HarmonyPatch]
internal static class NetworkJoinTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => NetworkJoinTargets.Find(NetworkJoinTargets.MainTargetNames);

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(MethodBase __originalMethod, Task __result, long __state) =>
        NetworkJoinTimingFeature.Active?.Track(__result, __state, NetworkJoinTargets.Describe(__originalMethod));
}

[HarmonyPatch]
internal static class NetworkJoinStageTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => NetworkJoinTargets.Find(NetworkJoinTargets.StageTargetNames);

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(MethodBase __originalMethod, Task __result, long __state) =>
        NetworkJoinTimingFeature.Active?.Track(__result, __state, NetworkJoinTargets.Describe(__originalMethod));
}
