using System.Reflection;
using GorillaTag.CosmeticSystem;
using HarmonyLib;

namespace GorillaFlux.Features.Cosmetics;

[HarmonyPatch]
internal static class CosmeticLookupPatch
{
    private static MethodBase? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(AllCosmeticsArraySO), nameof(AllCosmeticsArraySO.SearchForCosmeticSO), new[] { typeof(string) });

    private static bool Prefix(AllCosmeticsArraySO __instance, string __0, ref CosmeticSO __result)
    {
        if (CosmeticLookupFeature.Active is not { } cache || !cache.TryGet(__instance, __0, out var cosmetic))
            return true;
        __result = cosmetic!;
        return false;
    }

    private static void Postfix(AllCosmeticsArraySO __instance, string __0, CosmeticSO __result) =>
        CosmeticLookupFeature.Active?.Remember(__instance, __0, __result);
}
