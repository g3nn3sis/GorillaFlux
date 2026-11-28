using BepInEx.Configuration;
using BepInEx.Logging;

namespace GorillaFlux.Core;

internal sealed class FeatureContext
{
    internal FeatureContext(ConfigFile config, ManualLogSource log, PatchInstaller patches, RuntimeState state)
    {
        Config = config;
        Log = log;
        Patches = patches;
        State = state;
    }

    internal ConfigFile Config { get; }
    internal ManualLogSource Log { get; }
    internal PatchInstaller Patches { get; }
    internal RuntimeState State { get; }
}
