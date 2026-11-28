# GorillaFlux

A BepInEx 5 plugin for the PC (Steam, Unity 6 Mono) build of Gorilla Tag that makes the game cheaper to run on
weak hardware and easier to diagnose. It is purely client-side: it does not change movement, physics timing,
room state, network messages, matchmaking, authentication or anti-cheat handling.

Built and checked against Gorilla Tag 1.1.152 (build 23404, 2026-11-26), Unity 6000.2.9f1, BepInEx 5.4.23.

## Features

Settings live in `BepInEx/config/com.gorillaflux.performance.cfg`. Most features can be turned off there; the
names below are `Section.Key`.

| Feature | What it does | Toggle |
| --- | --- | --- |
| Rendering | Picks a hardware profile and lowers URP/quality settings for weak GPUs; adapts render scale to frame timing. See below. | `Performance.AdaptiveVisualQuality` (adaptive part), `Rendering.HardwareProfile` |
| Load scheduling | Raises scene-load queue priority and sets Unity's loading thread priority while loads are pending. | — |
| Cosmetic lookup cache | Caches successful `AllCosmeticsArraySO.SearchForCosmeticSO` results while the catalog array is unchanged. | `Loading.CacheCosmeticLookups` |
| Monke Blocks texture array | Builds the Monke Blocks piece texture array once and reuses it for the second table. By default the game's compressed textures are copied on the GPU (16 ms instead of about 1.2 s, about 67 MB less VRAM; full-size texels identical, smaller mips come from the game's own mips); otherwise a CPU build with identical pixels to the game's. | `Loading.ShareMonkeBlocksTextureArray`, `Loading.CopyMonkeBlocksTexturesOnGpu` |
| Desktop only | Off by default. Skips the OpenVR start so the game opens in desktop mode, for spectating or casting without a headset. With SteamVR open and a wireless headset not connected, that start blocks launch for about 12 s. | `Startup.DesktopOnly` |
| Prop Hunt prefetch | Starts loading the Prop Hunt fallback prop while title data is still in flight. | `Loading.PrefetchPropHuntFallback` |
| Incremental GC budget | Sets the incremental GC time slice (default 3 ms) when the build uses incremental GC. | `Performance.IncrementalGcBudgetMs` (0 = off) |
| mod.io free-space probe | Answers mod.io's startup disk check with a direct Windows query. | `Storage.DirectModioFreeSpaceProbe` |
| Teleport station fix | Retries unresolved teleport-station scene references and declines an online first-person teleport that would hit a missing one. | `Game Fixes.RepairTeleportStationReferences` |
| Frame monitor, XR telemetry | Logs a performance summary every 30 s: frame intervals, p95, GPU/CPU time, XR render target. | always on |
| Startup trace | For 90 s after launch, logs startup markers, frame gaps and main-thread stalls. | always on |
| Network join timing | Logs how long room-join tasks take. | `Diagnostics.LogNetworkJoinDurations`, `Diagnostics.DetailedNetworkJoinTiming` |
| Detailed startup timing | Times K-ID, mod.io and startup-stage methods. Adds startup cost. | `Diagnostics.DetailedStartupTiming` (off) |
| Camera census | Logs every active camera and URP feature when the camera count changes (max 20 reports). | `Diagnostics.LogCameraCensus` |

### Rendering profiles

`Rendering.HardwareProfile` defaults to `Automatic`. GTX 1050/1050 Ti and similar select `Low`; selected older
GPUs and Intel HD/UHD graphics select `Minimum`; an unknown GPU reporting 3 GB VRAM or less selects `Low`.
Everything else is `Standard`. No SteamVR or headset settings need changing.

Because a name list cannot cover every GPU, `Rendering.AutomaticProfileStepDown` (default on) measures instead:
while a headset is running with a known refresh rate, if resolution control has no room left and more than half
of the frames over ten seconds miss the refresh budget, the profile steps down one level (Standard to Low, Low
to Minimum, at least 20 s apart). It never steps back up during a session, and it does nothing when
`Rendering.HardwareProfile` is set explicitly.

| Setting | Standard | Low | Minimum |
| --- | --- | --- | --- |
| URP render scale cap | Existing value | 0.70 | 0.60 |
| Adaptive resolution floor | 70% of baseline | 0.50 | 0.50 |
| MSAA | Existing value | Cap 2x | Cap 1x |
| Real-time shadows | Existing; adaptive distance | Off by default | Off by default |
| LOD bias | Existing; adaptive detail | 60% of baseline | 45% of baseline |
| Additional lights per object | Existing value | Cap 2 | Cap 2 |
| Mipmapped textures | Existing value | Half size | Half size |
| Anisotropic filtering | Existing value | Off | Off |
| Realtime reflection probe updates | Existing value | Off | Off |
| Skin weights | Existing value | Existing value | Cap 2 bones |
| Cosmetic particles | Game preference | Hidden | Hidden |
| Desktop shoulder camera (headset running) | Existing value | No MSAA/HDR/shadows/post | No MSAA/HDR/shadows/post |
| Map loading thread priority | Configured | Capped at BelowNormal | Capped at BelowNormal |

The installed URP forwards camera render scale to `XRSystem.SetRenderScale`, so the cap also scales the
headset render targets. Resolution changes are at least five seconds apart and pause during loading, app
pause and the first ten seconds. With valid GPU timing the controller steps down under sustained pressure;
without it, it makes at most two trial reductions and keeps them only if frame time improves. Every change is
restored on shutdown, and a value the game changes after GorillaFlux is never overwritten.

At scale 0.70 about 49% of the pixels are rendered; these are pixel ratios, not measured FPS gains.

## Build and install

```
dotnet build GorillaFlux.slnx -c Release -p:CI=TRUE
dotnet run --project tests/GorillaFlux.Checks -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tests/GorillaFlux.Checks/Check-InstalledApi.ps1
```

The first command builds without touching the game. Dropping `-p:CI=TRUE` also copies the DLL to
`BepInEx/plugins/GorillaFlux/GorillaFlux.dll` (game path in `src/GorillaFlux/Directory.Build.props`). The checks
cover pure controller/profile/ownership logic and the installed game's API shape; they execute no game code.
Remove the plugin DLL to uninstall.

### Faster launch without SteamVR pre-initialisation (optional)

The game's `Gorilla Tag_Data/boot.config` contains `xrsdk-pre-init-library=XRSDKOpenVR`, which makes Unity call
SteamVR's `VR_Init` before it creates the graphics device. On a PC whose SteamVR headset is not connected, that
call blocked for 5.8–6.4 s per launch. BepInEx's Doorstop can point Unity at a copy of `boot.config` without
that line, leaving the game's file untouched:

1. Copy `Gorilla Tag_Data/boot.config` to `BepInEx/config/boot.no-xr-preinit.config` and delete the
   `xrsdk-pre-init-library=` line from the copy.
2. In `doorstop_config.ini`, set `boot_config_override = BepInEx\config\boot.no-xr-preinit.config`.

The XR loader still starts SteamVR during startup. Pre-initialisation is how Unity picks the GPU the headset is
attached to, so on a PC with more than one GPU (for example a laptop) leave it in place. To undo, clear
`boot_config_override`. Re-copy after a game update, since `boot.config` changes with each build.

Packaged builds are in `Releases/`. Engineering history, evidence and open questions are in `MODLOG.md`.
Contributors and coding agents: read `AGENTS.md` first.

## Not verified

Runtime frame rate on target hardware (for example a GTX 1050 with a headset) has not been measured. Build
success and the checks do not establish startup or VR performance; compare fresh BepInEx and Player logs from a
normal Steam launch.
