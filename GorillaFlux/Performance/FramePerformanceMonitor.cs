using System;
using System.Diagnostics;
using BepInEx.Logging;

namespace GorillaFlux;

internal sealed class FramePerformanceMonitor
{
    private const int HistogramBuckets = 1024;
    private readonly ManualLogSource _log;
    private readonly XrTelemetry _xr;
    private readonly AdaptiveVisualQuality _quality;
    private readonly int[] _frameTimeHistogram = new int[HistogramBuckets];
    private long _lastFrameAt;
    private long _lastReportAt;
    private int _sampleCount;
    private int _hitchFrames;
    private double _frameTimeTotalMs;
    private float _maxFrameTimeMs;
    private bool _postAuth;

    internal float LastFrameTimeMs { get; private set; }

    internal FramePerformanceMonitor(XrTelemetry xr, AdaptiveVisualQuality quality, ManualLogSource log)
    {
        _xr = xr;
        _quality = quality;
        _log = log;
        _lastFrameAt = Stopwatch.GetTimestamp();
        _lastReportAt = _lastFrameAt;
    }

    internal void SampleFrame()
    {
        var now = Stopwatch.GetTimestamp();
        var frameTimeMs = (now - _lastFrameAt) * 1000f / Stopwatch.Frequency;
        LastFrameTimeMs = frameTimeMs;
        _lastFrameAt = now;
        _sampleCount++;
        _frameTimeTotalMs += frameTimeMs;
        _maxFrameTimeMs = Math.Max(_maxFrameTimeMs, frameTimeMs);
        _frameTimeHistogram[Math.Min((int)(frameTimeMs * 2f), HistogramBuckets - 1)]++;
        if (frameTimeMs > _xr.FrameBudgetMs * 1.15f)
            _hitchFrames++;
    }

    internal void MarkPostAuth()
    {
        if (_postAuth)
            return;
        Report();
        _postAuth = true;
    }

    internal void ReportIfDue()
    {
        if (Stopwatch.GetTimestamp() - _lastReportAt >= 30L * Stopwatch.Frequency)
            Report();
    }

    private void Report()
    {
        var now = Stopwatch.GetTimestamp();
        var interval = (now - _lastReportAt) / (double)Stopwatch.Frequency;
        _lastReportAt = now;
        var count = _sampleCount;
        if (count == 0)
            return;
        var rank = (int)Math.Ceiling(count * 0.95d);
        var cumulative = 0;
        var p95 = 0f;
        for (var i = 0; i < HistogramBuckets; i++)
        {
            cumulative += _frameTimeHistogram[i];
            if (cumulative < rank)
                continue;
            p95 = i * 0.5f;
            break;
        }
        var phase = _postAuth ? "Post-auth" : "Startup";
        var percentile = p95 >= (HistogramBuckets - 1) * 0.5f ? $">={p95:F2}" : $"~{p95:F2}";
        _log.LogInfo($"{phase} performance over {interval:F1}s ({count} frames): wall frame interval avg {_frameTimeTotalMs / count:F2}ms, p95 {percentile}ms, max {_maxFrameTimeMs:F2}ms, frames above {_xr.FrameBudgetMs:F2}ms budget {_hitchFrames}, refresh known {_xr.RefreshRateKnown}, XR dropped frames {_xr.ReadDroppedFrames()}, GPU {_xr.ReadGpuTime()}, CPU work {_xr.ReadCpuTime()}, rendering {_quality.Description}, XR target {_xr.ReadRenderTarget()}.");
        _hitchFrames = 0;
        _sampleCount = 0;
        _frameTimeTotalMs = 0d;
        _maxFrameTimeMs = 0f;
        Array.Clear(_frameTimeHistogram, 0, HistogramBuckets);
    }
}
