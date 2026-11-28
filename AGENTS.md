# AGENTS.md

Guide for any coding agent (Claude Code, Codex, others) changing GorillaFlux. Read it fully before editing.

## What this project is

GorillaFlux is a BepInEx 5 plugin for the PC (Steam, Unity 6 Mono) build of Gorilla Tag. It makes the game
cheaper to run and easier to diagnose: rendering limits for weak GPUs, load scheduling, a cosmetic lookup cache,
startup/join timing logs, and narrow fixes for confirmed game faults.

### Hard boundaries

The plugin runs in public lobbies, so it must stay purely client-side and invisible to other players.

- Never change movement, physics timing, `Time.fixedDeltaTime`, refresh rate, tagging, room state, network
  messages, matchmaking, authentication, K-ID, anti-cheat, or anything other players can see or be affected by.
- Never patch to bypass bans, spoof identity, or read tokens/credentials.
- A request that needs any of the above is out of scope for this plugin. Say so; do not add it behind a toggle.
- Observation-only patches (timers, logs) must not alter arguments, return values, or exceptions.

## Layout

```
GorillaFlux.slnx
src/GorillaFlux/                  the plugin (net48, references the installed game)
  Plugin.cs                       BepInEx entry point; forwards Unity callbacks to FeatureHost
  PluginInfo.cs                   GUID, name, version
  Core/                           feature framework and shared helpers (no game logic)
    Feature.cs                    base class and lifecycle
    FeatureHost.cs                runs features, isolates failures, unpatches on shutdown
    FeatureContext.cs             what every feature receives
    RuntimeState.cs               values features publish for each other
    PatchInstaller.cs             Harmony wrapper (Apply / Require)
    OwnedSetting.cs               reversible game-setting writes        [pure]
    Numbers.cs, Clock.cs          clamping and timestamps                [Numbers is pure]
  Features/
    FeatureCatalog.cs             the ONLY place features are registered
    <Area>/<Name>Feature.cs       one feature: config, state, behaviour
    <Area>/<Name>Patch(es).cs     its Harmony patch classes
tests/GorillaFlux.Checks/
  Program.cs                      desktop-.NET checks of pure logic
  Check-InstalledApi.ps1          Cecil checks that the installed game still has what we patch
Releases/                         packaged builds (committed artifacts; only touch when releasing)
MODLOG.md                         dated engineering log: evidence, decisions, verification
README.md                         user-facing description and settings
```

Current features (area → feature): Telemetry → XR telemetry, Frame monitor · Rendering → Rendering ·
Memory → Incremental GC budget · Loading → Load scheduling, Monke Blocks texture array · Cosmetics → Cosmetic lookup cache ·
PropHunt → Prop Hunt prefetch · Networking → Network join timing · Storage → mod.io free-space probe ·
GameFixes → Teleport station fix · Startup → Desktop only · Diagnostics → Startup trace, Detailed startup timing, Camera census.

## Architecture rules

1. **A feature owns everything about itself.** Its config entries, state, patches and restore logic live in its
   folder. Nothing outside the folder knows its internals.
2. **Lifecycle** (`Core/Feature.cs`): bind config in the constructor; `IsEnabled` reads the toggle;
   `OnEnable` (plugin Awake) installs patches; `OnStart` (plugin Start) touches scene objects; `OnUpdate`
   runs every frame; `OnDisable` undoes every change and must tolerate a partially completed `OnEnable`.
3. **Failure isolation.** Any exception from a callback makes `FeatureHost` log it, call `OnDisable`, and drop
   only that feature. Do not wrap whole callbacks in try/catch to hide errors; catch only where a specific,
   expected failure has a sensible fallback.
4. **Patches reach their feature through `internal static XFeature? Active`.** Set it in `OnEnable`, clear it
   first thing in `OnDisable`. Every prefix/postfix must be a no-op when `Active` is null, because Harmony
   patches stay installed until shutdown even after a feature is disabled.
5. **Transpilers are the exception**: they cannot check `Active`, so the replacement code must behave exactly
   like the original (same results, same exceptions). Throw from the transpiler when the expected IL is not
   found; never emit a partial rewrite.
6. **Cross-feature data goes through `RuntimeState`.** Each property has one writer, documented on the
   property. Readers must come after the writer in `FeatureCatalog`. Pass a feature instance through a
   constructor only for a real service dependency (e.g. `XrTelemetryFeature`), never to mutate another feature.
7. **Every write to a game or Unity setting goes through `OwnedSetting<T>`**, so restore returns the game's value
   and never overwrites a value someone else changed after us.
8. **`PatchInstaller.Apply`** logs and returns false on failure; use **`Require`** when the feature is useless
   without that patch (it throws, so the host disables the feature).
9. **Pure files** are the ones linked by `tests/GorillaFlux.Checks/GorillaFlux.Checks.csproj`; they compile on
   desktop .NET, so they must not reference Unity, BepInEx, Harmony, or game types. Put decision logic there so
   it can be tested. Currently: `Core/Numbers.cs`, `Core/OwnedSetting.cs`, `Features/Rendering/HardwareProfile.cs`,
   `Features/Rendering/AdaptiveResolutionController.cs`, `Features/Rendering/ProfileStepDown.cs`.

## Design notes

These are the non-obvious reasons behind the code. They live here, not in comments; keep them current.

- `PluginInfo.Guid` names the user's config file (`com.gorillaflux.performance.cfg`). Changing it orphans every
  user setting.
- `FeatureHost.Dispose` unpatches before disabling features, so no game call reaches a feature mid-teardown.
  Its loops are indexed because a failing feature is removed during iteration and `foreach` would allocate.
- `OwnedSetting.Set` re-reads after writing because Unity setters may clamp; the clamped value is what later
  external changes are compared against.
- Unity objects that were destroyed compare equal to `null`. That is why cached cosmetics and the desktop camera
  are null-checked before reuse or restore.
- The desktop shoulder camera (`GorillaTagger.thirdPersonCamera`) renders the scene a second time on PC. Only its
  MSAA/HDR/shadows/post/AA are reduced, and only while a headset runs, because without one it can be the only
  view. Its culling mask, FOV and transform belong to Prop Hunt, PrivateUIRoom and the LCK monitor output.
- Under URP the asset's shadow distance is authoritative, so `GlobalVisualQuality` only sets
  `QualitySettings.shadowDistance` for the built-in pipeline. URP's render scale also drives
  `XRSystem.SetRenderScale`, so it scales the headset render targets.
- The rendering profile is re-evaluated every second so config edits apply without a restart; switching restores
  first so the new baseline is the game's value, not ours.
- The resolution controller ignores samples over 100 ms or over 0.1 s apart (hitches say nothing about steady
  cost). Without GPU timing it allows a second trial step because compositors snap frame time to fractions of the
  refresh rate.
- Profile step-down only runs while a headset display runs with a known refresh rate: desktop frame intervals
  are snapped by monitor vsync and the 90 Hz fallback budget would demote healthy desktop players. It counts
  "resolution exhausted" as either the scale floor or the controller's frame-time-unresponsive verdict, because
  Low/Minimum also cut draw calls (LOD bias, lights, shadows) and help CPU-bound frames. It never steps back up,
  to avoid oscillating between profiles.
- The Monke Blocks texture array prefix replaces `BuilderRenderer.BuildSharedMaterial` outright, so the API check
  pins a SHA-256 of that method's IL; when it fails, re-read the new body and mirror it before updating the hash.
  `GetPixels32`/`SetPixels32` give byte-identical RGBA32 results for the game's 8-bit BC7 sources (verified in game:
  0 differing pixels over 255 textures and 9 mips). Sharing the array is safe because the game never destroys or
  writes to it after `Apply(makeNoLongerReadable: true)`.
- The GPU Monke Blocks path creates the array with `DontInitializePixels` and fills it with `Graphics.CopyTexture`,
  so its CPU copy is never valid; nothing may call `Apply` on it. It only runs when every texture shares the first
  one's GraphicsFormat, size and a full mip chain, otherwise the CPU build runs.
- `Startup.DesktopOnly` is opt-in because nothing can tell whether a headset will connect: `VR_IsHmdPresent`
  returned true in 29 ms with SteamVR open and the wireless headset disconnected, and `VR_Init` then blocked for
  11.8 s before failing with 215. Skipping `OpenVRLoader.Initialize` returns the same `false` as that failure.
- `AccessTools.TypeByName` scans every loaded assembly when the type is not in the first one it tries; use an
  assembly-qualified `Type.GetType` on startup paths (it cost 213–238 ms for the mod.io storage type).
- Hardware matching requires the model number to end where the name ends, so `RX 550` does not match `RX 5500`.
  A reported VRAM of 0 means "unknown", not "weak".
- Frame percentiles use a fixed 0.5 ms histogram to avoid sorting thousands of samples on the main thread.
- Network join and startup task timings complete on worker threads; samples are queued and logged on the main
  thread. The startup watchdog runs on a timer thread, hence `Interlocked`/`Volatile`.
- Startup timing patches are separate classes so one renamed game method only loses its own timer.
- The teleport-station guard only declines the online first-person path, the one that dereferences friend
  colliders after disabling movement.
- Game 1.1.152 ships only `NetworkSystemPUN`; `NetworkSystemFusion` is gone.
- Join-timing targets are looked up by name, never by enumerating `NetworkSystemPUN` methods: reading all 97
  signatures loaded Photon types during plugin Awake and cost about 1.6 s of startup.

## Verifying game APIs

Gorilla Tag renames types and members between updates. Before using or changing any game member:

- Inspect the installed `Gorilla Tag_Data/Managed/Assembly-CSharp.dll`, not memory or old decompiles.
  `ilspycmd` (`dotnet tool install -g ilspycmd`) or Mono.Cecil both work. Keep decompiled output in a scratch
  directory, never in the repo.
- Prefer typed references (`typeof(TeleportStation)`, `nameof(...)`) so a rename breaks the build instead of
  silently skipping a patch. Use `AccessTools.TypeByName`/string names only for private or optional targets.
- Every string-named target and every IL shape a transpiler depends on must have a check in
  `tests/GorillaFlux.Checks/Check-InstalledApi.ps1`.

## Build and check

Run from the repository root. `-p:CI=TRUE` is required: without it, a Release build **copies the DLL into the
game's `BepInEx/plugins` folder** (see `src/GorillaFlux/Directory.Build.targets`).

```
dotnet build GorillaFlux.slnx -c Release -p:CI=TRUE
dotnet run --project tests/GorillaFlux.Checks -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tests/GorillaFlux.Checks/Check-InstalledApi.ps1
```

Warnings are errors in both projects. All three must pass before a change is done. They do not launch the game,
so they never prove runtime behaviour or performance; say that plainly when reporting.

The game path is set in `src/GorillaFlux/Directory.Build.props`. If the game is not at that path, ask the user
for it; never guess.

## Adding a feature

1. Confirm it is inside the hard boundaries above, then verify every game member it needs (see above).
2. Create `src/GorillaFlux/Features/<Area>/<Name>Feature.cs` deriving from `Feature`, in namespace
   `GorillaFlux.Features.<Area>`. Reuse an existing area folder when it fits; create a new one otherwise.
3. Bind config in the constructor. New entries need a section, a key, a safe default and a description that
   states the trade-off. Add an on/off toggle unless the feature is core telemetry.
4. Put patch classes in `<Name>Patch.cs` (or `<Name>Patches.cs` for several) next to the feature, following
   rules 4 and 5.
5. Register it in `Features/FeatureCatalog.cs` at the position its `RuntimeState` reads/writes require.
6. Move any non-trivial decision logic into a pure class, link it in the checks project, and add checks for it.
7. Add installed-API checks for string-named targets and IL shapes.
8. Build and run all checks. Update `README.md` (what it does, its settings) and add a `MODLOG.md` entry.

## Modifying a feature

- Read the whole feature folder and its MODLOG history first; most odd-looking choices have a recorded reason
  (for example, the shoulder camera keeps its culling mask because Prop Hunt and LCK take it over).
- **Config keys are a public contract.** Never rename a section or key, change its type, or reuse it with a new
  meaning; users' `com.gorillaflux.performance.cfg` files hold them. Add a new key instead. Changing a default
  is allowed only with a MODLOG reason.
- Keep log message wording stable where possible; past MODLOG analysis greps for it.
- Keep per-frame code allocation-free: no LINQ, `Find*`, `GetComponent`, string building, or captured lambdas
  in `OnUpdate` or hot patches. Throttle scene queries (see `CameraCensusFeature`).
- When a game update changes a target, fix the patch and its API check together.

## Deleting a feature

1. Remove its line from `FeatureCatalog.cs` and delete its folder.
2. Remove its checks from `Program.cs` and `Check-InstalledApi.ps1`, and any `RuntimeState` property it was the
   only writer of (update readers first).
3. Leave its config keys unused rather than repurposing them. BepInEx keeps orphaned keys harmlessly.
4. Update `README.md`, and add a MODLOG entry saying why (e.g. "the game fixed it in 1.1.152").
5. Build and run all checks.

## Game updates

1. Read the version from the newest `Player.log` (`%USERPROFILE%/AppData/LocalLow/Another Axiom/Gorilla Tag`).
2. Build and run all checks against the new install; a failing API check names the broken target.
3. Decompile the changed targets, fix or delete the affected features, and record findings in MODLOG.

## Git

- Always commit directly on `master`. Do not create feature branches or pull requests; a change that turns out
  wrong is undone with `git revert` (or `git reset` while it is unpushed).
- Commit once the change builds and all checks pass, one commit per coherent change, with a message that says
  what changed and why.
- Never commit build output (`bin/`, `obj/`, `.vs/`) or secrets. Do not push unless the user asks.

## Releases and installing into the game

Only when the user asks. Bump `PluginInfo.Version`, build, and package `Releases/GorillaFlux-<version>.zip`
containing `BepInEx/plugins/GorillaFlux/GorillaFlux.dll`, `README.md` and `INSTALL.txt`, plus the unzipped
`Releases/Package-<version>/` folder, matching earlier releases. Record the DLL's SHA-256 in MODLOG.
Installing into the game folder requires the user's approval and the game must be closed; keep the previous DLL
as a rollback and say where it is.

## Code standards

Write code the way an experienced professional C# developer would for a shared, long-lived codebase. Every
file must look like it was written by the same person.

### No comments

- No comments of any kind in code: no `//`, no `/* */`, no `///` XML docs, no `#` in scripts, no `<!-- -->` in
  project files, no commented-out code, no TODOs.
- Code explains itself through names and structure. When you feel a comment is needed, change the code instead:
  - Extract a well-named method: `IsDesktopWindowView(camera)` instead of a comment over a condition.
  - Introduce an explaining variable: `var vramReported = graphicsMemoryMb > 0;`.
  - Name constants: `StartupGraceSeconds = 10f`, never a bare `10f` with a note.
  - Rename parameters and fields to say what they mean: `urpControlsShadowDistance`, `_headsetRunning`.
- Reasons that cannot be expressed in code (game quirks, measured trade-offs, threading constraints) go in the
  **Design notes** section above, or in `MODLOG.md` for history. Update them when you change the code they
  describe.
- User-facing text is not a comment: config descriptions and log messages stay clear and complete.

### Naming

- PascalCase for types, methods, properties and constants; `_camelCase` for private fields; camelCase for locals
  and parameters. Harmony's injected names (`__instance`, `__result`, `__state`, `___field`) are the exception.
- Names say what something is or does, in full words: `FrameIntervalMs`, not `fi` or `ftms`. Booleans read as
  conditions: `IsEnabled`, `referencesResolved`, `cameraStillExists`.
- Units go in the name when they are not obvious: `Ms`, `Seconds`, `Mb`.
- Features are `<Name>Feature`, patch classes `<Name>Patch`, config holders `<Area>Config`.

### Structure

- C# `latest`, nullable enabled, file-scoped namespaces matching folders, `internal sealed` by default.
- One responsibility per class; keep `Plugin` and `FeatureHost` free of feature logic.
- Methods are short and do one thing at one level of abstraction. Prefer guard clauses and early returns over
  nesting.
- Member order: constants, static fields, readonly fields, fields, constructor, properties, lifecycle overrides,
  internal methods, private methods, nested types.
- No dead code, unused usings, unused parameters, or speculative abstractions. Delete instead of disabling.
- No magic numbers; every tuning value is a named constant or a config entry.
- Match the surrounding code's formatting: four-space indents, braces on their own lines, single-line `if`
  bodies without braces only when the body is one short statement.

## Reporting

- MODLOG entries are dated (absolute dates) and separate what was measured, what was inferred, and what remains
  unverified. Never claim an FPS or load-time gain that was not measured on real hardware with a headset.
- Report failing checks with their output. If something could not be run, say so.
