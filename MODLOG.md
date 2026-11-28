# GorillaFlux mod log

## 2026-11-28: BepInEx loader cost measured; staying on BepInEx

Measured by swapping Doorstop's `target_assembly` for a scratchpad stub whose entry point does nothing, against
BepInEx with an empty plugins folder and BepInEx with all mods (GorillaFlux, Zetori, UnityExplorer). Two launches
each, timed from process start by an external Player.log watcher; the game folder was restored afterwards. SteamVR
was open with the headset disconnected, so every run includes the same ~11.7 s XR block.

| Player.log marker (ms from process start) | Stub | BepInEx, no plugins | All mods |
| --- | --- | --- | --- |
| `Initialize engine version` | 83–110 | ~985 | ~1002 |
| First `GTAppState:` line | 1346–1364 | 2174–2200 | 4021–4094 |
| `PlayerZoneChange` (just before first frame) | 17384–17407 | 17985–18006 | 20229–20435 |

- BepInEx's preloader delays engine start by about 0.9 s; by the first frame it costs 0.6–0.85 s. The other mods
  add about 2.3 s on top. `BepInEx.cfg` is already lean (console off), so there is no configuration win.
- Decision (user): keep BepInEx. A standalone Doorstop entry for GorillaFlux would recover at most about 0.5 s and
  only if Zetori and UnityExplorer were dropped, and it would need its own config and logging.

## 2026-11-28: init-method profile, GPU Monke Blocks array, desktop-only start

Measured with a throwaway profiler probe (scratchpad only, removed after use) that timed all 1,783 declared
`Awake`/`Start`/`OnEnable`/`Initialize`/`Init`/`InitIfNeeded`/`Setup` methods of Assembly-CSharp MonoBehaviours.
Together they account for about 1.5 s; the rest of the ~7 s before the first frame is native Unity work. Largest:
`BuilderTable.InitIfNeeded` 564 ms (Monke Blocks), `CrittersActor.OnEnable` 182 ms (one 158 ms call),
`VRRigCache.Awake` 122 ms, `CosmeticsController.Awake` 93 ms, `SteamManager.Awake` 77 ms (native Steam init),
`GtLckServiceInitializer.Awake` 50 ms. Critters, rig cache and network/Steam initialisation are game-state or
network systems and were left alone.

- Monke Blocks: the 255 piece textures are all `RGBA_BC7_SRGB` 256x256 with full mip chains. New
  `Loading.CopyMonkeBlocksTexturesOnGpu` (default true) copies them with `Graphics.CopyTexture` into a BC7
  `Texture2DArray`: measured 16–18 ms instead of 445 ms (CPU path) or 588 ms (game), frame 0 to frame 1 now
  0.70 s (was 1.87 s originally). VRAM for the array drops from about 89 MB (RGBA32) to about 22 MB, by
  arithmetic, not measured. Unverified: visual comparison in a headset; lower mips now come from the game's
  compressed mips instead of a runtime box filter.
- SteamVR: with SteamVR open (`vrmonitor` running) and the wireless headset disconnected, the XR loader's
  `VR_Init` blocked the main thread for 11.8 s and failed with 215, in two runs; with SteamVR closed it had failed
  within 0.1 s. `VR_IsHmdPresent` returned true in 29 ms in that state, so an automatic skip cannot work. New
  opt-in `Startup.DesktopOnly` skips `OpenVRLoader.Initialize`: first frame 8.86 s instead of 20.46 s in the same
  state. Left off on this PC so VR keeps working.
- ReShade was removed from the game folder by the user during this session; measurements before and after are
  not strictly comparable.

## 2026-11-28: startup timeline, mod costs, Monke Blocks texture array

Measured with a throwaway BepInEx probe (scratchpad only, removed after each run) that timestamps every Unity log
line, scene event and early frame from process start. Same PC and setup as the entry below, XR pre-init override
active.

| Phase (all mods loaded) | Time |
| --- | --- |
| Process start to GorillaFlux load | 2.4–2.5 s |
| Plugins loaded after GorillaFlux (UnityExplorer) | ~1.7 s |
| First scene asset load (`activeSceneChanged` to first scene Awake log) | ~2.0–2.1 s |
| Scene Awake (LCK, network systems, Mothership, localisation) | ~1.5 s |
| Start and first frame | ~1.15 s |
| Frame 0 to frame 1 stall | ~1.9 s, of which 1.17 s was Monke Blocks |

- Mod costs, measured by temporarily moving the folders out (restored after): first frame at 9.42 s with all
  mods, 7.71 s without UnityExplorer, 7.19 s without UnityExplorer and Zetori. Frame 2: 11.63 / 9.93 / 9.02 s.
  BepInEx itself plus GorillaFlux sit inside the 0.9 s between ReShade's first D3D11 device and GorillaFlux's load.
  Moving GorillaFlux off BepInEx would not remove BepInEx, which the other mods need.
- Raising `asyncUploadTimeSlice` to 33 ms, `asyncUploadBufferSize` to 256 MB and loading priority to High before
  the first scene changed first frame by 0.2 s (9.19 vs 9.39 s, one run each): within noise, not adopted. Defaults
  observed: BelowNormal, 2 ms, 16 MB, persistent buffer.
- `BuilderTable.InitIfNeeded` calls `BuilderRenderer.BuildRenderer` for two tables with the same piece list. Each
  `BuildSharedMaterial` built a 255-slice RGBA32 `Texture2DArray` from BC7 textures through float `GetPixels`:
  588 ms and 583 ms on the main thread. New feature `Loading.ShareMonkeBlocksTextureArray` (default true) builds
  with `GetPixels32`/`SetPixels32` (545 ms vs 420 ms in an in-game comparison, 0 differing pixels across all
  slices and mips) and gives the second table the same array. Measured after: 488 ms + 16 ms for the two
  `BuildRenderer` calls (was 618 + 594 ms); frame 1 at 10.33 s instead of 11.13–11.26 s. The IL of the replaced
  method is pinned by hash in the API check (39 checks). Unverified: Monke Blocks visuals were not inspected in a
  headset; equality rests on the pixel comparison and on the array being the same object.

## 2026-11-28: two logged game faults investigated, no patch needed

Both warnings from the 2026-11-28 Player.log were traced against 1.1.152; neither has a visible effect, so no patch
was added.

- `builder texture Hoverboard_MonkeBlocksTX unexpected size 128 128` and `SnapPiece_HB_Board failed to add
  builder material` (x2 each): `BuilderRenderer.AddMaterial` only accepts 256x256 `_BaseMap` textures, because
  Monke Blocks pieces are drawn from one shared `Texture2DArray`. The hoverboard texture is 128x128, so the
  `SnapPieceFallback_BoardR` and `SnapPiece_BoardReplicator` meshes are not registered. `AddPiece` skips
  unregistered textures before it reaches `meshRenderer.enabled = false`, so those pieces keep drawing through
  their own `MeshRenderer`: unbatched, not missing. A client-side resize would change the shared array for one
  texture with no visible gain.
- `Failed to decompress N x N texture with format "RGBA Compressed ASTC6X6 UNorm"` (256 down to 1, twice): logged
  during the first scene load, before the `[SteamVR]` missing-script warning and `UnloadTime`. No serialized
  Texture2D, Texture2DArray or cubemap header with an ASTC format was found in `Gorilla Tag_Data` (loose files and
  built-in resources), the 12 Addressables bundles, the two shipped and three downloaded LCK cosmetic bundles,
  or any mod folder; the scan reader was validated by finding 149 BC7 256x256 textures. No managed game code
  creates ASTC textures. A throwaway runtime probe (not committed, removed after use) found no ASTC texture and no
  256x256 nine-mip uncompressed texture alive at 15 s or 30 s. Inferred: the two textures are unloaded with the
  load's unused assets and never render. Their owner remains unidentified.
- The other recurring lines are server title data (`**NOT A DATE**`, `Schedule data has no hourly entries`, the
  StoreUpdater key) or harmless engine warnings; none is fixable client-side.

## 2026-11-28: launch measurements, SteamVR pre-init, measured profile step-down

Measured on this PC (RTX 4060 Ti, no headset connected, Meta OVRServer running, ReShade 6.8 with four add-ons,
Zetori 2.0.5 and UnityExplorer 4.9.0 also loaded). Wall-clock times come from ReShade.log timestamps, which start
when the process loads `dxgi.dll`; process-relative times come from the startup trace.

| Launch | Plugin reached | GorillaFlux load | First frame after plugin | First frame after launch |
| --- | --- | --- | --- | --- |
| 0.7.0 (12:39) | +9274 ms | 1779 ms | 8516 ms | ~17.8 s |
| join targets by name (12:49) | +8441 ms | 306 ms | 6917 ms | ~15.4 s |
| + no XR pre-init (12:51) | +2531 ms | 283 ms | 7508 ms | ~10.0 s |
| + mod.io by assembly name, prefetch off (12:53) | +2598 ms | 62 ms | 6654 ms | ~9.3 s |

- The join-timing change removed the cost rather than moving it: the first-frame gap shrank by 1.6 s.
- `ModioFreeSpacePatch` then took 213–238 ms in `AccessTools.TypeByName`; an assembly-qualified `Type.GetType`
  brought it to 7.9 ms.
- ReShade.log shows `VR_InitInternal2` at 12:39:06.314 and the next event, `D3D11CreateDevice`, at 12:39:12.674
  (6.36 s); at 12:49 the same span was 5.80 s. Player.log reports OpenVR error 215 (wireless HMD not connected).
  This is Unity's XR pre-initialisation from `boot.config` (`xrsdk-pre-init-library=XRSDKOpenVR`). With a
  Doorstop `boot_config_override` pointing at a copy without that line, both later `VR_Init` calls returned in
  under 0.1 s and the plugin was reached 5.9 s sooner. The game's `boot.config` was not modified. Applied on this
  PC: override at `BepInEx/config/boot.no-xr-preinit.config`; the original `doorstop_config.ini` is kept in
  `BepInEx/GorillaFlux-backup/`. Unverified: a headset session with this override, and multi-GPU PCs, where
  pre-initialisation selects the headset's adapter.
- The 1.9 s frame gap right after the first frame persists with `PrefetchPropHuntFallback = false`, so it is the
  game's (or another mod's) work, not the prefetch; the setting was restored to true.
- Remaining time before the first frame is the first scene: `level0` and `sharedassets0` hold about 1 GB of
  serialized data and textures, loaded by the engine before any plugin code can schedule it. Login (Mothership,
  PlayFab, K-ID, Photon) then takes about 14 s of network round trips, which the hard boundaries leave alone.

Rendering: hardware profiles were chosen only from a GPU name list and reported VRAM, so an unrecognised weak GPU
stayed on Standard. New `Rendering.AutomaticProfileStepDown` (default true) steps the Automatic profile down a level
when, with a headset display running at a known refresh rate, resolution control is at its floor or found frame
time unresponsive, and more than half of the frames over ten seconds exceed 1.1x the budget. Steps are at least
20 s apart and never reverse within a session. Decision logic is the pure `ProfileStepDown` with 11 new checks
(58 total); writing the first version of those checks found a bug where a step was reported without a change.
Unverified: any headset run; no FPS gain is claimed.

## 2026-11-28: join-timing target lookup by name

Measured: the 2026-11-28 12:39 Player.log (installed 0.7.0, no headset, RTX 4060 Ti) shows `Applied NetworkJoinTimingPatch to 1 method(s) in 1585.5ms` out of `Loaded in 1779.2ms`. The patch enumerated all 97 declared `NetworkSystemPUN` methods and read each return type to find one target. Inferred: resolving those signatures loads Photon types on the main thread during plugin Awake. Targets are now looked up by name with `AccessTools.DeclaredMethod`; `Connect` and `MakeOrJoinRoom` were dropped from the detailed stage list because 1.1.152 no longer has them. A new log line, `Resolved N network join target(s) in Xms.`, separates type resolution from patching. Eight API checks assert each target name has exactly one overload returning a Task (37 checks total). The runtime saving is unverified until a launch.

## 2026-11-28: feature-module rewrite, game 1.1.152, version 0.8.0

Steam updated the game to 1.1.152 (build 23404, build date 2026-11-26, Unity 6000.2.9f1). The 0.7.0 sources built unchanged, but the installed-API check failed: `LckWallCameraSpawner.CreatePrewarmCamera` no longer calls `Camera.stereoTargetEye`; it now sets `UniversalAdditionalCameraData.allowXRRendering = false` instead. The game fixed the warning itself, so the LCK prewarm-camera fix was deleted (its transpiler would have thrown and logged an error on every launch). The `Game Fixes.GuardLckPrewarmCamera` key is now unused. `NetworkSystemFusion` no longer exists; join timing targets `NetworkSystemPUN` only.

The code was restructured without intended behaviour changes:
- `src/GorillaFlux` and `tests/GorillaFlux.Checks` replace the root project folders. Build output and `.vs` are no longer tracked; a `.gitignore` was added.
- Each behaviour is a `Feature` with its own folder, config, patches and restore logic, registered in `Features/FeatureCatalog.cs`. `FeatureHost` runs them and disables only the failing feature on an exception (previously only rendering had this isolation).
- The global `PluginRuntime.Current` locator is gone. Patches reach their feature through a per-feature `Active` field and no-op when it is null; cross-feature values go through `RuntimeState`.
- Prop Hunt prefetch now reads `CosmeticSO.info.wardrobeParts[0].prefabAssetRef` with typed access instead of reflection, so a rename fails the build.
- New toggle `Storage.DirectModioFreeSpaceProbe` (default true) for the previously always-on mod.io probe.
- All existing config sections, keys, defaults and log messages are unchanged.
- `AGENTS.md` and `CLAUDE.md` describe the architecture and how to add, modify and delete features.

Verification: Release build with warnings as errors passed; 47 controller/profile/ownership checks and 30 installed-assembly API/IL checks passed (5 new checks for string-named targets; the LCK check was removed). No game launch, headset run or installation was performed.

## 2026-10-17: game 1.1.148, desktop view and Low-profile additions, version 0.7.0

Steam updated the game to 1.1.148, build 23404, build date 2026-10-16, still on Unity 6000.2.9f1. BepInEx was reinstalled as 5.4.23.5. GorillaFlux was not present in `BepInEx/plugins`; only `GenneCaster.dll` was installed, and no GorillaFlux config file existed. The reinstalled BepInEx files carry Zone.Identifier streams, so Windows PowerShell 5.1 `Add-Type` refused `Mono.Cecil.dll`. The check script now loads it from bytes. The game folder was not modified to work around this.

The 0.6.0 sources built unchanged against 1.1.148, and all 20 earlier API/IL checks passed. Today's Player.log reports `VRInitError_Init_HmdNotFound`, so there is no headset frame data from this machine (GTX 1080, 8GB, 20 threads).

Decompiling 1.1.148 (`ilspycmd` 11.1, output kept in the session scratchpad, not the repo) found:
- `GorillaTagger.Awake` calls `thirdPersonCamera.SetActive(Application.platform != RuntimePlatform.Android)`, so PC renders a Cinemachine shoulder camera to the desktop every frame.
- `MonitorOutputController` (LCK), `PrivateUIRoom` and `GorillaPropHuntGameManager` take over that camera's culling mask, FOV and transform. The KID UI scroll controls use it for screen-point math.
- `LckWallCameraSpawner` destroys its 32x32 prewarm camera after one second.
- `SlowCameraUpdate` (which logs on each 30Hz render) has no code references; whether a scene uses it is unknown, and the census will show it.
- `GorillaTagger.LateUpdate` ties `Time.fixedDeltaTime`, `slideControl` and `velocityHistorySize` to the headset refresh rate. `SetForcedRefreshRate` is Android-only. These are movement tuning and are not touched.
- A scan of Update/LateUpdate/FixedUpdate bodies for object searches, LINQ and per-frame logging found only one-time initialization or conditional debug logging. There is no obvious recurring CPU fix.

Version 0.7.0:
- On Low/Minimum hardware, while XR is running, the desktop shoulder camera loses MSAA, HDR, shadows, post-processing and post-AA. All five are reversible and restore an external owner's value.
- Low/Minimum turn off realtime reflection probe updates.
- Minimum caps skin weights at two bones.
- A camera census log records each change in camera count.

Six new API/IL checks cover the shoulder camera field and activation, `GorillaTagger.hasInstance`, and the URP per-camera setters (26 total). The Release build with warnings as errors passed; the 45 controller/ownership checks passed. No game launch or headset run was performed. The desktop camera's actual GPU share is unmeasured until a headset run produces census and performance lines. The 0.6.0 DLL is kept as `Backups/GorillaFlux-0.6.0.dll`. Built and packaged 0.7.0 DLL SHA-256 is `7B9E20852B66432A5AE96F1D8CC3680147661296B9C9BD2E9554C1543D7B4B7A`, in `Releases/GorillaFlux-0.7.0.zip`. With the user's approval it was installed to `BepInEx/plugins/GorillaFlux/GorillaFlux.dll` while the game was closed; the installed hash matches. Rollback: delete that folder, or replace the DLL with `Backups/GorillaFlux-0.6.0.dll`.

## 2026-10-12: automatic low-hardware rendering, version 0.6.0

The user reports roughly 40fps on a friend's PC and requests automatic operation with default headset settings. The friend's CPU, headset, transport, and actual render resolution are unknown. The installed Steam game assembly was updated on 2026-10-08; the latest local Player log identifies version 1.1.147, build 23404, build date 2026-10-07, using Unity 6000.2.9f1. These local logs are not measurements of the friend's machine.

The previous mod only adjusted legacy LOD/shadow settings when XR GPU timing was available. The current local log repeatedly reports unavailable GPU timing. Installed URP code shows that `UniversalRenderPipeline.InitializeStackedCameraData` calls `XRSystem.SetRenderScale`; the latter sets `XRDisplaySubsystem.scaleOfAllRenderTargets`. The new profile targets the URP asset directly using public render-scale, MSAA, shadow-distance, shadow-cascade, shadow-resolution, and additional-light APIs. It preserves HDR, depth/opaque textures, renderer features, and camera visibility geometry. `GorillaTagger.ShowCosmeticParticles` modifies the main and mirror camera masks for `UnityLayer.GorillaCosmeticParticle`; the patch uses that existing path.

Automatic selection gives GTX 1050/1050 Ti the Low profile: resolution cap 0.70, 2x MSAA cap, no real-time shadows by default, 60% baseline LOD bias, half-size mipmapped textures, no anisotropic filtering, a two-additional-light cap, and hidden cosmetic particles. Minimum uses a 0.60 resolution cap, 1x MSAA, and 45% LOD bias. Existing lower rendering limits are preserved. Low hardware map loading uses BelowNormal integration priority to reduce frame spikes.

The resolution controller prefers valid GPU timing, adds Unity frame timing where supported, and uses a bounded two-step wall-frame trial otherwise. It excludes loading/pause/startup, rejects hitches, spaces changes at least five seconds apart, restores ineffective trials, and stops repeated CPU-bound trials. Reversible settings retain their original values and respect external owners. Isolated controller, hardware-selection, and ownership checks pass; no GTX 1050/headset runtime result is claimed.

Verification: Release build with warnings treated as errors passed; 45 controller/hardware/ownership checks and 20 installed-assembly API/IL checks passed. The DLL is installed and packaged at `Releases/GorillaFlux-0.6.0.zip`; built, installed, and packaged DLL SHA-256 is `01883D855DB1880241AB7282CEBB7BCA2511BB26ABE1BA49C67D628B5B578529`. The package contains only the plugin DLL, README, and install instructions. Rollback files are `Backups/GorillaFlux-0.5.1.dll` and `Backups/com.gorillaflux.performance-before-0.6.0.cfg`. The game was not running during installation. No automated game or room launch was performed, and target-hardware frame rate remains unverified.

## 2026-10-06: teleport-station scene reference repair

The earlier user log contained `Unable to resolve source friend collider: XSceneRef!`. In installed build 1.1.147, `TeleportStation.Start` calls `XSceneRef.TryResolve` once for the source and destination friend colliders and destination join trigger. `Attempt1PTeleport` later passes the stored results into `TeleportStationManager.FPTPort`, whose online path dereferences the colliders after setting `GTPlayer.disableMovement`. Version 0.5.1 retries missing references on teleport attempts and refuses to start an online first-person teleport while any required reference is still missing.

The log also contained Unity's Scriptable Render Pipeline warning for `Camera.stereoTargetEye`. The installed `LckWallCameraSpawner.CreatePrewarmCamera` makes that exact setter call on its prewarm camera. The patch calls the setter only when the built-in renderer is configured. No game binary or network packet is modified. These fixes are source-verified and build-verified; headset reproduction is still needed to confirm behavior.

## 2026-10-06: startup overhead and local frame-work pass

The latest local log for version 0.4.0 showed 13 join timing patches taking 265.9 ms to apply and two K-ID timing patches taking 78.5 ms. Version 0.5.0 installs only two top-level join timers by default and makes the remaining join and K-ID timers opt-in. The resulting startup improvement is not yet measured in a normal Steam and headset launch.

The mod's async load tracker now scans only active operations and tasks. Its periodic frame report uses a half-millisecond histogram instead of sorting up to 8192 samples on the main thread. Adaptive quality takes its baseline when first reducing quality, so game settings changed since plugin startup remain the reference.

Installed game assembly inspection found that computer button presses trigger an immediate screen update; map zones already load and unload scenes and set camera far clip; Photon and Fusion reuse player objects; and the main locomotion updates show no obvious recurring heap allocation. No network message, friend, movement, visibility, or anti-cheat method was changed. The latest local run had no headset and failed Steamworks initialization, so multiplayer and VR effects remain unverified.

## 2026-10-06: launch, map, cosmetic, and join pass

The installed game is Gorilla Tag 1.1.147 build 23404 on Unity 6000.2.9f1, using BepInEx 5.4.23.4. The route is a managed BepInEx plugin with Harmony patches. The existing plugin's startup and Prop Hunt prefetch code is retained.

The latest local BepInEx log showed `UnityAsyncLoadPatch` applied to 7 methods, `AddressableSceneLoadPatch` to 8, `NetworkJoinTimingPatch` to 2, and the Prop Hunt prefetch completed in 2191 ms. It showed a 6181 ms main frame gap and a later 2107 ms gap. The matching Player log reported `VRInitError_Init_HmdNotFound` and failed Steamworks initialization, so that run cannot establish normal headset or online join performance. The user reports a white window for about two seconds immediately after the window opens.

Source inspection of the installed `Assembly-CSharp.dll` found map loads in `ZoneManagement.SetZones` and `GTScene.LoadAsync`, which call `SceneManager.LoadSceneAsync`. `NetworkSystemPUN.AwaitSceneReady` waits for scene loading progress. `CosmeticsV2Spawner_Dirty._ProcessLoadOpInfo` already uses `AssetReference.InstantiateAsync`. `AllCosmeticsArraySO.SearchForCosmeticSO` scans `sturdyAssetRefs` linearly on each call. Photon and Fusion join paths already use tasks and await network state; their timeouts and authentication paths remain untouched.

Version 0.4.0 gives scene loads a separate configurable integration budget and queue priority, preserves higher game priorities, caches successful cosmetic catalog lookups, and records join substage durations. The white window remains unverified because the latest log does not establish when the Unity window first opened relative to plugin initialization. The next normal Steam launch should compare process uptime, first frame gap, map load duration, and room join stage timings.
