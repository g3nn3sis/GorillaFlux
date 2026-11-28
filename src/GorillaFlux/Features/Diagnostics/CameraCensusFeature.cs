using System.Text;
using BepInEx.Configuration;
using GorillaFlux.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GorillaFlux.Features.Diagnostics;

internal sealed class CameraCensusFeature : Feature
{
    private const int MaxReports = 20;
    private const float FirstCheckAt = 15f;
    private readonly ConfigEntry<bool> _enabled;
    private readonly StringBuilder _text = new(1024);
    private Camera[] _cameras = new Camera[16];
    private float _nextCheckAt = FirstCheckAt;
    private int _lastCount = -1;
    private int _reports;

    internal CameraCensusFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Diagnostics", "LogCameraCensus", true, "Log active cameras and URP asset features when the camera set changes, to show where extra scene renders come from.");
    }

    internal override string Name => "Camera census";
    internal override bool IsEnabled => _enabled.Value;

    internal override void OnUpdate()
    {
        var now = Time.realtimeSinceStartup;
        if (_reports >= MaxReports || State.Loading || now < _nextCheckAt)
            return;
        _nextCheckAt = now + 1f;
        var count = Camera.allCamerasCount;
        if (count == _lastCount)
            return;
        _lastCount = count;
        _reports++;
        Report(count);
    }

    private void Report(int count)
    {
        if (_cameras.Length < count)
            _cameras = new Camera[count * 2];
        count = Camera.GetAllCameras(_cameras);
        _text.Clear();
        _text.Append("Camera census: ").Append(count).Append(" active camera(s)");
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            _text.Append($"; URP {asset.name}: HDR {asset.supportsHDR}, depth texture {asset.supportsCameraDepthTexture}, opaque texture {asset.supportsCameraOpaqueTexture}, SRP batcher {asset.useSRPBatcher}, additional lights {asset.additionalLightsRenderingMode}, soft shadows {asset.supportsSoftShadows}, upscaling {asset.upscalingFilter}");
        _text.Append($"; realtime reflection probes {CountRealtimeProbes()} (updates {(QualitySettings.realtimeReflectionProbes ? "on" : "off")}).");
        for (var i = 0; i < count; i++)
        {
            var camera = _cameras[i];
            _cameras[i] = null!;
            if (camera != null)
                AppendCamera(camera);
        }
        Log.LogInfo(_text.ToString());
    }

    private void AppendCamera(Camera camera)
    {
        var target = camera.targetTexture;
        _text.Append("\n  ").Append(camera.name).Append(" (").Append(camera.transform.root.name).Append("): ")
            .Append(target == null ? "screen" : $"texture {target.width}x{target.height} x{target.antiAliasing}")
            .Append($", eye {camera.stereoTargetEye}, depth {camera.depth}, mask 0x{camera.cullingMask:X8}, far {camera.farClipPlane:F0}m, MSAA {camera.allowMSAA}, HDR {camera.allowHDR}");
        var data = camera.GetUniversalAdditionalCameraData();
        if (data != null)
            _text.Append($", {data.renderType}, shadows {data.renderShadows}, post {data.renderPostProcessing}, AA {data.antialiasing}, depth {data.requiresDepthOption}, color {data.requiresColorOption}, stack {data.cameraStack?.Count ?? 0}");
    }

    private static int CountRealtimeProbes()
    {
        var count = 0;
        foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            if (probe.isActiveAndEnabled && probe.mode == ReflectionProbeMode.Realtime)
                count++;
        return count;
    }
}
