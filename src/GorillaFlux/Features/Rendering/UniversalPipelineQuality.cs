using System;
using GorillaFlux.Core;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux.Features.Rendering;

internal sealed class UniversalPipelineQuality
{
    private const int LowShadowmapResolution = 512;
    private readonly OwnedSetting<float> _renderScale;
    private readonly OwnedSetting<float> _shadowDistance;
    private readonly OwnedSetting<int> _msaa;
    private readonly OwnedSetting<int> _cascades;
    private readonly OwnedSetting<int> _mainShadowResolution;
    private readonly OwnedSetting<int> _additionalShadowResolution;
    private readonly OwnedSetting<int> _additionalLights;

    internal UniversalPipelineQuality(UniversalRenderPipelineAsset asset)
    {
        Asset = asset;
        _renderScale = new(() => asset.renderScale, value => asset.renderScale = value);
        _shadowDistance = new(() => asset.shadowDistance, value => asset.shadowDistance = value);
        _msaa = new(() => asset.msaaSampleCount, value => asset.msaaSampleCount = value);
        _cascades = new(() => asset.shadowCascadeCount, value => asset.shadowCascadeCount = value);
        _mainShadowResolution = new(() => asset.mainLightShadowmapResolution, value => asset.mainLightShadowmapResolution = value);
        _additionalShadowResolution = new(() => asset.additionalLightsShadowmapResolution, value => asset.additionalLightsShadowmapResolution = value);
        _additionalLights = new(() => asset.maxAdditionalLightsCount, value => asset.maxAdditionalLightsCount = value);
    }

    internal UniversalRenderPipelineAsset Asset { get; }
    internal float RenderScale => Asset == null ? 1f : Asset.renderScale;

    internal void Apply(HardwareProfile profile, RenderingConfig config, float renderScale, float detailScale)
    {
        if (Asset == null)
            return;
        var baselineScale = _renderScale.Baseline;
        if (profile == HardwareProfile.Standard)
        {
            _renderScale.Set(baselineScale * renderScale);
            _shadowDistance.Set(_shadowDistance.Baseline * detailScale);
            return;
        }
        _renderScale.Set(Math.Min(baselineScale, renderScale));
        var shadowCap = Numbers.ClampFinite(config.LowHardwareShadowDistance.Value, 0f, 100f, 0f);
        _shadowDistance.Set(Math.Min(_shadowDistance.Baseline, shadowCap) * detailScale);
        _msaa.Set(Math.Min(_msaa.Baseline, profile == HardwareProfile.Minimum ? 1 : 2));
        _cascades.Set(Math.Min(_cascades.Baseline, 1));
        _mainShadowResolution.Set(Math.Min(_mainShadowResolution.Baseline, LowShadowmapResolution));
        _additionalShadowResolution.Set(Math.Min(_additionalShadowResolution.Baseline, LowShadowmapResolution));
        _additionalLights.Set(Math.Min(_additionalLights.Baseline, Math.Max(0, Math.Min(8, config.LowHardwareAdditionalLights.Value))));
    }

    internal void Restore()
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
