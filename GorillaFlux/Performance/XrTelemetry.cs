using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaFlux;

internal sealed class XrTelemetry
{
    private readonly ManualLogSource _log;
    private readonly List<XRDisplaySubsystem> _displays = new(2);
    private readonly FrameTiming[] _timings = new FrameTiming[1];
    private readonly bool _frameTimingEnabled;
    private XRDisplaySubsystem? _display;
    private float _nextScanAt;
    private float _nextRefreshAt;
    private float _gpuMs;
    private float _lastGpuAt = float.NegativeInfinity;
    private float _lastCpuAt = float.NegativeInfinity;
    private float _frameBudgetMs = 1000f / 90f;
    private ulong _lastFrameTimestamp;
    private int _droppedFramesAtLastReport;
    private bool _gpuAvailable;
    private bool _warningLogged;

    internal XrTelemetry(ManualLogSource log)
    {
        _log = log;
        _frameTimingEnabled = FrameTimingManager.IsFeatureEnabled();
    }

    internal float FrameBudgetMs => _frameBudgetMs;
    internal float GpuMs => _gpuMs;
    internal bool GpuAvailable => _gpuAvailable;
    internal bool DisplayRunning => _display != null && _display.running;
    internal string GpuSource { get; private set; } = "unavailable";
    internal bool RefreshRateKnown { get; private set; }
    internal float CpuWorkMs { get; private set; }

    internal void CaptureDisplay()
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
                _log.LogInfo($"XR display {display.subsystemDescriptor.id}: frame budget {_frameBudgetMs:F2}ms, refresh known {RefreshRateKnown}.");
            }
            return;
        }
        RefreshRateKnown = false;
    }

    internal void Update()
    {
        var now = Time.realtimeSinceStartup;
        if ((_display == null || !_display.running) && now >= _nextScanAt)
            CaptureDisplay();
        if (_display != null && _display.running && now >= _nextRefreshAt)
            RefreshDisplayBudget();
        var gpuSeconds = 0f;
        var xrGpu = _display != null && _display.running && _display.TryGetAppGPUTimeLastFrame(out gpuSeconds) && Valid(gpuSeconds * 1000f);
        if (xrGpu)
        {
            RecordGpu(gpuSeconds * 1000f, now, "XR");
        }
        if (_frameTimingEnabled)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0 && _timings[0].frameStartTimestamp != _lastFrameTimestamp)
            {
                var timing = _timings[0];
                _lastFrameTimestamp = timing.frameStartTimestamp;
                var cpu = (float)Math.Max(timing.cpuMainThreadFrameTime - timing.cpuMainThreadPresentWaitTime, timing.cpuRenderThreadFrameTime);
                CpuWorkMs = Valid(cpu) ? cpu : 0f;
                _lastCpuAt = now;
                if (!xrGpu && Valid((float)timing.gpuFrameTime))
                    RecordGpu((float)timing.gpuFrameTime, now, "FrameTimingManager");
            }
        }
        _gpuAvailable = now - _lastGpuAt <= 0.25f;
        if (!_gpuAvailable && !_warningLogged && now >= 2f)
        {
            _warningLogged = true;
            _log.LogInfo($"GPU timing unavailable; resolution control can use a bounded wall-frame trial. Unity frame timing enabled: {_frameTimingEnabled}; refresh budget is {(RefreshRateKnown ? "reported by XR" : "estimated at 90Hz")}.");
        }
    }

    private void RecordGpu(float milliseconds, float now, string source)
    {
        if (!Valid(milliseconds))
            return;
        _gpuMs = milliseconds;
        _lastGpuAt = now;
        GpuSource = source;
    }

    private void RefreshDisplayBudget()
    {
        _nextRefreshAt = Time.realtimeSinceStartup + 2f;
        if (_display != null && _display.running && _display.TryGetDisplayRefreshRate(out var refreshRate) && refreshRate >= 40f && refreshRate <= 360f)
        {
            _frameBudgetMs = 1000f / refreshRate;
            RefreshRateKnown = true;
        }
    }

    internal string ReadDroppedFrames()
    {
        if (_display == null || !_display.running || !_display.TryGetDroppedFrameCount(out var totalDropped))
            return "unavailable";
        var dropped = Math.Max(0, totalDropped - _droppedFramesAtLastReport);
        _droppedFramesAtLastReport = totalDropped;
        return dropped.ToString();
    }

    internal string ReadGpuTime() => GpuAvailable ? $"{_gpuMs:F2}ms ({GpuSource})" : "unavailable";
    internal string ReadCpuTime() => CpuWorkMs > 0f && Time.realtimeSinceStartup - _lastCpuAt <= 0.25f ? $"{CpuWorkMs:F2}ms" : "unavailable";
    internal string ReadRenderTarget()
    {
        if (_display == null || !_display.running || _display.GetRenderPassCount() == 0)
            return "unavailable";
        _display.GetRenderPass(0, out var pass);
        return $"{pass.renderTargetDesc.width}x{pass.renderTargetDesc.height}, XR scale {_display.scaleOfAllRenderTargets:F2}";
    }
    private static bool Valid(float value) => value > 0f && value < 1000f && !float.IsNaN(value) && !float.IsInfinity(value);
}
