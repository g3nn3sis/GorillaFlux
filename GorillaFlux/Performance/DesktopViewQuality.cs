using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux;

// The PC build keeps GorillaTagger.thirdPersonCamera active, so the desktop window gets a second full scene render
// every frame. Only rendering features are reduced; culling mask, FOV and transform stay with the game, Prop Hunt,
// PrivateUIRoom and the LCK monitor output, which all take over those properties.
internal sealed class DesktopViewQuality : IDisposable
{
    private Camera? _camera;
    private UniversalAdditionalCameraData? _cameraData;
    private OwnedSetting<bool>? _msaa;
    private OwnedSetting<bool>? _hdr;
    private OwnedSetting<bool>? _shadows;
    private OwnedSetting<bool>? _postProcessing;
    private OwnedSetting<AntialiasingMode>? _antialiasing;

    internal string Description => _camera == null ? "not found" : _msaa == null ? $"{_camera.name} unchanged" : $"{_camera.name} reduced";

    internal void Apply(bool reduce)
    {
        var camera = FindCamera();
        if (!ReferenceEquals(camera, _camera))
        {
            Restore();
            _camera = camera;
            _cameraData = camera == null ? null : camera.GetUniversalAdditionalCameraData();
        }
        if (_camera == null || !reduce)
        {
            Restore();
            return;
        }
        if (_msaa == null)
            Capture(_camera, _cameraData);
        _msaa!.Set(false);
        _hdr!.Set(false);
        if (_cameraData == null)
            return;
        _shadows!.Set(false);
        _postProcessing!.Set(false);
        _antialiasing!.Set(AntialiasingMode.None);
    }

    private void Capture(Camera camera, UniversalAdditionalCameraData? data)
    {
        _msaa = new OwnedSetting<bool>(() => camera.allowMSAA, value => camera.allowMSAA = value);
        _hdr = new OwnedSetting<bool>(() => camera.allowHDR, value => camera.allowHDR = value);
        if (data == null)
            return;
        _shadows = new OwnedSetting<bool>(() => data.renderShadows, value => data.renderShadows = value);
        _postProcessing = new OwnedSetting<bool>(() => data.renderPostProcessing, value => data.renderPostProcessing = value);
        _antialiasing = new OwnedSetting<AntialiasingMode>(() => data.antialiasing, value => data.antialiasing = value);
    }

    private static Camera? FindCamera()
    {
        if (!GorillaTagger.hasInstance)
            return null;
        var root = GorillaTagger.Instance.thirdPersonCamera;
        if (root == null)
            return null;
        var camera = root.GetComponentInChildren<Camera>(true);
        // A camera with a target texture is not the desktop view, and changing it would affect another feature.
        return camera == null || camera.targetTexture != null || camera.stereoTargetEye != StereoTargetEyeMask.None ? null : camera;
    }

    private void Restore()
    {
        if (_camera != null && _msaa != null)
        {
            _msaa.Restore();
            _hdr!.Restore();
            if (_cameraData != null)
            {
                _shadows!.Restore();
                _postProcessing!.Restore();
                _antialiasing!.Restore();
            }
        }
        _msaa = null;
        _hdr = null;
        _shadows = null;
        _postProcessing = null;
        _antialiasing = null;
    }

    public void Dispose()
    {
        Restore();
        _camera = null;
        _cameraData = null;
    }
}
