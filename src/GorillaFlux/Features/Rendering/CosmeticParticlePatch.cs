using HarmonyLib;

namespace GorillaFlux.Features.Rendering;

[HarmonyPatch(typeof(GorillaTagger), nameof(GorillaTagger.ShowCosmeticParticles))]
internal static class CosmeticParticlePatch
{
    private static void Prefix(ref bool __0) => RenderingFeature.Active?.FilterCosmeticParticles(ref __0);
}
