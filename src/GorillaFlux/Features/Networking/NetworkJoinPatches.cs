using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GorillaFlux.Core;
using HarmonyLib;

namespace GorillaFlux.Features.Networking;

internal static class NetworkJoinTargets
{
    internal static IEnumerable<MethodBase> Find(System.Func<string, bool> isTarget)
    {
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(NetworkSystemPUN)))
            if (isTarget(method.Name) && typeof(Task).IsAssignableFrom(method.ReturnType))
                yield return method;
    }

    internal static string Describe(MethodBase method) => $"{method.DeclaringType?.Name}.{method.Name}";
}

[HarmonyPatch]
internal static class NetworkJoinTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => NetworkJoinTargets.Find(static name => name == "ConnectToRoom");

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(MethodBase __originalMethod, Task __result, long __state) =>
        NetworkJoinTimingFeature.Active?.Track(__result, __state, NetworkJoinTargets.Describe(__originalMethod));
}

[HarmonyPatch]
internal static class NetworkJoinStageTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => NetworkJoinTargets.Find(static name => name
        is "Connect" or "CacheRegionInfo" or "MakeOrFindRoom" or "MakeOrJoinRoom" or "TryJoinRoom"
        or "TryJoinRoomInRegion" or "TryCreateRoom" or "JoinRandomPublicRoom" or "AwaitSceneReady");

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(MethodBase __originalMethod, Task __result, long __state) =>
        NetworkJoinTimingFeature.Active?.Track(__result, __state, NetworkJoinTargets.Describe(__originalMethod));
}
