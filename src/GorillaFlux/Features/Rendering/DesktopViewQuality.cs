using GorillaFlux.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux.Features.Rendering;

internal sealed class DesktopViewQuality
{
    private Camera? _camera;
    private Owned? _owned;

    internal string Description => _camera == null ? "not found" : _owned == null ? $"{_camera.name} unchanged" : $"{_camera.name} reduced";

    internal void Apply(bool reduce)
    {
        var camera = FindCamera();
        if (!ReferenceEquals(camera, _camera))
        {
            Restore();
            _camera = camera;
        }
        if (_camera == null || !reduce)
        {
            Restore();
            return;
        }
        _owned ??= new Owned(_camera, _camera.GetUniversalAdditionalCameraData());
        _owned.Reduce();
    }

    internal void Restore()
    {
        var cameraStillExists = _camera != null;
        if (cameraStillExists)
            _owned?.Restore();
        _owned = null;
    }

    private static Camera? FindCamera()
    {
        if (!GorillaTagger.hasInstance)
            return null;
        var root = GorillaTagger.Instance.thirdPersonCamera;
        if (root == null)
            return null;
        var camera = root.GetComponentInChildren<Camera>(true);
        return IsDesktopWindowView(camera) ? camera : null;
    }

    private static bool IsDesktopWindowView(Camera? camera) =>
        camera != null && camera.targetTexture == null && camera.stereoTargetEye == StereoTargetEyeMask.None;

    private sealed class Owned
    {
        private readonly OwnedSetting<bool> _msaa;
        private readonly OwnedSetting<bool> _hdr;
        private readonly OwnedSetting<bool>? _shadows;
        private readonly OwnedSetting<bool>? _postProcessing;
        private readonly OwnedSetting<AntialiasingMode>? _antialiasing;

        internal Owned(Camera camera, UniversalAdditionalCameraData? data)
        {
            _msaa = new(() => camera.allowMSAA, value => camera.allowMSAA = value);
            _hdr = new(() => camera.allowHDR, value => camera.allowHDR = value);
            if (data == null)
                return;
            _shadows = new(() => data.renderShadows, value => data.renderShadows = value);
            _postProcessing = new(() => data.renderPostProcessing, value => data.renderPostProcessing = value);
            _antialiasing = new(() => data.antialiasing, value => data.antialiasing = value);
        }

        internal void Reduce()
        {
            _msaa.Set(false);
            _hdr.Set(false);
            _shadows?.Set(false);
            _postProcessing?.Set(false);
            _antialiasing?.Set(AntialiasingMode.None);
        }

        internal void Restore()
        {
            _msaa.Restore();
            _hdr.Restore();
            _shadows?.Restore();
            _postProcessing?.Restore();
            _antialiasing?.Restore();
        }
    }
}
