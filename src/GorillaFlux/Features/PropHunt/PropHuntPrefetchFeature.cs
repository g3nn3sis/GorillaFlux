using System;
using BepInEx.Configuration;
using GorillaFlux.Core;
using GorillaTag.CosmeticSystem;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace GorillaFlux.Features.PropHunt;

internal sealed class PropHuntPrefetchFeature : Feature
{
    private static PropHuntPrefetchFeature? _active;
    private readonly ConfigEntry<bool> _enabled;
    private AsyncOperationHandle<GameObject> _handle;
    private bool _hasHandle;
    private bool _started;
    private bool _titleDataHandled;
    private long _startedAt;

    internal PropHuntPrefetchFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Loading", "PrefetchPropHuntFallback", true, "Load the Prop Hunt fallback prefab while title data is in flight. Original game instantiation remains unchanged.");
    }

    internal override string Name => "Prop Hunt prefetch";
    internal override bool IsEnabled => _enabled.Value;
    internal static PropHuntPrefetchFeature? Active => _active;

    internal override void OnEnable()
    {
        Patches.Require(typeof(PropHuntPrefetchStartPatch));
        Patches.Require(typeof(PropHuntPrefetchFinishPatch));
        _active = this;
    }

    internal override void OnDisable()
    {
        _active = null;
        Release();
    }

    internal void Begin(CosmeticSO? fallback)
    {
        if (_started || _titleDataHandled || fallback == null)
            return;
        _started = true;
        try
        {
            var parts = fallback.info.wardrobeParts;
            AssetReference? assetRef = parts != null && parts.Length > 0 ? parts[0].prefabAssetRef : null;
            if (assetRef == null || !assetRef.RuntimeKeyIsValid())
                return;
            _startedAt = Clock.Now;
            _handle = Addressables.LoadAssetAsync<GameObject>(assetRef.RuntimeKey);
            _hasHandle = true;
            _handle.Completed += OnCompleted;
            Log.LogInfo("Prop Hunt fallback prefab prefetch started.");
        }
        catch (Exception exception)
        {
            Log.LogWarning($"Prop Hunt prefetch skipped: {exception.GetType().Name}: {exception.Message}");
        }
    }

    internal void FinishTitleData(long callbackStartedAt)
    {
        _titleDataHandled = true;
        Log.LogInfo($"Prop Hunt title-data callback took {Clock.MsSince(callbackStartedAt):F0}ms; prefetch started: {_hasHandle}.");
        if (_hasHandle && _handle.IsDone)
            Release();
    }

    private void OnCompleted(AsyncOperationHandle<GameObject> handle)
    {
        if (_active != this)
            return;
        Log.LogInfo($"Prop Hunt fallback prefab prefetch finished in {Clock.MsSince(_startedAt):F0}ms ({handle.Status}).");
        if (_titleDataHandled)
            Release();
    }

    private void Release()
    {
        if (!_hasHandle)
            return;
        _hasHandle = false;
        try
        {
            if (_handle.IsValid())
                Addressables.Release(_handle);
        }
        catch (Exception exception)
        {
            Log.LogWarning($"Prop Hunt prefetch release failed: {exception.GetType().Name}: {exception.Message}");
        }
    }
}
