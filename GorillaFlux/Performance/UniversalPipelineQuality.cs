using System;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux;

internal sealed class UniversalPipelineQuality : IDisposable
{
    private readonly OwnedSetting<float> _renderScale;
    private readonly OwnedSetting<float> _shadowDistance;
    private readonly OwnedSetting<int> _msaa;
    private readonly OwnedSetting<int> _cascades;
    private readonly OwnedSetting<int> _mainShadowResolution;
    private readonly OwnedSetting<int> _additionalShadowResolution;
    private readonly OwnedSetting<int> _additionalLights;

    internal UniversalRenderPipelineAsset Asset { get; }
    internal float RenderScale => Asset == null ? 1f : Asset.renderScale;

    internal UniversalPipelineQuality(UniversalRenderPipelineAsset asset)
    {
        Asset = asset;
        _renderScale = new OwnedSetting<float>(() => asset.renderScale, value => asset.renderScale = value);
        _shadowDistance = new OwnedSetting<float>(() => asset.shadowDistance, value => asset.shadowDistance = value);
        _msaa = new OwnedSetting<int>(() => asset.msaaSampleCount, value => asset.msaaSampleCount = value);
        _cascades = new OwnedSetting<int>(() => asset.shadowCascadeCount, value => asset.shadowCascadeCount = value);
        _mainShadowResolution = new OwnedSetting<int>(() => asset.mainLightShadowmapResolution, value => asset.mainLightShadowmapResolution = value);
        _additionalShadowResolution = new OwnedSetting<int>(() => asset.additionalLightsShadowmapResolution, value => asset.additionalLightsShadowmapResolution = value);
        _additionalLights = new OwnedSetting<int>(() => asset.maxAdditionalLightsCount, value => asset.maxAdditionalLightsCount = value);
    }

    internal void Apply(HardwareProfile profile, FluxSettings settings, float renderScale, float detailScale)
    {
        if (Asset == null)
            return;
        var baselineScale = _renderScale.Baseline;
        _renderScale.Set(profile == HardwareProfile.Standard ? baselineScale * renderScale : Math.Min(baselineScale, renderScale));
        if (profile == HardwareProfile.Standard)
        {
            _shadowDistance.Set(_shadowDistance.Baseline * detailScale);
            return;
        }
        var shadowCap = HardwareProfileRules.ClampFinite(settings.LowHardwareShadowDistance.Value, 0f, 100f, 0f);
        _shadowDistance.Set(Math.Min(_shadowDistance.Baseline, shadowCap) * detailScale);
        _msaa.Set(Math.Min(_msaa.Baseline, profile == HardwareProfile.Minimum ? 1 : 2));
        _cascades.Set(Math.Min(_cascades.Baseline, 1));
        _mainShadowResolution.Set(Math.Min(_mainShadowResolution.Baseline, 512));
        _additionalShadowResolution.Set(Math.Min(_additionalShadowResolution.Baseline, 512));
        _additionalLights.Set(Math.Min(_additionalLights.Baseline, Math.Max(0, Math.Min(8, settings.LowHardwareAdditionalLights.Value))));
    }

    public void Dispose()
    {
        if (Asset == null)
            return;
        _renderScale.Restore();
        _shadowDistance.Restore();
        _msaa.Restore();
        _cascades.Restore();
        _mainShadowResolution.Restore();
        _additionalShadowResolution.Restore();
        _additionalLights.Restore();
    }
}
