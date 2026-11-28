using System;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Telemetry;

internal sealed class FrameMonitorFeature : Feature
{
    private const int HistogramBuckets = 1024;
    private const float BucketMs = 0.5f;
    private const long ReportIntervalSeconds = 30;
    private readonly XrTelemetryFeature _xr;
    private readonly int[] _histogram = new int[HistogramBuckets];
    private long _lastFrameAt;
    private long _lastReportAt;
    private int _sampleCount;
    private int _hitchFrames;
    private double _totalMs;
    private float _maxMs;
    private bool _postAuth;

    internal FrameMonitorFeature(FeatureContext context, XrTelemetryFeature xr) : base(context) => _xr = xr;

    internal override string Name => "Frame monitor";

    internal override void OnEnable()
    {
        _lastFrameAt = Clock.Now;
        _lastReportAt = _lastFrameAt;
    }

    internal override void OnUpdate()
    {
        var now = Clock.Now;
        var frameMs = (float)Clock.MsBetween(_lastFrameAt, now);
        _lastFrameAt = now;
        State.FrameIntervalMs = frameMs;
        _sampleCount++;
        _totalMs += frameMs;
        _maxMs = Math.Max(_maxMs, frameMs);
        _histogram[Math.Min((int)(frameMs / BucketMs), HistogramBuckets - 1)]++;
        if (frameMs > _xr.FrameBudgetMs * 1.15f)
            _hitchFrames++;
        if (now - _lastReportAt >= ReportIntervalSeconds * System.Diagnostics.Stopwatch.Frequency)
            Report();
    }

    internal void MarkPostAuth()
    {
        if (_postAuth)
            return;
        Report();
        _postAuth = true;
    }

    private void Report()
    {
        var now = Clock.Now;
        var interval = Clock.MsBetween(_lastReportAt, now) / 1000d;
        _lastReportAt = now;
        var count = _sampleCount;
        if (count == 0)
            return;
        var p95 = Percentile(count, 0.95d);
        var phase = _postAuth ? "Post-auth" : "Startup";
        var percentile = p95 >= (HistogramBuckets - 1) * BucketMs ? $">={p95:F2}" : $"~{p95:F2}";
        Log.LogInfo($"{phase} performance over {interval:F1}s ({count} frames): wall frame interval avg {_totalMs / count:F2}ms, p95 {percentile}ms, max {_maxMs:F2}ms, frames above {_xr.FrameBudgetMs:F2}ms budget {_hitchFrames}, refresh known {_xr.RefreshRateKnown}, XR dropped frames {_xr.ReadDroppedFrames()}, GPU {_xr.ReadGpuTime()}, CPU work {_xr.ReadCpuTime()}, rendering {State.DescribeRendering()}, XR target {_xr.ReadRenderTarget()}.");
        _hitchFrames = 0;
        _sampleCount = 0;
        _totalMs = 0d;
        _maxMs = 0f;
        Array.Clear(_histogram, 0, HistogramBuckets);
    }

    private float Percentile(int count, double fraction)
    {
        var rank = (int)Math.Ceiling(count * fraction);
        var cumulative = 0;
        for (var i = 0; i < HistogramBuckets; i++)
        {
            cumulative += _histogram[i];
            if (cumulative >= rank)
                return i * BucketMs;
        }
        return 0f;
    }
}
