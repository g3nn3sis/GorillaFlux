using System;
using System.Collections.Generic;
using GorillaFlux.Core;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaFlux.Features.Telemetry;

internal sealed class XrTelemetryFeature : Feature
{
    private readonly List<XRDisplaySubsystem> _displays = new(2);
    private readonly FrameTiming[] _timings = new FrameTiming[1];
    private bool _frameTimingEnabled;
    private XRDisplaySubsystem? _display;
    private float _nextScanAt;
    private float _nextRefreshAt;
    private float _lastGpuAt = float.NegativeInfinity;
    private float _lastCpuAt = float.NegativeInfinity;
    private ulong _lastFrameTimestamp;
    private int _droppedFramesAtLastReport;
    private bool _warningLogged;

    internal XrTelemetryFeature(FeatureContext context) : base(context) { }

    internal override string Name => "XR telemetry";
    internal float FrameBudgetMs { get; private set; } = 1000f / 90f;
    internal float GpuMs { get; private set; }
    internal bool GpuAvailable { get; private set; }
    internal string GpuSource { get; private set; } = "unavailable";
    internal bool RefreshRateKnown { get; private set; }
    internal bool DisplayRunning => _display != null && _display.running;
    private float CpuWorkMs { get; set; }

    internal override void OnEnable()
    {
        _frameTimingEnabled = FrameTimingManager.IsFeatureEnabled();
        CaptureDisplay();
        Log.LogInfo($"XR refresh budget {FrameBudgetMs:F2}ms; display running {DisplayRunning}; Unity frame timing {_frameTimingEnabled}.");
    }

    internal override void OnUpdate()
    {
        var now = Time.realtimeSinceStartup;
        if (!DisplayRunning && now >= _nextScanAt)
            CaptureDisplay();
        if (DisplayRunning && now >= _nextRefreshAt)
            RefreshDisplayBudget();
        var gpuSeconds = 0f;
        var xrGpu = DisplayRunning && _display!.TryGetAppGPUTimeLastFrame(out gpuSeconds) && Valid(gpuSeconds * 1000f);
        if (xrGpu)
            RecordGpu(gpuSeconds * 1000f, now, "XR");
        if (_frameTimingEnabled)
            SampleFrameTimingManager(now, xrGpu);
        GpuAvailable = now - _lastGpuAt <= 0.25f;
        if (!GpuAvailable && !_warningLogged && now >= 2f)
        {
            _warningLogged = true;
            Log.LogInfo($"GPU timing unavailable; resolution control can use a bounded wall-frame trial. Unity frame timing enabled: {_frameTimingEnabled}; refresh budget is {(RefreshRateKnown ? "reported by XR" : "estimated at 90Hz")}.");
        }
    }

    internal string ReadDroppedFrames()
    {
        if (!DisplayRunning || !_display!.TryGetDroppedFrameCount(out var totalDropped))
            return "unavailable";
        var dropped = Math.Max(0, totalDropped - _droppedFramesAtLastReport);
        _droppedFramesAtLastReport = totalDropped;
        return dropped.ToString();
    }

    internal string ReadGpuTime() => GpuAvailable ? $"{GpuMs:F2}ms ({GpuSource})" : "unavailable";
    internal string ReadCpuTime() => CpuWorkMs > 0f && Time.realtimeSinceStartup - _lastCpuAt <= 0.25f ? $"{CpuWorkMs:F2}ms" : "unavailable";

    internal string ReadRenderTarget()
    {
        if (!DisplayRunning || _display!.GetRenderPassCount() == 0)
            return "unavailable";
        _display.GetRenderPass(0, out var pass);
        return $"{pass.renderTargetDesc.width}x{pass.renderTargetDesc.height}, XR scale {_display.scaleOfAllRenderTargets:F2}";
    }

    private void CaptureDisplay()
    {
        var previous = _display;
        _nextScanAt = Time.realtimeSinceStartup + 1f;
        _display = null;
        _displays.Clear();
        SubsystemManager.GetSubsystems(_displays);
        foreach (var display in _displays)
        {
            if (display == null || !display.running)
                continue;
            _display = display;
            RefreshDisplayBudget();
            if (!ReferenceEquals(previous, display))
            {
                if (display.TryGetDroppedFrameCount(out var droppedFrames))
                    _droppedFramesAtLastReport = droppedFrames;
                Log.LogInfo($"XR display {display.subsystemDescriptor.id}: frame budget {FrameBudgetMs:F2}ms, refresh known {RefreshRateKnown}.");
            }
            return;
        }
        RefreshRateKnown = false;
    }

    private void SampleFrameTimingManager(float now, bool xrGpu)
    {
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, _timings) == 0 || _timings[0].frameStartTimestamp == _lastFrameTimestamp)
            return;
        var timing = _timings[0];
        _lastFrameTimestamp = timing.frameStartTimestamp;
        var cpu = (float)Math.Max(timing.cpuMainThreadFrameTime - timing.cpuMainThreadPresentWaitTime, timing.cpuRenderThreadFrameTime);
        CpuWorkMs = Valid(cpu) ? cpu : 0f;
        _lastCpuAt = now;
        if (!xrGpu && Valid((float)timing.gpuFrameTime))
            RecordGpu((float)timing.gpuFrameTime, now, "FrameTimingManager");
    }

    private void RecordGpu(float milliseconds, float now, string source)
    {
        GpuMs = milliseconds;
        _lastGpuAt = now;
        GpuSource = source;
    }

    private void RefreshDisplayBudget()
    {
        _nextRefreshAt = Time.realtimeSinceStartup + 2f;
        if (DisplayRunning && _display!.TryGetDisplayRefreshRate(out var refreshRate) && refreshRate >= 40f && refreshRate <= 360f)
        {
            FrameBudgetMs = 1000f / refreshRate;
            RefreshRateKnown = true;
        }
    }

    private static bool Valid(float value) => Numbers.IsPositiveFinite(value) && value < 1000f;
}
