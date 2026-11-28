using System;

namespace GorillaFlux;

internal enum ResolutionDecision
{
    None,
    GpuPressure,
    Recovered,
    FrameTimeProbe,
    ProbeAccepted,
    ProbeRejected
}

internal sealed class AdaptiveResolutionController
{
    private readonly float _minimum;
    private readonly float _maximum;
    private double _clock;
    private double _nextChangeAt;
    private double _windowSeconds;
    private double _windowTotalMs;
    private double _stableSeconds;
    private int _windowCount;
    private int _slowCount;
    private bool _gpuWindow;
    private bool _probing;
    private int _probeSteps;
    private float _beforeProbeScale;
    private double _beforeProbeMs;

    internal float Scale { get; private set; }
    internal bool FrameTimeUnresponsive { get; private set; }
    internal ResolutionDecision Decision { get; private set; }

    internal AdaptiveResolutionController(float minimum, float maximum)
    {
        _maximum = HardwareProfileRules.ClampFinite(maximum, 0.35f, 1f, 1f);
        _minimum = HardwareProfileRules.ClampFinite(minimum, 0.35f, _maximum, 0.5f);
        Scale = _maximum;
    }

    internal bool Observe(float milliseconds, float budgetMs, float elapsedSeconds, bool gpuTiming)
    {
        Decision = ResolutionDecision.None;
        if (!IsValid(milliseconds) || milliseconds > 100f || !IsValid(budgetMs) || !IsValid(elapsedSeconds) || elapsedSeconds > 0.1f)
        {
            ResetWindow();
            _stableSeconds = 0d;
            return false;
        }
        _clock += elapsedSeconds;
        if (_windowCount > 0 && _gpuWindow != gpuTiming)
            ResetWindow();
        _gpuWindow = gpuTiming;
        if (gpuTiming)
            _probing = false;
        _windowSeconds += elapsedSeconds;
        _windowTotalMs += milliseconds;
        _windowCount++;
        if (milliseconds > budgetMs * (gpuTiming ? 0.92f : 1.2f))
            _slowCount++;
        if (_windowSeconds < 1d)
            return false;
        var mean = _windowTotalMs / _windowCount;
        var slowFraction = _slowCount / (double)_windowCount;
        var windowSeconds = _windowSeconds;
        ResetWindow();
        if (_clock < _nextChangeAt)
            return false;
        if (_probing)
        {
            _probing = false;
            if (mean <= _beforeProbeMs * 0.95d || mean <= budgetMs * 1.08d)
            {
                Decision = ResolutionDecision.ProbeAccepted;
                _nextChangeAt = _clock + 5d;
                return false;
            }
            if (_probeSteps < 2 && Scale > _minimum + 0.001f)
            {
                Scale = Math.Max(_minimum, Scale * 0.85f);
                _probeSteps++;
                _probing = true;
                Decision = ResolutionDecision.FrameTimeProbe;
                _nextChangeAt = _clock + 5d;
                return true;
            }
            Scale = _beforeProbeScale;
            FrameTimeUnresponsive = true;
            Decision = ResolutionDecision.ProbeRejected;
            _nextChangeAt = _clock + 5d;
            return true;
        }
        if (slowFraction >= 0.6d && Scale > _minimum + 0.001f && (gpuTiming || !FrameTimeUnresponsive))
        {
            _stableSeconds = 0d;
            if (gpuTiming)
            {
                Scale = Math.Max(_minimum, Scale * 0.92f);
                Decision = ResolutionDecision.GpuPressure;
            }
            else
            {
                _beforeProbeScale = Scale;
                _beforeProbeMs = mean;
                Scale = Math.Max(_minimum, Scale * 0.85f);
                _probing = true;
                _probeSteps = 1;
                Decision = ResolutionDecision.FrameTimeProbe;
            }
            _nextChangeAt = _clock + 5d;
            return true;
        }
        if (mean < budgetMs * 0.7d && Scale < _maximum)
        {
            _stableSeconds += windowSeconds;
            if (_stableSeconds >= 12d)
            {
                Scale = Math.Min(_maximum, Scale + 0.04f);
                _stableSeconds = 0d;
                _nextChangeAt = _clock + 5d;
                Decision = ResolutionDecision.Recovered;
                return true;
            }
        }
        else
            _stableSeconds = 0d;
        return false;
    }

    internal bool Suspend()
    {
        ResetWindow();
        _stableSeconds = 0d;
        if (!_probing)
            return false;
        _probing = false;
        Scale = _beforeProbeScale;
        Decision = ResolutionDecision.ProbeRejected;
        return true;
    }

    internal void Resume()
    {
        ResetWindow();
        FrameTimeUnresponsive = false;
        _nextChangeAt = _clock + 5d;
    }

    private void ResetWindow()
    {
        _windowCount = 0;
        _slowCount = 0;
        _windowSeconds = 0d;
        _windowTotalMs = 0d;
    }

    private static bool IsValid(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
}
