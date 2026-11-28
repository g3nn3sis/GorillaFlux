using System;
using UnityEngine;

namespace GorillaFlux;

internal sealed class GlobalVisualQuality : IDisposable
{
    private readonly OwnedSetting<float> _lod = new(() => QualitySettings.lodBias, value => QualitySettings.lodBias = value);
    private readonly OwnedSetting<float> _shadows = new(() => QualitySettings.shadowDistance, value => QualitySettings.shadowDistance = value);
    private readonly OwnedSetting<int> _mipmaps = new(() => QualitySettings.globalTextureMipmapLimit, value => QualitySettings.globalTextureMipmapLimit = value);
    private readonly OwnedSetting<AnisotropicFiltering> _anisotropic = new(() => QualitySettings.anisotropicFiltering, value => QualitySettings.anisotropicFiltering = value);
    private readonly OwnedSetting<bool> _realtimeProbes = new(() => QualitySettings.realtimeReflectionProbes, value => QualitySettings.realtimeReflectionProbes = value);
    private readonly OwnedSetting<SkinWeights> _skinWeights = new(() => QualitySettings.skinWeights, value => QualitySettings.skinWeights = value);

    internal void Apply(HardwareProfile profile, FluxSettings settings, float detailScale, bool universalPipeline)
    {
        var lodScale = profile == HardwareProfile.Standard ? 1f : profile == HardwareProfile.Low ? 0.6f : 0.45f;
        _lod.Set(_lod.Baseline * lodScale * detailScale);
        if (!universalPipeline)
        {
            var shadowCap = profile == HardwareProfile.Standard ? _shadows.Baseline : HardwareProfileRules.ClampFinite(settings.LowHardwareShadowDistance.Value, 0f, 100f, 0f);
            _shadows.Set(Math.Min(_shadows.Baseline, shadowCap) * detailScale);
        }
        if (profile == HardwareProfile.Standard)
            return;
        _mipmaps.Set(Math.Max(_mipmaps.Baseline, Math.Max(0, Math.Min(2, settings.LowHardwareTextureMipmapLimit.Value))));
        _anisotropic.Set(AnisotropicFiltering.Disable);
        // Custom maps may ship realtime probes, each re-rendering a cubemap; baked probes keep working.
        if (settings.DisableRealtimeReflectionProbesOnLowHardware.Value)
            _realtimeProbes.Set(false);
        if (profile == HardwareProfile.Minimum && _skinWeights.Baseline is SkinWeights.FourBones or SkinWeights.Unlimited)
            _skinWeights.Set(SkinWeights.TwoBones);
    }

    public void Dispose()
    {
        _lod.Restore();
        _shadows.Restore();
        _mipmaps.Restore();
        _anisotropic.Restore();
        _realtimeProbes.Restore();
        _skinWeights.Restore();
    }
}
