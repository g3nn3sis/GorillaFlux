using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using GorillaFlux.Features;

namespace GorillaFlux.Core;

internal sealed class FeatureHost : IDisposable
{
    private readonly List<Feature> _active = new();
    private readonly FeatureContext _context;
    private bool _disposed;

    private FeatureHost(FeatureContext context) => _context = context;

    internal static FeatureHost Create(ConfigFile config, ManualLogSource log)
    {
        var host = new FeatureHost(new FeatureContext(config, log, new PatchInstaller(log), new RuntimeState()));
        try
        {
            host.Enable(FeatureCatalog.Create(host._context));
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private void Enable(IReadOnlyList<Feature> features)
    {
        var startedAt = Clock.Now;
        foreach (var feature in features)
        {
            if (!feature.IsEnabled)
            {
                _context.Log.LogInfo($"{feature.Name}: disabled in config.");
                continue;
            }
            _active.Add(feature);
            Run(feature, static f => f.OnEnable(), "enable");
        }
        _context.Log.LogInfo($"{PluginInfo.Name} {PluginInfo.Version} loaded {_active.Count}/{features.Count} features in {Clock.MsSince(startedAt):F1}ms.");
    }

    internal void Start() => RunAll(static f => f.OnStart(), "start");

    internal void Update()
    {
        if (_disposed)
            return;
        for (var i = 0; i < _active.Count;)
        {
            var feature = _active[i];
            if (Run(feature, static f => f.OnUpdate(), "update"))
                i++;
        }
    }

    internal void OnFocus(bool focused) => RunAll(f => f.OnFocus(focused), "focus");

    internal void OnPause(bool paused)
    {
        _context.State.Paused = paused;
        RunAll(f => f.OnPause(paused), "pause");
    }

    private void RunAll(Action<Feature> callback, string stage)
    {
        if (_disposed)
            return;
        for (var i = 0; i < _active.Count;)
        {
            if (Run(_active[i], callback, stage))
                i++;
        }
    }

    private bool Run(Feature feature, Action<Feature> callback, string stage)
    {
        try
        {
            callback(feature);
            return true;
        }
        catch (Exception exception)
        {
            _context.Log.LogError($"{feature.Name}: disabled after an error during {stage}; other features remain active. {exception}");
            _active.Remove(feature);
            DisableSafely(feature);
            return false;
        }
    }

    private void DisableSafely(Feature feature)
    {
        try
        {
            feature.OnDisable();
        }
        catch (Exception exception)
        {
            _context.Log.LogWarning($"{feature.Name}: could not fully restore game state: {exception.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _context.Patches.Dispose();
        for (var i = _active.Count - 1; i >= 0; i--)
            DisableSafely(_active[i]);
        _active.Clear();
    }
}
