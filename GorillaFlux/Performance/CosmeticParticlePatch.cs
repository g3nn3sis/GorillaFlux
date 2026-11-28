using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch(typeof(GorillaTagger), nameof(GorillaTagger.ShowCosmeticParticles))]
internal static class CosmeticParticlePatch
{
    private static void Prefix(ref bool __0) => PluginRuntime.Current?.VisualQuality.FilterCosmeticParticles(ref __0);
}
