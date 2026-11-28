using System;
using System.Diagnostics;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine.Scripting;

namespace GorillaFlux;

internal sealed class PluginRuntime : IDisposable
{
    private readonly HarmonyPatcher _patcher;
    private readonly IncrementalGcBudget _gcBudget;
    private readonly StartupTrace _startupTrace;
    private readonly CameraCensus? _cameraCensus;
    private bool _traceActive = true;
    private bool _disposed;
    private bool _paused;

    internal static PluginRuntime? Current { get; private set; }
    internal ManualLogSource Log { get; }
    internal FluxSettings Settings { get; }
    internal AsyncLoadTracker Loading { get; }
    internal CosmeticLookupCache CosmeticCache { get; }
    internal NetworkJoinMonitor Network { get; }
    internal PropHuntFallbackPrefetch PropHuntPrefetch { get; }
    internal XrTelemetry Xr { get; }
    internal FramePerformanceMonitor Frames { get; }
    internal AdaptiveVisualQuality VisualQuality { get; }
    internal StartupTrace Startup => _startupTrace;

    internal PluginRuntime(ConfigFile config, ManualLogSource log)
    {
        Log = log;
        Settings = new FluxSettings(config);
        Xr = new XrTelemetry(log);
        VisualQuality = new AdaptiveVisualQuality(Settings, log);
        Frames = new FramePerformanceMonitor(Xr, VisualQuality, log);
        Loading = new AsyncLoadTracker(Settings, log);
        CosmeticCache = new CosmeticLookupCache();
        Network = new NetworkJoinMonitor(Settings.LogNetworkJoinDurations.Value, log);
        PropHuntPrefetch = new PropHuntFallbackPrefetch(log);
        _gcBudget = new IncrementalGcBudget(Settings.IncrementalGcBudgetMs.Value, log);
        _startupTrace = new StartupTrace(log, Frames.MarkPostAuth);
        _patcher = new HarmonyPatcher(log);
        _cameraCensus = Settings.LogCameraCensus.Value ? new CameraCensus(log) : null;
        Current = this;
    }

    internal void Initialize()
    {
        var startedAt = Stopwatch.GetTimestamp();
        Xr.CaptureDisplay();
        _gcBudget.Apply();
        _patcher.Apply(Settings);
        var elapsedMs = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
        Log.LogInfo($"Loaded in {elapsedMs:F1}ms. XR refresh budget: {Xr.FrameBudgetMs:F2}ms; display telemetry: {Xr.GpuAvailable}; incremental GC: {GarbageCollector.isIncremental}.");
    }

    internal void LogSlowStartupCall(string methodName, double elapsedMs) => Log.LogWarning($"Startup method {methodName} took {elapsedMs:F0}ms.");
    internal void LogSlowKidMethod(string methodName, double elapsedMs) => Log.LogWarning($"K-ID method {methodName} took {elapsedMs:F0}ms.");
    internal void LogDirectDiskProbe(double elapsedMs) => Log.LogInfo($"mod.io direct disk free-space probe took {elapsedMs:F0}ms.");
    internal void Start() => VisualQuality.CaptureBaseline();

    internal void Update()
    {
        if (_disposed)
            return;
        if (_traceActive)
            _traceActive = _startupTrace.OnFrame();
        Xr.Update();
        Frames.SampleFrame();
        Loading.Update();
        VisualQuality.Update(Xr, Frames.LastFrameTimeMs, Loading.IsLoading, _paused);
        Network.Drain();
        _cameraCensus?.Update(Loading.IsLoading);
        Frames.ReportIfDue();
    }

    internal void OnFocus(bool focused) => _startupTrace.OnFocus(focused);
    internal void OnPause(bool paused)
    {
        _paused = paused;
        _startupTrace.OnPause(paused);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _patcher.Dispose();
        _startupTrace.Dispose();
        Loading.Dispose();
        PropHuntPrefetch.Dispose();
        VisualQuality.Dispose();
        _gcBudget.Dispose();
        if (ReferenceEquals(Current, this))
            Current = null;
    }
}
