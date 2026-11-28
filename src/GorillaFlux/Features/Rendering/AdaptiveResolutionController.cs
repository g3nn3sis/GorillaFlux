using System;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Rendering;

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
    private const double WindowSeconds = 1d;
    private const double CooldownSeconds = 5d;
    private const double RecoverAfterSeconds = 12d;
    private const float MaxSampleMs = 100f;
    private const float MaxSampleSeconds = 0.1f;
    private const float GpuStep = 0.92f;
    private const float ProbeStep = 0.85f;
    private const float RecoverStep = 0.04f;
    private const int MaxProbeSteps = 2;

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

    internal AdaptiveResolutionController(float minimum, float maximum)
    {
        _maximum = Numbers.ClampFinite(maximum, 0.35f, 1f, 1f);
        _minimum = Numbers.ClampFinite(minimum, 0.35f, _maximum, 0.5f);
        Scale = _maximum;
    }

    internal float Scale { get; private set; }
    internal bool FrameTimeUnresponsive { get; private set; }
    internal ResolutionDecision Decision { get; private set; }

    internal bool Observe(float milliseconds, float budgetMs, float elapsedSeconds, bool gpuTiming)
    {
        Decision = ResolutionDecision.None;
        if (!IsSteadyStateSample(milliseconds, budgetMs, elapsedSeconds))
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
        if (_windowSeconds < WindowSeconds)
            return false;
        var mean = _windowTotalMs / _windowCount;
        var slowFraction = _slowCount / (double)_windowCount;
        var windowSeconds = _windowSeconds;
        ResetWindow();
        if (_clock < _nextChangeAt)
            return false;
        if (_probing)
            return FinishProbe(mean, budgetMs);
        if (slowFraction >= 0.6d && Scale > _minimum + 0.001f && (gpuTiming || !FrameTimeUnresponsive))
            return Reduce(mean, gpuTiming);
        if (mean < budgetMs * 0.7d && Scale < _maximum)
        {
            _stableSeconds += windowSeconds;
            if (_stableSeconds < RecoverAfterSeconds)
                return false;
            Scale = Math.Min(_maximum, Scale + RecoverStep);
            _stableSeconds = 0d;
            return Changed(ResolutionDecision.Recovered);
        }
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
        _nextChangeAt = _clock + CooldownSeconds;
    }

    private static bool IsSteadyStateSample(float milliseconds, float budgetMs, float elapsedSeconds) =>
        Numbers.IsPositiveFinite(milliseconds) && milliseconds <= MaxSampleMs &&
        Numbers.IsPositiveFinite(budgetMs) &&
        Numbers.IsPositiveFinite(elapsedSeconds) && elapsedSeconds <= MaxSampleSeconds;

    private bool Reduce(double mean, bool gpuTiming)
    {
        _stableSeconds = 0d;
        if (gpuTiming)
        {
            Scale = Math.Max(_minimum, Scale * GpuStep);
            return Changed(ResolutionDecision.GpuPressure);
        }
        _beforeProbeScale = Scale;
        _beforeProbeMs = mean;
        Scale = Math.Max(_minimum, Scale * ProbeStep);
        _probing = true;
        _probeSteps = 1;
        return Changed(ResolutionDecision.FrameTimeProbe);
    }

    private bool FinishProbe(double mean, float budgetMs)
    {
        _probing = false;
        if (mean <= _beforeProbeMs * 0.95d || mean <= budgetMs * 1.08d)
        {
            Decision = ResolutionDecision.ProbeAccepted;
            _nextChangeAt = _clock + CooldownSeconds;
            return false;
        }
        var canStepPastCompositorPlateau = _probeSteps < MaxProbeSteps && Scale > _minimum + 0.001f;
        if (canStepPastCompositorPlateau)
        {
            Scale = Math.Max(_minimum, Scale * ProbeStep);
            _probeSteps++;
            _probing = true;
            return Changed(ResolutionDecision.FrameTimeProbe);
        }
        Scale = _beforeProbeScale;
        FrameTimeUnresponsive = true;
        return Changed(ResolutionDecision.ProbeRejected);
    }

    private bool Changed(ResolutionDecision decision)
    {
        Decision = decision;
        _nextChangeAt = _clock + CooldownSeconds;
        return true;
    }

    private void ResetWindow()
    {
        _windowCount = 0;
        _slowCount = 0;
        _windowSeconds = 0d;
        _windowTotalMs = 0d;
    }
}
