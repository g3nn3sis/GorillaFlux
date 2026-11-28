using HarmonyLib;
using Unity.XR.OpenVR;

namespace GorillaFlux.Features.Startup;

[HarmonyPatch(typeof(OpenVRLoader), nameof(OpenVRLoader.Initialize))]
internal static class DesktopOnlyPatch
{
    private static bool Prefix(ref bool __result)
    {
        if (DesktopOnlyFeature.Active is not { } feature)
            return true;
        feature.LogSkippedOpenVrStart();
        __result = false;
        return false;
    }
}
