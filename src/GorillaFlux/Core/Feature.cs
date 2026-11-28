using BepInEx.Configuration;
using BepInEx.Logging;

namespace GorillaFlux.Core;

internal abstract class Feature
{
    protected Feature(FeatureContext context) => Context = context;

    internal abstract string Name { get; }

    internal virtual bool IsEnabled => true;

    protected FeatureContext Context { get; }
    protected ConfigFile Config => Context.Config;
    protected ManualLogSource Log => Context.Log;
    protected PatchInstaller Patches => Context.Patches;
    protected RuntimeState State => Context.State;

    internal virtual void OnEnable() { }

    internal virtual void OnStart() { }

    internal virtual void OnUpdate() { }

    internal virtual void OnFocus(bool focused) { }
    internal virtual void OnPause(bool paused) { }

    internal virtual void OnDisable() { }
}
