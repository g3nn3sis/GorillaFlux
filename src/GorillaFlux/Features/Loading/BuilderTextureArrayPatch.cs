using HarmonyLib;

namespace GorillaFlux.Features.Loading;

[HarmonyPatch(typeof(BuilderRenderer), nameof(BuilderRenderer.BuildSharedMaterial))]
internal static class BuilderTextureArrayPatch
{
    private static bool Prefix(BuilderRenderer __instance) =>
        BuilderTextureArrayFeature.Active?.BuildSharedMaterial(__instance.renderData) != true;
}
