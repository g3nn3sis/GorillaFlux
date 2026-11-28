using System;
using BepInEx.Logging;
using HarmonyLib;

namespace GorillaFlux.Core;

internal sealed class PatchInstaller : IDisposable
{
    private readonly Harmony _harmony = new(PluginInfo.Guid);
    private readonly ManualLogSource _log;
    private bool _disposed;

    internal PatchInstaller(ManualLogSource log) => _log = log;

    internal bool Apply(Type patchClass)
    {
        var startedAt = Clock.Now;
        try
        {
            var patched = _harmony.CreateClassProcessor(patchClass).Patch();
            if (patched.Count == 0)
            {
                _log.LogWarning($"{patchClass.Name} found no target methods after {Clock.MsSince(startedAt):F1}ms.");
                return false;
            }
            _log.LogInfo($"Applied {patchClass.Name} to {patched.Count} method(s) in {Clock.MsSince(startedAt):F1}ms.");
            return true;
        }
        catch (Exception exception)
        {
            _log.LogError($"Could not apply {patchClass.Name} after {Clock.MsSince(startedAt):F1}ms: {exception}");
            return false;
        }
    }

    internal void Require(Type patchClass)
    {
        if (!Apply(patchClass))
            throw new InvalidOperationException($"Required patch {patchClass.Name} was not applied.");
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            _harmony.UnpatchSelf();
        }
        catch (Exception exception)
        {
            _log.LogError($"Could not remove {PluginInfo.Name} Harmony patches: {exception}");
        }
    }
}
