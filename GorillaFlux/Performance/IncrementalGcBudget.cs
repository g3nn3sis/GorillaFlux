using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Scripting;

namespace GorillaFlux;

internal sealed class IncrementalGcBudget : IDisposable
{
    private readonly float _budgetMs;
    private readonly ManualLogSource _log;
    private ulong _originalSlice;
    private bool _originalIncremental;
    private bool _captured;

    internal IncrementalGcBudget(float budgetMs, ManualLogSource log)
    {
        _budgetMs = budgetMs;
        _log = log;
    }

    internal void Apply()
    {
        _originalIncremental = GarbageCollector.isIncremental;
        _originalSlice = GarbageCollector.incrementalTimeSliceNanoseconds;
        _captured = true;
        if (_originalIncremental && _budgetMs > 0f)
            GarbageCollector.incrementalTimeSliceNanoseconds = (ulong)(Mathf.Clamp(_budgetMs, 0.1f, 20f) * 1_000_000f);
        else if (!_originalIncremental && _budgetMs > 0f)
            _log.LogInfo("Incremental GC is disabled by the game build; its time slice cannot be enabled at runtime.");
    }

    public void Dispose()
    {
        if (_captured && _originalIncremental)
            GarbageCollector.incrementalTimeSliceNanoseconds = _originalSlice;
    }
}
