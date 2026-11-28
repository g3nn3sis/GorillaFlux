using System;
using GorillaFlux.Core;
using GorillaFlux.Features.Telemetry;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux.Features.Rendering;

internal sealed class RenderingFeature : Feature
{
    private const float StartupGraceSeconds = 10f;
    private const float RefreshIntervalSeconds = 1f;
    private const float StandardMinimumScale = 0.7f;
    private const float MinimumProfileMaxScale = 0.6f;
    private const float ScaleTolerance = 0.001f;
    private static RenderingFeature? _active;

    private readonly RenderingConfig _config;
    private readonly XrTelemetryFeature _xr;
    private readonly CosmeticParticlePolicy _particles = new();
    private readonly DesktopViewQuality _desktop = new();
    private readonly ProfileStepDown _stepDown = new();
    private string _device = "";
    private int _graphicsMemoryMb;
    private float _startedAt;
    private GlobalVisualQuality? _global;
    private UniversalPipelineQuality? _pipeline;
    private AdaptiveResolutionController _controller = new(1f, 1f);
    private HardwareProfile _profile;
    private float _maximum = 1f;
    private float _minimum = 1f;
    private float _nextRefreshAt;
    private bool _suspended = true;
    private bool _headsetRunning;

    internal RenderingFeature(FeatureContext context, XrTelemetryFeature xr) : base(context)
    {
        _config = new RenderingConfig(Config);
        _xr = xr;
    }

    internal override string Name => "Rendering";
    internal static RenderingFeature? Active => _active;

    private bool SuppressParticles => State.LowHardwareActive && _config.DisableCosmeticParticlesOnLowHardware.Value;
    private bool ReduceDesktopView => State.LowHardwareActive && _headsetRunning && _config.ReduceDesktopViewOnLowHardware.Value;

    internal override void OnEnable()
    {
        _device = SystemInfo.graphicsDeviceName;
        _graphicsMemoryMb = SystemInfo.graphicsMemorySize;
        _startedAt = Time.realtimeSinceStartup;
        SetProfile(SelectProfile());
        State.DescribeRendering = Describe;
        _active = this;
        Patches.Apply(typeof(CosmeticParticlePatch));
    }

    internal override void OnStart() => CaptureBaseline();

    internal void FilterCosmeticParticles(ref bool visible) => _particles.FilterRequest(ref visible, SuppressParticles);

    internal override void OnUpdate()
    {
        CaptureBaseline();
        var now = Time.realtimeSinceStartup;
        if (_headsetRunning != _xr.DisplayRunning)
        {
            _headsetRunning = _xr.DisplayRunning;
            _nextRefreshAt = now;
        }
        if (now >= _nextRefreshAt)
        {
            _nextRefreshAt = now + RefreshIntervalSeconds;
            RefreshProfile();
            RefreshPipeline();
            Apply();
        }
        if (!CanAdapt(now))
        {
            Suspend();
            return;
        }
        if (_suspended)
        {
            _controller.Resume();
            _suspended = false;
        }
        var frameMs = _xr.GpuAvailable ? _xr.GpuMs : State.FrameIntervalMs;
        var changed = _controller.Observe(frameMs, _xr.FrameBudgetMs, Time.unscaledDeltaTime, _xr.GpuAvailable);
        if (changed)
            Apply();
        if (CanStepDown() && _stepDown.Observe(_profile, frameMs, _xr.FrameBudgetMs, Time.unscaledDeltaTime, ResolutionExhausted()))
        {
            Log.LogInfo($"Frames kept missing the {_xr.FrameBudgetMs:F2}ms headset budget at resolution cap {_controller.Scale:F2}; stepping rendering profile down to {_stepDown.Floor}.");
            _nextRefreshAt = now;
        }
        if (_controller.Decision != ResolutionDecision.None)
            Log.LogInfo($"Resolution control {_controller.Decision}: cap {_controller.Scale:F2}; timing {(_xr.GpuAvailable ? _xr.GpuSource : "wall frame interval")}; frame budget {_xr.FrameBudgetMs:F2}ms. Unresponsive fallback: {_controller.FrameTimeUnresponsive}.");
    }

    internal override void OnDisable()
    {
        _active = null;
        State.LowHardwareActive = false;
        State.DescribeRendering = () => "disabled";
        _pipeline?.Restore();
        _global?.Restore();
        _particles.Restore();
        _desktop.Restore();
    }

    private bool CanAdapt(float now) =>
        _config.AdaptiveVisualQuality.Value && !State.Paused && !State.Loading && now - _startedAt >= StartupGraceSeconds && _pipeline?.Asset != null;

    private bool CanStepDown() =>
        _config.AutomaticProfileStepDown.Value && _config.HardwareProfile.Value == HardwareProfile.Automatic && _headsetRunning && _xr.RefreshRateKnown;

    private bool ResolutionExhausted() => _controller.Scale <= _minimum + ScaleTolerance || _controller.FrameTimeUnresponsive;

    private HardwareProfile SelectProfile()
    {
        var selected = HardwareProfileRules.Select(_config.HardwareProfile.Value, _device, _graphicsMemoryMb);
        return _config.HardwareProfile.Value == HardwareProfile.Automatic ? ProfileStepDown.MoreReduced(selected, _stepDown.Floor) : selected;
    }

    private void Suspend()
    {
        if (_controller.Suspend())
            Apply();
        if (!_config.AdaptiveVisualQuality.Value && Math.Abs(_controller.Scale - _maximum) > 0.001f)
        {
            _controller = new AdaptiveResolutionController(_minimum, _maximum);
            Apply();
        }
        _suspended = true;
    }

    private void CaptureBaseline()
    {
        if (_global != null)
            return;
        _global = new GlobalVisualQuality();
        RefreshPipeline();
        Apply();
        _nextRefreshAt = Time.realtimeSinceStartup + RefreshIntervalSeconds;
        Log.LogInfo($"Rendering profile {_profile}: GPU {_device}, reported VRAM {_graphicsMemoryMb}MB, system RAM {SystemInfo.systemMemorySize}MB, CPU threads {SystemInfo.processorCount}. Resolution cap {_maximum:F2}, minimum {_minimum:F2}.");
    }

    private void RefreshProfile()
    {
        var next = SelectProfile();
        var (maximum, minimum) = ScaleRange(next);
        if (next == _profile && Math.Abs(maximum - _maximum) < 0.001f && Math.Abs(minimum - _minimum) < 0.001f)
            return;
        _pipeline?.Restore();
        _pipeline = null;
        _global?.Restore();
        _global = new GlobalVisualQuality();
        SetProfile(next);
        _suspended = true;
        Log.LogInfo($"Rendering profile changed to {_profile}; resolution cap {_maximum:F2}, minimum {_minimum:F2}.");
    }

    private void SetProfile(HardwareProfile profile)
    {
        _profile = profile;
        (_maximum, _minimum) = ScaleRange(profile);
        _controller = new AdaptiveResolutionController(_minimum, _maximum);
        State.LowHardwareActive = HardwareProfileRules.IsReduced(profile);
    }

    private (float Maximum, float Minimum) ScaleRange(HardwareProfile profile)
    {
        var lowMaximum = Numbers.ClampFinite(_config.LowHardwareRenderScale.Value, 0.5f, 1f, 0.7f);
        var maximum = profile switch
        {
            HardwareProfile.Standard => 1f,
            HardwareProfile.Low => lowMaximum,
            _ => Math.Min(MinimumProfileMaxScale, lowMaximum)
        };
        var minimum = Numbers.ClampFinite(_config.MinimumRenderScale.Value, 0.35f, maximum, 0.5f);
        if (profile == HardwareProfile.Standard)
            minimum = Math.Max(StandardMinimumScale, minimum);
        return (maximum, minimum);
    }

    private void RefreshPipeline()
    {
        var active = GraphicsSettings.currentRenderPipeline;
        if (active == null)
            active = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
        var asset = active as UniversalRenderPipelineAsset;
        if (ReferenceEquals(_pipeline?.Asset, asset))
            return;
        _pipeline?.Restore();
        _pipeline = asset == null ? null : new UniversalPipelineQuality(asset);
        if (asset != null)
            Log.LogInfo($"URP asset {asset.name}: original render scale {asset.renderScale:F2}, MSAA {asset.msaaSampleCount}, shadow distance {asset.shadowDistance:F1}m; profile {_profile}.");
        _controller.Suspend();
        _controller.Resume();
    }

    private void Apply()
    {
        var minimumDetail = Numbers.ClampFinite(_config.MinimumVisualQualityScale.Value, 0.25f, 1f, 0.55f);
        var detailScale = Math.Max(minimumDetail, Math.Min(1f, _controller.Scale / _maximum));
        _pipeline?.Apply(_profile, _config, _controller.Scale, detailScale);
        _global?.Apply(_profile, _config, detailScale, _pipeline?.Asset != null);
        _particles.Apply(SuppressParticles);
        _desktop.Apply(ReduceDesktopView);
    }

    private string Describe() => $"{_profile}, render scale {_pipeline?.RenderScale ?? 1f:F2}, resolution cap {_controller.Scale:F2}, desktop view {_desktop.Description}";
}
