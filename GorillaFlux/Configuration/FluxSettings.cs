using BepInEx.Configuration;
using UnityThreadPriority = UnityEngine.ThreadPriority;

namespace GorillaFlux;

internal sealed class FluxSettings
{
    internal ConfigEntry<float> IncrementalGcBudgetMs { get; }
    internal ConfigEntry<bool> AdaptiveVisualQuality { get; }
    internal ConfigEntry<HardwareProfile> HardwareProfile { get; }
    internal ConfigEntry<float> LowHardwareRenderScale { get; }
    internal ConfigEntry<float> MinimumRenderScale { get; }
    internal ConfigEntry<float> LowHardwareShadowDistance { get; }
    internal ConfigEntry<int> LowHardwareAdditionalLights { get; }
    internal ConfigEntry<int> LowHardwareTextureMipmapLimit { get; }
    internal ConfigEntry<bool> DisableCosmeticParticlesOnLowHardware { get; }
    internal ConfigEntry<bool> ReduceDesktopViewOnLowHardware { get; }
    internal ConfigEntry<bool> DisableRealtimeReflectionProbesOnLowHardware { get; }
    internal ConfigEntry<bool> LogCameraCensus { get; }
    internal ConfigEntry<bool> ReduceLoadingBudgetOnLowHardware { get; }
    internal ConfigEntry<bool> LogNetworkJoinDurations { get; }
    internal ConfigEntry<bool> DetailedNetworkJoinTiming { get; }
    internal ConfigEntry<bool> DetailedStartupTiming { get; }
    internal ConfigEntry<int> AddressableScenePriority { get; }
    internal ConfigEntry<UnityThreadPriority> AsyncLoadingThreadPriority { get; }
    internal ConfigEntry<UnityThreadPriority> MapLoadingThreadPriority { get; }
    internal ConfigEntry<int> SceneLoadPriority { get; }
    internal ConfigEntry<bool> PrefetchPropHuntFallback { get; }
    internal ConfigEntry<bool> CacheCosmeticLookups { get; }
    internal ConfigEntry<bool> RepairTeleportStationReferences { get; }
    internal ConfigEntry<bool> GuardLckPrewarmCamera { get; }
    internal ConfigEntry<float> MinimumVisualQualityScale { get; }

    internal FluxSettings(ConfigFile config)
    {
        IncrementalGcBudgetMs = config.Bind("Performance", "IncrementalGcBudgetMs", 3f, "Incremental-GC time slice in milliseconds when the game has incremental GC enabled. Zero keeps the game's current setting.");
        AdaptiveVisualQuality = config.Bind("Performance", "AdaptiveVisualQuality", true, "Adjust render resolution and detail using valid GPU timing or a bounded frame-time trial. Loading and paused frames are excluded.");
        HardwareProfile = config.Bind("Rendering", "HardwareProfile", GorillaFlux.HardwareProfile.Automatic, "Automatic selects reduced rendering for known older GPUs, integrated graphics, or reported VRAM of 3GB or less. Standard preserves the baseline; Low and Minimum force reduced quality.");
        LowHardwareRenderScale = config.Bind("Rendering", "LowHardwareRenderScale", 0.7f, "Maximum URP render scale for Low hardware. Minimum caps this at 0.60. 0.70 uses about 49 percent of the pixels at scale 1.0.");
        MinimumRenderScale = config.Bind("Rendering", "MinimumRenderScale", 0.5f, "Lowest adaptive render scale for Low and Minimum hardware. Standard never drops below 0.70. Lower scales trade image clarity for pixel throughput.");
        LowHardwareShadowDistance = config.Bind("Rendering", "LowHardwareShadowDistance", 0f, "Maximum real-time shadow distance in metres for Low and Minimum hardware. Zero disables real-time shadows; baked lighting is preserved.");
        LowHardwareAdditionalLights = config.Bind("Rendering", "LowHardwareAdditionalLights", 2, "Cap for URP additional lights per object on Low and Minimum hardware. Existing lower limits are preserved.");
        LowHardwareTextureMipmapLimit = config.Bind("Rendering", "LowHardwareTextureMipmapLimit", 1, "Global mipmapped-texture limit for Low and Minimum hardware. One uses half dimensions for affected textures. Does not change render textures or non-mipmapped textures.");
        DisableCosmeticParticlesOnLowHardware = config.Bind("Rendering", "DisableCosmeticParticlesOnLowHardware", true, "Use the game's cosmetic-particle camera mask to reduce particle overdraw on Low and Minimum hardware.");
        ReduceDesktopViewOnLowHardware = config.Bind("Rendering", "ReduceDesktopViewOnLowHardware", true, "While a headset is running on Low and Minimum hardware, render the desktop-window shoulder camera without MSAA, HDR, shadows, or post-processing. The headset view is not affected.");
        DisableRealtimeReflectionProbesOnLowHardware = config.Bind("Rendering", "DisableRealtimeReflectionProbesOnLowHardware", true, "Stop realtime reflection probe updates on Low and Minimum hardware. Baked reflection probes are preserved.");
        LogCameraCensus = config.Bind("Diagnostics", "LogCameraCensus", true, "Log active cameras and URP asset features when the camera set changes, to show where extra scene renders come from.");
        ReduceLoadingBudgetOnLowHardware = config.Bind("Loading", "ReduceLoadingBudgetOnLowHardware", true, "Cap map loading thread priority at BelowNormal on Low and Minimum hardware to reduce asset-integration frame spikes.");
        LogNetworkJoinDurations = config.Bind("Diagnostics", "LogNetworkJoinDurations", true, "Logs elapsed client time for Fusion or Photon room join tasks without changing network behavior.");
        DetailedNetworkJoinTiming = config.Bind("Diagnostics", "DetailedNetworkJoinTiming", false, "Times each room join substage. Adds more Harmony patches during startup and should be used only when investigating join delays.");
        DetailedStartupTiming = config.Bind("Diagnostics", "DetailedStartupTiming", false, "Times additional K-ID, mod.io, and frame-work methods during startup diagnostics.");
        AddressableScenePriority = config.Bind("Loading", "AddressableScenePriority", 100, "Minimum queue priority for Addressables scene loads. Existing higher game priorities are preserved.");
        AsyncLoadingThreadPriority = config.Bind("Loading", "AsyncLoadingThreadPriority", UnityThreadPriority.BelowNormal, "Priority during tracked async loads. High may finish loading screens sooner but can increase frame times.");
        MapLoadingThreadPriority = config.Bind("Loading", "MapLoadingThreadPriority", UnityThreadPriority.Normal, "Unity loading thread priority while a map scene is loading. Normal allows more scene integration per frame than BelowNormal.");
        SceneLoadPriority = config.Bind("Loading", "SceneLoadPriority", 100, "Minimum queue priority for Unity scene loads. Existing higher game priorities are preserved.");
        PrefetchPropHuntFallback = config.Bind("Loading", "PrefetchPropHuntFallback", true, "Load the Prop Hunt fallback prefab while title data is in flight. Original game instantiation remains unchanged.");
        CacheCosmeticLookups = config.Bind("Loading", "CacheCosmeticLookups", true, "Reuse successful cosmetic catalog lookups while the same catalog array is loaded.");
        RepairTeleportStationReferences = config.Bind("Game Fixes", "RepairTeleportStationReferences", true, "Retry unresolved teleport-station scene references when a teleport is attempted and guard online first-person teleports with missing references.");
        GuardLckPrewarmCamera = config.Bind("Game Fixes", "GuardLckPrewarmCamera", true, "Avoid unsupported stereoTargetEye calls by the LCK prewarm camera when a Scriptable Render Pipeline is configured.");
        MinimumVisualQualityScale = config.Bind("Performance", "MinimumVisualQualityScale", 0.55f, "Lowest adaptive LOD and shadow-distance scale relative to the values present at startup.");
    }
}
