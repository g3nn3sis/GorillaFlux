using BepInEx;
using GorillaFlux.Core;

namespace GorillaFlux;

[BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
public sealed class Plugin : BaseUnityPlugin
{
    private FeatureHost? _host;

    private void Awake() => _host = FeatureHost.Create(Config, Logger);
    private void Start() => _host?.Start();
    private void Update() => _host?.Update();
    private void OnApplicationFocus(bool focused) => _host?.OnFocus(focused);
    private void OnApplicationPause(bool paused) => _host?.OnPause(paused);

    private void OnDestroy()
    {
        _host?.Dispose();
        _host = null;
    }
}
