using System;
using System.Diagnostics;
using BepInEx.Logging;
using HarmonyLib;

namespace GorillaFlux;

internal sealed class HarmonyPatcher : IDisposable
{
    private readonly Harmony _harmony = new("com.gorillaflux.performance");
    private readonly ManualLogSource _log;
    private bool _disposed;

    internal HarmonyPatcher(ManualLogSource log) => _log = log;

    internal void Apply(FluxSettings settings)
    {
        Apply(typeof(UnityAsyncLoadPatch));
        Apply(typeof(AddressableSceneLoadPatch));
        if (settings.CacheCosmeticLookups.Value)
            Apply(typeof(CosmeticLookupPatch));
        Apply(typeof(CosmeticParticlePatch));
        if (settings.LogNetworkJoinDurations.Value)
        {
            Apply(typeof(NetworkJoinTimingPatch));
            if (settings.DetailedNetworkJoinTiming.Value)
                Apply(typeof(NetworkJoinStageTimingPatch));
        }
        Apply(typeof(ModioFreeSpacePatch));
        if (settings.RepairTeleportStationReferences.Value)
            Apply(typeof(TeleportStationReferencePatch));
        if (settings.GuardLckPrewarmCamera.Value)
            Apply(typeof(LckWallCameraPatch));
        if (settings.PrefetchPropHuntFallback.Value)
        {
            var startApplied = Apply(typeof(PropHuntPrefetchStartPatch));
            var finishApplied = Apply(typeof(PropHuntPrefetchFinishPatch));
            if (startApplied && finishApplied)
                PluginRuntime.Current?.PropHuntPrefetch.Enable();
        }
        if (!settings.DetailedStartupTiming.Value)
            return;
        Apply(typeof(KidPlayerDataTaskTimingPatch));
        Apply(typeof(KidPlayerDataConstructorTimingPatch));
        Apply(typeof(KidSessionTimingPatch));
        Apply(typeof(MainThreadWorkTimingPatch));
        Apply(typeof(ModioStartupTimingPatch));
        Apply(typeof(StartupStageTimingPatch));
    }

    private bool Apply(Type type)
    {
        var startedAt = Stopwatch.GetTimestamp();
        try
        {
            var patched = _harmony.CreateClassProcessor(type).Patch();
            var elapsedMs = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
            if (patched.Count == 0)
            {
                _log.LogWarning($"{type.Name} found no target methods after {elapsedMs:F1}ms.");
                return false;
            }
            _log.LogInfo($"Applied {type.Name} to {patched.Count} method(s) in {elapsedMs:F1}ms.");
            return true;
        }
        catch (Exception exception)
        {
            var elapsedMs = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
            _log.LogError($"Could not apply {type.Name} after {elapsedMs:F1}ms: {exception}");
            return false;
        }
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
            _log.LogError($"Could not remove GorillaFlux Harmony patches: {exception}");
        }
    }
}
