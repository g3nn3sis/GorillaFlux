using System;
using System.Diagnostics;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace GorillaFlux;

internal sealed class PropHuntFallbackPrefetch : IDisposable
{
    private readonly ManualLogSource _log;
    private AsyncOperationHandle<GameObject> _handle;
    private bool _enabled;
    private bool _started;
    private bool _hasHandle;
    private bool _titleDataHandled;
    private bool _disposed;
    private long _startedAt;

    internal PropHuntFallbackPrefetch(ManualLogSource log) => _log = log;

    internal void Enable() => _enabled = true;

    internal void Begin(object fallback)
    {
        if (!_enabled || _disposed || _started || _titleDataHandled)
            return;
        _started = true;
        try
        {
            var info = AccessTools.Field(fallback.GetType(), "info")?.GetValue(fallback);
            var parts = info == null ? null : AccessTools.Field(info.GetType(), "wardrobeParts")?.GetValue(info) as Array;
            var part = parts != null && parts.Length > 0 ? parts.GetValue(0) : null;
            var assetRef = part == null ? null : AccessTools.Field(part.GetType(), "prefabAssetRef")?.GetValue(part) as AssetReference;
            if (assetRef == null || !assetRef.RuntimeKeyIsValid())
                return;
            _startedAt = Stopwatch.GetTimestamp();
            _handle = Addressables.LoadAssetAsync<GameObject>(assetRef.RuntimeKey);
            _hasHandle = true;
            _handle.Completed += OnCompleted;
            _log.LogInfo("Prop Hunt fallback prefab prefetch started.");
        }
        catch (Exception exception)
        {
            _log.LogWarning($"Prop Hunt prefetch skipped: {exception.GetType().Name}: {exception.Message}");
        }
    }

    internal void FinishTitleData(long startedAt)
    {
        if (_disposed)
            return;
        _titleDataHandled = true;
        var elapsedMs = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
        _log.LogInfo($"Prop Hunt title-data callback took {elapsedMs:F0}ms; prefetch started: {_hasHandle}.");
        if (_hasHandle && _handle.IsDone)
            ReleaseOutstanding();
    }

    private void OnCompleted(AsyncOperationHandle<GameObject> handle)
    {
        if (_disposed)
            return;
        var elapsedMs = (Stopwatch.GetTimestamp() - _startedAt) * 1000d / Stopwatch.Frequency;
        _log.LogInfo($"Prop Hunt fallback prefab prefetch finished in {elapsedMs:F0}ms ({handle.Status}).");
        if (_titleDataHandled)
            ReleaseOutstanding();
    }

    private void ReleaseOutstanding()
    {
        if (!_hasHandle)
            return;
        try
        {
            if (_handle.IsValid())
                Addressables.Release(_handle);
        }
        catch (Exception exception)
        {
            _log.LogWarning($"Prop Hunt prefetch release failed: {exception.GetType().Name}: {exception.Message}");
        }
        finally
        {
            _hasHandle = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseOutstanding();
    }
}
