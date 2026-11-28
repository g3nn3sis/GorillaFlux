using BepInEx.Configuration;
using GorillaFlux.Core;
using UnityEngine;
using UnityEngine.Scripting;

namespace GorillaFlux.Features.Memory;

internal sealed class IncrementalGcFeature : Feature
{
    private readonly ConfigEntry<float> _budgetMs;
    private ulong _originalSlice;
    private bool _changed;

    internal IncrementalGcFeature(FeatureContext context) : base(context)
    {
        _budgetMs = Config.Bind("Performance", "IncrementalGcBudgetMs", 3f, "Incremental-GC time slice in milliseconds when the game has incremental GC enabled. Zero keeps the game's current setting.");
    }

    internal override string Name => "Incremental GC budget";
    internal override bool IsEnabled => _budgetMs.Value > 0f;

    internal override void OnEnable()
    {
        if (!GarbageCollector.isIncremental)
        {
            Log.LogInfo("Incremental GC is disabled by the game build; its time slice cannot be enabled at runtime.");
            return;
        }
        _originalSlice = GarbageCollector.incrementalTimeSliceNanoseconds;
        GarbageCollector.incrementalTimeSliceNanoseconds = (ulong)(Mathf.Clamp(_budgetMs.Value, 0.1f, 20f) * 1_000_000f);
        _changed = true;
    }

    internal override void OnDisable()
    {
        if (_changed)
            GarbageCollector.incrementalTimeSliceNanoseconds = _originalSlice;
        _changed = false;
    }
}
