using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using UnityEngine;

namespace GorillaFlux;

internal sealed class StartupTrace : IDisposable
{
    private const double FrameGapReportMs = 100d;
    private const double HeartbeatThresholdMs = 1000d;
    private readonly ManualLogSource _log;
    private readonly Action _onNetworkAuth;
    private readonly Timer _watchdog;
    private readonly long _startedAt;
    private long _lastFrameAt;
    private string _lastMarker = "plugin-awake";
    private int _focus = -1;
    private int _pause = -1;
    private int _gapReported;
    private int _disposed;

    internal StartupTrace(ManualLogSource log, Action onNetworkAuth)
    {
        _log = log;
        _onNetworkAuth = onNetworkAuth;
        _startedAt = Stopwatch.GetTimestamp();
        _lastFrameAt = _startedAt;
        Application.logMessageReceived += OnUnityLog;
        _watchdog = new Timer(CheckFrame, null, 250, 250);
        var processUptimeMs = (DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime()).TotalMilliseconds;
        _log.LogInfo($"Startup trace started at process +{processUptimeMs:F0}ms; runInBackground={Application.runInBackground}.");
    }

    internal bool OnFrame()
    {
        if (Volatile.Read(ref _disposed) != 0)
            return false;
        var now = Stopwatch.GetTimestamp();
        if (ElapsedMilliseconds(_startedAt, now) >= 90000d)
        {
            Dispose();
            return false;
        }
        var previous = Interlocked.Exchange(ref _lastFrameAt, now);
        var gapMs = ElapsedMilliseconds(previous, now);
        if (gapMs >= FrameGapReportMs)
            _log.LogWarning($"Main frame gap {gapMs:F0}ms ended at +{ElapsedMilliseconds(_startedAt, now):F0}ms; last marker={Volatile.Read(ref _lastMarker)}; focus={Volatile.Read(ref _focus)}; pause={Volatile.Read(ref _pause)}.");
        Interlocked.Exchange(ref _gapReported, 0);
        return true;
    }

    internal void OnFocus(bool focused)
    {
        Volatile.Write(ref _focus, focused ? 1 : 0);
        Mark(focused ? "focus-gained" : "focus-lost");
    }

    internal void OnPause(bool paused)
    {
        Volatile.Write(ref _pause, paused ? 1 : 0);
        Mark(paused ? "application-paused" : "application-resumed");
    }

    internal void ObserveTask(Task? task, string operation, long startedAt)
    {
        if (task == null)
            return;
        task.ContinueWith(completed =>
        {
            var now = Stopwatch.GetTimestamp();
            _log.LogInfo($"Startup task {operation} completed in {ElapsedMilliseconds(startedAt, now):F0}ms ({completed.Status}) at +{ElapsedMilliseconds(_startedAt, now):F0}ms.");
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    internal void ObserveCall(string operation, long startedAt)
    {
        var now = Stopwatch.GetTimestamp();
        _log.LogInfo($"Startup call {operation} took {ElapsedMilliseconds(startedAt, now):F0}ms at +{ElapsedMilliseconds(_startedAt, now):F0}ms.");
    }

    private void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (ElapsedMilliseconds(_startedAt, Stopwatch.GetTimestamp()) > 90000d)
            return;
        var marker = Classify(condition);
        if (marker != null)
            Mark(marker);
    }

    private void Mark(string marker)
    {
        Volatile.Write(ref _lastMarker, marker);
        _log.LogInfo($"Startup marker +{ElapsedMilliseconds(_startedAt, Stopwatch.GetTimestamp()):F0}ms: {marker}.");
        if (marker == "network-auth-complete")
            _onNetworkAuth();
    }

    private void CheckFrame(object? state)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;
        var now = Stopwatch.GetTimestamp();
        var gapMs = ElapsedMilliseconds(Interlocked.Read(ref _lastFrameAt), now);
        if (gapMs < HeartbeatThresholdMs || Interlocked.CompareExchange(ref _gapReported, 1, 0) != 0)
            return;
        _log.LogWarning($"Main frame heartbeat stopped for {gapMs:F0}ms at +{ElapsedMilliseconds(_startedAt, now):F0}ms; last marker={Volatile.Read(ref _lastMarker)}; focus={Volatile.Read(ref _focus)}; pause={Volatile.Read(ref _pause)}.");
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
        if (message.Contains("Custom authentication succeeded")) return "network-auth-complete";
        if (message.StartsWith("netstate set to:", StringComparison.Ordinal)) return "network-state-change";
        return null;
    }

    private static double ElapsedMilliseconds(long start, long end) => (end - start) * 1000d / Stopwatch.Frequency;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        Application.logMessageReceived -= OnUnityLog;
        _watchdog.Dispose();
    }
}


