using BepInEx.Configuration;
using GorillaFlux.Core;

namespace GorillaFlux.Features.GameFixes;

internal sealed class TeleportStationFixFeature : Feature
{
    private static TeleportStationFixFeature? _active;
    private readonly ConfigEntry<bool> _enabled;

    internal TeleportStationFixFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Game Fixes", "RepairTeleportStationReferences", true, "Retry unresolved teleport-station scene references when a teleport is attempted and guard online first-person teleports with missing references.");
    }

    internal override string Name => "Teleport station fix";
    internal override bool IsEnabled => _enabled.Value;
    internal static TeleportStationFixFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Apply(typeof(TeleportStationPatch));
    }

    internal override void OnDisable() => _active = null;

    internal void LogDeclined() => Log.LogWarning("Teleport station did not start an online teleport because a required scene reference is unavailable.");
}
