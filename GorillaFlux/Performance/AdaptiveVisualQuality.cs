using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux;

internal sealed class AdaptiveVisualQuality : IDisposable
{
    private readonly FluxSettings _settings;
    private readonly ManualLogSource _log;
    private readonly CosmeticParticlePolicy _particles = new();
    private readonly DesktopViewQuality _desktop = new();
    private readonly string _device;
    private readonly int _graphicsMemoryMb;
    private readonly float _startedAt;
    private GlobalVisualQuality? _global;
    private UniversalPipelineQuality? _pipeline;
    private AdaptiveResolutionController _controller;
    private float _nextRefreshAt;
    private float _maximum;
    private float _minimum;
    private bool _suspended = true;
    private bool _disposed;
    private bool _failed;
    private bool _xrRunning;

    internal HardwareProfile Profile { get; private set; }
    internal bool LowHardwareActive => !_failed && Profile is HardwareProfile.Low or HardwareProfile.Minimum;
    internal float Scale => _controller.Scale;
    internal string Description => _failed ? "disabled after rendering error" : $"{Profile}, render scale {_pipeline?.RenderScale ?? 1f:F2}, resolution cap {Scale:F2}, desktop view {_desktop.Description}";

    internal AdaptiveVisualQuality(FluxSettings settings, ManualLogSource log)
    {
        _settings = settings;
        _log = log;
        _device = SystemInfo.graphicsDeviceName;
        _graphicsMemoryMb = SystemInfo.graphicsMemorySize;
        _startedAt = Time.realtimeSinceStartup;
        Profile = HardwareProfileRules.Select(settings.HardwareProfile.Value, _device, _graphicsMemoryMb);
        _controller = CreateController();
    }

    internal void CaptureBaseline()
    {
        if (_global != null || _disposed || _failed)
            return;
        try
        {
            CaptureBaselineCore();
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    private void CaptureBaselineCore()
    {
        _global = new GlobalVisualQuality();
        RefreshPipeline();
        Apply();
        _nextRefreshAt = Time.realtimeSinceStartup + 1f;
        _log.LogInfo($"Rendering profile {Profile}: GPU {_device}, reported VRAM {_graphicsMemoryMb}MB, system RAM {SystemInfo.systemMemorySize}MB, CPU threads {SystemInfo.processorCount}. Resolution cap {_maximum:F2}, minimum {_minimum:F2}.");
    }

    internal void FilterCosmeticParticles(ref bool visible)
    {
        if (!_failed)
            _particles.FilterRequest(ref visible, SuppressParticles);
    }

    internal void Update(XrTelemetry xr, float frameIntervalMs, bool loading, bool paused)
    {
        if (_disposed || _failed)
            return;
        try
        {
            UpdateCore(xr, frameIntervalMs, loading, paused);
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    private void UpdateCore(XrTelemetry xr, float frameIntervalMs, bool loading, bool paused)
    {
        CaptureBaseline();
        if (_failed)
            return;
        var now = Time.realtimeSinceStartup;
        if (_xrRunning != xr.DisplayRunning)
        {
            _xrRunning = xr.DisplayRunning;
            _nextRefreshAt = now;
        }
        if (now >= _nextRefreshAt)
        {
            _nextRefreshAt = now + 1f;
            RefreshProfile();
            RefreshPipeline();
            Apply();
        }
        if (!_settings.AdaptiveVisualQuality.Value || paused || loading || now - _startedAt < 10f || _pipeline == null || _pipeline.Asset == null)
        {
            if (_controller.Suspend())
                Apply();
            if (!_settings.AdaptiveVisualQuality.Value && Math.Abs(_controller.Scale - _maximum) > 0.001f)
            {
                _controller = CreateController();
                Apply();
            }
            _suspended = true;
            return;
        }
        if (_suspended)
        {
            _controller.Resume();
            _suspended = false;
        }
        var changed = _controller.Observe(xr.GpuAvailable ? xr.GpuMs : frameIntervalMs, xr.FrameBudgetMs, Time.unscaledDeltaTime, xr.GpuAvailable);
        if (changed)
            Apply();
        if (_controller.Decision != ResolutionDecision.None)
            _log.LogInfo($"Resolution control {_controller.Decision}: cap {_controller.Scale:F2}; timing {(xr.GpuAvailable ? xr.GpuSource : "wall frame interval")}; frame budget {xr.FrameBudgetMs:F2}ms. Unresponsive fallback: {_controller.FrameTimeUnresponsive}.");
    }

    private bool SuppressParticles => LowHardwareActive && _settings.DisableCosmeticParticlesOnLowHardware.Value;
    // Without a running headset the shoulder camera may be the only view, so it keeps the game's settings.
    private bool ReduceDesktopView => LowHardwareActive && _xrRunning && _settings.ReduceDesktopViewOnLowHardware.Value;

    private AdaptiveResolutionController CreateController()
    {
        var lowMaximum = HardwareProfileRules.ClampFinite(_settings.LowHardwareRenderScale.Value, 0.5f, 1f, 0.7f);
        _maximum = Profile == HardwareProfile.Standard ? 1f : Profile == HardwareProfile.Low ? lowMaximum : Math.Min(0.6f, lowMaximum);
        _minimum = HardwareProfileRules.ClampFinite(_settings.MinimumRenderScale.Value, 0.35f, _maximum, 0.5f);
        if (Profile == HardwareProfile.Standard)
            _minimum = Math.Max(0.7f, _minimum);
        return new AdaptiveResolutionController(_minimum, _maximum);
    }

    private void RefreshProfile()
    {
        var next = HardwareProfileRules.Select(_settings.HardwareProfile.Value, _device, _graphicsMemoryMb);
        var lowMaximum = HardwareProfileRules.ClampFinite(_settings.LowHardwareRenderScale.Value, 0.5f, 1f, 0.7f);
        var maximum = next == HardwareProfile.Standard ? 1f : next == HardwareProfile.Low ? lowMaximum : Math.Min(0.6f, lowMaximum);
        var minimum = HardwareProfileRules.ClampFinite(_settings.MinimumRenderScale.Value, 0.35f, maximum, 0.5f);
        if (next == HardwareProfile.Standard)
            minimum = Math.Max(0.7f, minimum);
        if (Profile == next && Math.Abs(maximum - _maximum) < 0.001f && Math.Abs(minimum - _minimum) < 0.001f)
            return;
        _pipeline?.Dispose();
        _pipeline = null;
        _global?.Dispose();
        _global = new GlobalVisualQuality();
        Profile = next;
        _controller = CreateController();
        _suspended = true;
        _log.LogInfo($"Rendering profile changed to {Profile}; resolution cap {_maximum:F2}, minimum {_minimum:F2}.");
    }

    private void RefreshPipeline()
    {
        var active = GraphicsSettings.currentRenderPipeline;
        if (active == null)
            active = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
        var asset = active as UniversalRenderPipelineAsset;
        if (ReferenceEquals(_pipeline?.Asset, asset))
            return;
        _pipeline?.Dispose();
        _pipeline = asset == null ? null : new UniversalPipelineQuality(asset);
        if (asset != null)
            _log.LogInfo($"URP asset {asset.name}: original render scale {asset.renderScale:F2}, MSAA {asset.msaaSampleCount}, shadow distance {asset.shadowDistance:F1}m; profile {Profile}.");
        _controller.Suspend();
        _controller.Resume();
    }

    private void Apply()
    {
        var minimumDetail = HardwareProfileRules.ClampFinite(_settings.MinimumVisualQualityScale.Value, 0.25f, 1f, 0.55f);
        var detailScale = Math.Max(minimumDetail, Math.Min(1f, _controller.Scale / _maximum));
        _pipeline?.Apply(Profile, _settings, _controller.Scale, detailScale);
        _global?.Apply(Profile, _settings, detailScale, _pipeline?.Asset != null);
        _particles.Apply(SuppressParticles);
        _desktop.Apply(ReduceDesktopView);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        RestoreSettings();
    }

    private void DisableAfterFailure(Exception exception)
    {
        _failed = true;
        RestoreSettings();
        _log.LogError($"Rendering control disabled after an error; other GorillaFlux systems remain active: {exception}");
    }

    private void RestoreSettings()
    {
        RestoreSafely(() => _pipeline?.Dispose(), "URP");
        RestoreSafely(() => _global?.Dispose(), "global quality");
        RestoreSafely(_particles.Restore, "cosmetic particles");
        RestoreSafely(_desktop.Dispose, "desktop view");
    }

    private void RestoreSafely(Action restore, string name)
    {
        try
        {
            restore();
        }
        catch (Exception exception)
        {
            _log.LogWarning($"Could not restore {name}: {exception.Message}");
        }
    }
}
