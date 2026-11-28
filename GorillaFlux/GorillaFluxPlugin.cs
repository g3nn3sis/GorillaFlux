using BepInEx;

namespace GorillaFlux;

[BepInPlugin("com.gorillaflux.performance", "GorillaFlux", "0.7.0")]
public sealed class GorillaFluxPlugin : BaseUnityPlugin
{
    private PluginRuntime? _runtime;

    private void Awake() => _runtime = PluginLoader.Load(Config, Logger);

    private void Start() => _runtime?.Start();
    private void Update() => _runtime?.Update();
    private void OnApplicationFocus(bool focused) => _runtime?.OnFocus(focused);
    private void OnApplicationPause(bool paused) => _runtime?.OnPause(paused);

    private void OnDestroy()
    {
        _runtime?.Dispose();
        _runtime = null;
    }
}
