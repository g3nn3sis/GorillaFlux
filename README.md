# GorillaFlux

GorillaFlux is a BepInEx 5 plugin for the installed Gorilla Tag Unity Mono build. It controls local rendering quality, load scheduling, cosmetic lookups, a mod.io startup disk probe, and narrow game lifecycle repairs. It does not change authentication, matchmaking results, room state, network messages, or locomotion physics.

## Layout

- `GorillaFlux/Core`: plugin lifetime and explicit Harmony patch registration.
- `GorillaFlux/Configuration`: BepInEx settings.
- `GorillaFlux/Loading`: scene load scheduling, cosmetic lookup cache, and Prop Hunt fallback prefetch.
- `GorillaFlux/Networking`: room join stage timings.
- `GorillaFlux/Performance`: frame reports, XR telemetry, adaptive visual quality, desktop view quality, and incremental GC budget.
- `GorillaFlux/Diagnostics`: startup trace, camera census, and optional detailed timing hooks.
- `GorillaFlux/Gameplay`: narrow repairs for confirmed game lifecycle faults.
- `GorillaFlux/Storage`: guarded mod.io free-space lookup patch.
- `Checks`: isolated checks for hardware selection, resolution control, and reversible setting ownership.

## Version 0.7.0: desktop view and Low-profile additions

Built and checked against Gorilla Tag 1.1.148 (build 23404, build date 2026-10-16) on the same Unity 6000.2.9f1 runtime. The installed-assembly check now covers 26 API/IL shapes.

On PC, `GorillaTagger.Awake` activates `thirdPersonCamera` on every non-Android platform. This Cinemachine "shoulder camera" renders the scene a second time, every frame, to the desktop window, in addition to the headset view. On Low and Minimum hardware, while a headset is running, GorillaFlux now renders that desktop view without MSAA, HDR, shadows, post-processing, or post-process anti-aliasing. Its culling mask, field of view, and transform stay untouched, because Prop Hunt, private UI rooms, and LCK monitor output take over those properties. Without a running headset the shoulder camera can be the only view, so it is left unchanged. The headset image is not affected. Disable this with `Rendering.ReduceDesktopViewOnLowHardware=false`, for example when streaming the desktop window.

Low and Minimum also turn off realtime reflection probe updates (`Rendering.DisableRealtimeReflectionProbesOnLowHardware`). Virtual Stump custom maps are allowed to include reflection probes, and each realtime probe re-renders a cubemap. Baked probes keep working. Minimum additionally caps skinning at two bones per vertex when the game uses four or more.

A camera census (`Diagnostics.LogCameraCensus`, on by default) logs every active camera with its target, eye, culling mask, MSAA/HDR, and URP shadow/post/stack settings. It also logs the URP asset's HDR, depth/opaque texture, SRP batcher, and lighting modes, plus the count of realtime reflection probes. It reports only when the number of cameras changes, at most 20 times per session, and skips loading. This shows which extra scene renders exist in each map, so the next pass can target them with evidence.

Movement-related timing was inspected and deliberately left alone. On PC, `GorillaTagger.LateUpdate` sets `Time.fixedDeltaTime`, `GTPlayer.slideControl`, and the velocity history size from the headset refresh rate. The game's own 72Hz performance mode (`SetForcedRefreshRate`) is Android-only. Changing refresh or physics rate would change movement, so GorillaFlux does not.

Build and checks pass. Runtime frame time, and the desktop camera's real share of GPU time, have not been measured with a headset.

## Version 0.6.0: automatic low-hardware rendering

No SteamVR, Link, or headset settings need to be changed to activate the profile. `Rendering.HardwareProfile` defaults to `Automatic`. GTX 1050 and 1050 Ti select `Low`; selected older GPUs and Intel HD/UHD graphics select `Minimum`. An unknown GPU with a reported VRAM capacity of 3GB or less selects `Low`. Other devices start with `Standard`.

| Setting | Standard | Low, including GTX 1050 | Minimum |
| --- | --- | --- | --- |
| Initial URP resolution | Existing value | Cap at 0.70 | Cap at 0.60 |
| Adaptive resolution floor | 70% of baseline | 0.50 | 0.50 |
| MSAA | Existing value | Cap at 2x | Cap at 1x |
| Real-time shadows | Existing value; adaptive distance | Off by default | Off by default |
| LOD bias | Existing value; adaptive detail | 60% of baseline | 45% of baseline |
| Additional lights per object | Existing value | Cap at 2 | Cap at 2 |
| Mipmapped texture size | Existing value | Half dimensions where supported | Half dimensions where supported |
| Anisotropic filtering | Existing value | Disabled | Disabled |
| Cosmetic particles | Game preference | Hidden using the native camera mask | Hidden using the native camera mask |
| Map asset integration | Configured priority | Capped at BelowNormal | Capped at BelowNormal |

At a baseline scale of 1.0, a scale of 0.70 renders approximately 49% of the pixels; 0.50 renders approximately 25%. These are pixel-count ratios, not measured FPS gains. Lower resolution and texture sizes soften the image; reduced lighting and LOD change appearance. Collision geometry, simulation timing, player rigs, depth/opaque textures, and essential rendering features are preserved.

The installed Unity 6 URP pipeline forwards its camera render scale to `XRSystem.SetRenderScale`, which sets XR render-target scale. This makes the profile affect the headset render targets as well as URP camera rendering. Resolution changes are spaced at least five seconds apart because resizing targets can allocate textures. Adjustment pauses during tracked loading, application pause, and the first ten seconds of startup.

Valid XR GPU timing is preferred. Unity `FrameTimingManager` provides a second GPU timing source when enabled by the game build. Stale or invalid timing is discarded. If neither source is available, sustained slow wall-frame intervals permit at most two trial reductions. The controller keeps a trial only when frame time improves, otherwise restores its original scale and stops further wall-time trials until the context is reset by loading or pause. When XR does not report refresh rate, the budget is explicitly logged as an estimated 90Hz budget.

Changes are applied to loaded settings in memory. Setting restoration preserves an external change that replaced the mod's last value. Active URP assets are rechecked once a second to handle game quality or scene changes. Logs report the selected profile, URP scale, GPU timing source, available CPU timing, frame intervals, and XR render-target dimensions.

Build and controller/ownership checks passed. Runtime image quality, compatibility with the friend's headset provider, and GTX 1050 frame rate remain unmeasured. The current local log is not a benchmark of the friend's computer. A GTX 1050 result requires the actual PC, headset, CPU, and runtime; software settings cannot establish that result by themselves.

Unity documents the costs targeted by these settings in [URP performance configuration](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/configure-for-better-performance.html).

## Version 0.5.1

An earlier game log reported an unresolved teleport-station friend collider. The installed `TeleportStation.Start` resolves scene references once, while later teleport methods reuse the stored fields. GorillaFlux now retries those exact game references when a teleport is attempted. If an online first-person teleport still lacks a required reference, it does not start the game's teleport sequence, which otherwise reaches friend-collider accesses after disabling movement. This is a targeted guard for a missing scene reference; normal movement and room logic are unchanged.

The same log reported use of `Camera.stereoTargetEye` under a Scriptable Render Pipeline. The installed `LckWallCameraSpawner.CreatePrewarmCamera` makes that call. GorillaFlux skips it when a Scriptable Render Pipeline is configured and preserves it for the built-in renderer.

Both fixes can be disabled independently under `Game Fixes` in the BepInEx config file.

## Version 0.5.0

Startup patching now installs only the two top-level room join timers by default. Individual join-stage timers require `Diagnostics.DetailedNetworkJoinTiming=true`, and K-ID constructor/task timers require `Diagnostics.DetailedStartupTiming=true`. The last no-headset local log spent 265.9 ms applying 13 join timer patches and 78.5 ms applying two K-ID timer patches; the new startup cost needs a fresh run to measure.

Async load tracking uses dense active lists, so each frame checks the loads that are actually pending instead of 256 fixed slots. Frame reporting uses a half-millisecond histogram for approximate p95 latency and no longer sorts thousands of samples on the game thread every 30 seconds. Adaptive visual quality captures current game settings when it first lowers quality, allowing for settings changed after plugin startup.

Installed game code was inspected for the requested gameplay paths. `GorillaComputer.PressButton` already calls `UpdateScreen` immediately. `ZoneManagement.SetZones` already changes the camera far clip plane and asynchronously loads or unloads map scenes. Photon and Fusion player list updates pool player objects, and core locomotion update methods showed no obvious recurring heap allocations. GorillaFlux leaves movement, friend state, room authority, and anti-cheat handling to the game.

## Earlier loading changes

Unity scene loads and Addressables scene loads now get a separate map loading thread setting. Scene operations keep any higher priority requested by the game. The default map loading thread priority is `Normal`; general asset loads retain `BelowNormal`. Successful cosmetic catalog lookups are cached only while the same catalog array remains loaded. Room join logs identify the local client stage that completed. The existing Prop Hunt fallback prefetch remains in place.

Unity documents that `Normal` allows up to 10 ms of main thread asset integration in a frame, compared with 4 ms for `BelowNormal`. Map loads may therefore finish sooner at the cost of higher frame times while loading. `MapLoadingThreadPriority` can be set to `BelowNormal` if that tradeoff is undesirable.

The user reported about two seconds of white window immediately after the game window opens. The latest log starts GorillaFlux at process +1.96 seconds, after much of that interval. It also shows a 5.96 second main frame gap and a later 2.06 second gap with no headset detected and failed Steamworks initialization. Those observations cannot establish a normal VR launch or online join time.

## Build and install

Run `dotnet build GorillaFlux.slnx -c Release -p:CI=TRUE` to build without copying to the game. A regular Release build copies the DLL to `BepInEx/plugins/GorillaFlux/GorillaFlux.dll`. Settings are in `BepInEx/config/com.gorillaflux.performance.cfg`. Remove the plugin DLL to disable it.

Run `dotnet run --project Checks/GorillaFlux.Checks.csproj -c Release` for the independent policy/controller/ownership checks. They execute no game or Unity native calls and do not measure VR performance.

Run `./Checks/Check-InstalledApi.ps1` in PowerShell 7 to check current installed method signatures and the URP-to-XR scaling path without executing game methods.

The mod uses no extracted game assets and should be built against the assemblies from the user's installed game. Build success does not establish startup or VR performance; compare fresh BepInEx and Player logs during a normal Steam launch.
