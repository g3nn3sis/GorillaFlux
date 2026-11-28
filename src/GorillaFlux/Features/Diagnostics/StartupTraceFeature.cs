using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using GorillaFlux.Core;
using UnityEngine;

namespace GorillaFlux.Features.Diagnostics;

internal sealed class StartupTraceFeature : Feature
{
    private const double TraceWindowMs = 90000d;
    private const double FrameGapReportMs = 100d;
    private const double HeartbeatThresholdMs = 1000d;
    private const string NetworkAuthMarker = "network-auth-complete";
    private readonly Action _onNetworkAuth;
    private Timer? _watchdog;
    private long _startedAt;
    private long _lastFrameAt;
    private string _lastMarker = "plugin-awake";
    private int _focus = -1;
    private int _pause = -1;
    private int _gapReported;
    private int _stopped;

    internal StartupTraceFeature(FeatureContext context, Action onNetworkAuth) : base(context) => _onNetworkAuth = onNetworkAuth;

    internal override string Name => "Startup trace";

    internal override void OnEnable()
    {
        _startedAt = Clock.Now;
        _lastFrameAt = _startedAt;
        Application.logMessageReceived += OnUnityLog;
        _watchdog = new Timer(CheckHeartbeat, null, 250, 250);
        var processUptimeMs = (DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime()).TotalMilliseconds;
        Log.LogInfo($"Startup trace started at process +{processUptimeMs:F0}ms; runInBackground={Application.runInBackground}.");
    }

    internal override void OnUpdate()
    {
        if (Volatile.Read(ref _stopped) != 0)
            return;
        var now = Clock.Now;
        if (Clock.MsBetween(_startedAt, now) >= TraceWindowMs)
        {
            Stop();
            return;
        }
        var previous = Interlocked.Exchange(ref _lastFrameAt, now);
        var gapMs = Clock.MsBetween(previous, now);
        if (gapMs >= FrameGapReportMs)
            Log.LogWarning($"Main frame gap {gapMs:F0}ms ended at +{Clock.MsBetween(_startedAt, now):F0}ms; {Snapshot()}.");
        Interlocked.Exchange(ref _gapReported, 0);
    }

    internal override void OnFocus(bool focused)
    {
        Volatile.Write(ref _focus, focused ? 1 : 0);
        Mark(focused ? "focus-gained" : "focus-lost");
    }

    internal override void OnPause(bool paused)
    {
        Volatile.Write(ref _pause, paused ? 1 : 0);
        Mark(paused ? "application-paused" : "application-resumed");
    }

    internal override void OnDisable() => Stop();

    internal void ObserveCall(string operation, long startedAt)
    {
        var now = Clock.Now;
        Log.LogInfo($"Startup call {operation} took {Clock.MsBetween(startedAt, now):F0}ms at +{Clock.MsBetween(_startedAt, now):F0}ms.");
    }

    internal void ObserveTask(Task? task, string operation, long startedAt)
    {
        task?.ContinueWith(completed =>
        {
            var now = Clock.Now;
            Log.LogInfo($"Startup task {operation} completed in {Clock.MsBetween(startedAt, now):F0}ms ({completed.Status}) at +{Clock.MsBetween(_startedAt, now):F0}ms.");
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private string Snapshot() => $"last marker={Volatile.Read(ref _lastMarker)}; focus={Volatile.Read(ref _focus)}; pause={Volatile.Read(ref _pause)}";

    private void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (Clock.MsSince(_startedAt) > TraceWindowMs)
            return;
        if (Classify(condition) is { } marker)
            Mark(marker);
    }

    private void Mark(string marker)
    {
        Volatile.Write(ref _lastMarker, marker);
        Log.LogInfo($"Startup marker +{Clock.MsSince(_startedAt):F0}ms: {marker}.");
        if (marker == NetworkAuthMarker)
            _onNetworkAuth();
    }

    private void CheckHeartbeat(object? state)
    {
        if (Volatile.Read(ref _stopped) != 0)
            return;
        var now = Clock.Now;
        var gapMs = Clock.MsBetween(Interlocked.Read(ref _lastFrameAt), now);
        if (gapMs < HeartbeatThresholdMs || Interlocked.CompareExchange(ref _gapReported, 1, 0) != 0)
            return;
        Log.LogWarning($"Main frame heartbeat stopped for {gapMs:F0}ms at +{Clock.MsBetween(_startedAt, now):F0}ms; {Snapshot()}.");
    }

    private void Stop()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0)
            return;
        Application.logMessageReceived -= OnUnityLog;
        _watchdog?.Dispose();
    }

    private static string? Classify(string message)
    {
        if (message.StartsWith("Mothership: Steam Login started", StringComparison.Ordinal)) return "mothership-login-start";
        if (message.StartsWith("Logged in to Mothership", StringComparison.Ordinal)) return "mothership-login-complete";
        if (message.StartsWith("authenticating with playFab", StringComparison.Ordinal)) return "playfab-auth-start";
        if (message.StartsWith("[KID::MANAGER::SERVER_ROUTER] URL: /api/GetPlayerData", StringComparison.Ordinal)) return "kid-player-data-request";
        if (message.StartsWith("[KID::MANAGER::SERVER_ROUTER] URL: /api/GetRequirements", StringComparison.Ordinal)) return "kid-requirements-request";
        if (message.StartsWith("[mod.io] creating mod from modObject", StringComparison.Ordinal)) return "modio-object-create";
        if (message.StartsWith("[KID::SESSION] OptedInPermissions", StringComparison.Ordinal)) return "kid-permission-warning";
        if (message.StartsWith("Got nonce!", StringComparison.Ordinal)) return "playfab-nonce-received";
        if (message.Contains("Custom authentication succeeded")) return NetworkAuthMarker;
        if (message.StartsWith("netstate set to:", StringComparison.Ordinal)) return "network-state-change";
        return null;
    }
}
