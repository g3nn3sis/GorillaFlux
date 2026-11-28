using UnityEngine;

namespace GorillaFlux.Features.Rendering;

internal sealed class CosmeticParticlePolicy
{
    private static readonly int ParticleMask = UnityLayerExtensions.ToLayerMask(UnityLayer.GorillaCosmeticParticle);
    private GorillaTagger? _tagger;
    private bool _requested;
    private bool _known;
    private bool _applying;
    private bool _lastApplied;

    internal void FilterRequest(ref bool visible, bool suppress)
    {
        if (_applying)
            return;
        _requested = visible;
        _known = true;
        visible &= !suppress;
        _lastApplied = visible;
    }

    internal void Apply(bool suppress)
    {
        var tagger = GorillaTagger.Instance;
        if (tagger == null || tagger.mainCamera == null || tagger.MirrorCameraCullingMask == null)
            return;
        var camera = tagger.mainCamera.GetComponent<Camera>();
        if (camera == null)
            return;
        var visibleNow = (camera.cullingMask & ParticleMask) != 0;
        if (!_known)
        {
            _requested = visibleNow;
            _known = true;
        }
        var desired = _requested && !suppress;
        if (_tagger == tagger && _lastApplied == desired && visibleNow == desired)
            return;
        _applying = true;
        try
        {
            tagger.ShowCosmeticParticles(desired);
            _tagger = tagger;
            _lastApplied = desired;
        }
        finally
        {
            _applying = false;
        }
    }

    internal void Restore()
    {
        if (_known)
            Apply(false);
    }
}
