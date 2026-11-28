using System.Reflection;
using GorillaFlux.Core;
using GorillaTag.CosmeticSystem;
using HarmonyLib;

namespace GorillaFlux.Features.PropHunt;

[HarmonyPatch]
internal static class PropHuntPrefetchStartPatch
{
    private static MethodBase? TargetMethod() => AccessTools.DeclaredMethod(typeof(PropHuntPools), "StartInitializingPropsList");

    private static void Postfix(CosmeticSO fallbackCosmeticSO) => PropHuntPrefetchFeature.Active?.Begin(fallbackCosmeticSO);
}

[HarmonyPatch]
internal static class PropHuntPrefetchFinishPatch
{
    private static MethodBase? TargetMethod() => AccessTools.DeclaredMethod(typeof(PropHuntPools), "_HandleOnTitleDataPropsListLoaded");

    private static void Prefix(out long __state) => __state = Clock.Now;

    private static void Postfix(long __state) => PropHuntPrefetchFeature.Active?.FinishTitleData(__state);
}
