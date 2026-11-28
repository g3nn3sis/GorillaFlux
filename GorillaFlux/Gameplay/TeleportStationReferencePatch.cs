using System.Collections.Generic;
using System.Reflection;
using GorillaNetworking;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class TeleportStationReferencePatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(TeleportStation), nameof(TeleportStation.Attempt1PTeleport));
        yield return AccessTools.DeclaredMethod(typeof(TeleportStation), nameof(TeleportStation.Attempt3PTeleport));
    }

    private static bool Prefix(
        MethodBase __originalMethod,
        ref XSceneRef ___sourceFriendColliderRef,
        ref XSceneRef ___destinationFriendColliderRef,
        ref XSceneRef ___destinationJoinTriggerRef,
        ref GorillaFriendCollider ___sourceFriendCollider,
        ref GorillaFriendCollider ___destinationFriendCollider,
        ref GorillaNetworkJoinTrigger ___destinationJoinTrigger)
    {
        if (___sourceFriendCollider == null)
            ___sourceFriendColliderRef.TryResolve(out ___sourceFriendCollider);
        if (___destinationFriendCollider == null)
            ___destinationFriendColliderRef.TryResolve(out ___destinationFriendCollider);
        if (___destinationJoinTrigger == null)
            ___destinationJoinTriggerRef.TryResolve(out ___destinationJoinTrigger);
        if (__originalMethod.Name != nameof(TeleportStation.Attempt1PTeleport) || NetworkSystem.Instance == null || !NetworkSystem.Instance.InRoom)
            return true;
        if (___sourceFriendCollider != null && ___destinationFriendCollider != null && ___destinationJoinTrigger != null)
            return true;
        PluginRuntime.Current?.Log.LogWarning("Teleport station did not start an online teleport because a required scene reference is unavailable.");
        return false;
    }
}
