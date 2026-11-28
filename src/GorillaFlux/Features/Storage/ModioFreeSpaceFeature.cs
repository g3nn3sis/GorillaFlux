using BepInEx.Configuration;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Storage;

internal sealed class ModioFreeSpaceFeature : Feature
{
    private static ModioFreeSpaceFeature? _active;
    private readonly ConfigEntry<bool> _enabled;

    internal ModioFreeSpaceFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Storage", "DirectModioFreeSpaceProbe", true, "Answer mod.io's startup free-space check with a direct Windows disk query instead of System.IO.DriveInfo. Same result; takes effect on restart.");
    }

    internal override string Name => "mod.io free-space probe";
    internal override bool IsEnabled => _enabled.Value;
    internal static ModioFreeSpaceFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Apply(typeof(ModioFreeSpacePatch));
    }

    internal override void OnDisable() => _active = null;

    internal void LogProbe(double elapsedMs) => Log.LogInfo($"mod.io direct disk free-space probe took {elapsedMs:F0}ms.");
}
