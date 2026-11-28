using System.Collections.Generic;
using System.Reflection;
using GorillaNetworking;
using HarmonyLib;

namespace GorillaFlux.Features.GameFixes;

[HarmonyPatch]
internal static class TeleportStationPatch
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
        if (TeleportStationFixFeature.Active is not { } feature)
            return true;
        if (___sourceFriendCollider == null)
            ___sourceFriendColliderRef.TryResolve(out ___sourceFriendCollider);
        if (___destinationFriendCollider == null)
            ___destinationFriendColliderRef.TryResolve(out ___destinationFriendCollider);
        if (___destinationJoinTrigger == null)
            ___destinationJoinTriggerRef.TryResolve(out ___destinationJoinTrigger);
        var referencesResolved = ___sourceFriendCollider != null && ___destinationFriendCollider != null && ___destinationJoinTrigger != null;
        if (referencesResolved || !IsOnlineFirstPersonTeleport(__originalMethod))
            return true;
        feature.LogDeclined();
        return false;
    }

    private static bool IsOnlineFirstPersonTeleport(MethodBase method) =>
        method.Name == nameof(TeleportStation.Attempt1PTeleport) && NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom;
}
