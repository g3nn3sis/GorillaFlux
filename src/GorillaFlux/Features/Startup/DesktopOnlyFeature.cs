using BepInEx.Configuration;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Startup;

internal sealed class DesktopOnlyFeature : Feature
{
    private static DesktopOnlyFeature? _active;
    private readonly ConfigEntry<bool> _enabled;

    internal DesktopOnlyFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Startup", "DesktopOnly", false, "Do not start OpenVR, so the game opens in desktop mode for spectating or casting without a headset. With SteamVR open and a wireless headset not connected, the OpenVR start otherwise blocks launch for about 12 s before failing. Turn this off to play in VR; it cannot detect a headset, because SteamVR's wireless driver reports one as present even when it is not connected.");
    }

    internal override string Name => "Desktop only";
    internal override bool IsEnabled => _enabled.Value;
    internal static DesktopOnlyFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Require(typeof(DesktopOnlyPatch));
    }

    internal override void OnDisable() => _active = null;

    internal void LogSkippedOpenVrStart() =>
        Log.LogInfo("Startup.DesktopOnly is on; skipped the OpenVR start, so the game runs in desktop mode.");
}
