# NH44 — Implementation Backlog

## Milestone 0 — Discovery & Stabilization *(In Progress)*
- [x] Inspect repository, git status, packages, `.meta` files, and toolchains.
- [x] Verify Python MLP weights (`220/220` Blood-exact `exp_approx`).
- [x] Install `graphify` skill into `.agents/skills/graphify/` and register default `AGENTS.md`.
- [x] Create `FICTIONAL_NAMING_REGISTRY.json`, `ASSET_REGISTRY.json`, and baseline docs.
- [x] Replace hardcoded real-world display strings in Unity C# (`Nh44Native.cs`, `Nh44WorldController.cs`, `Nh44Hud.cs`) and `live-preview/` (`server.py`, `index.html`) to resolve through `FictionalNamingRegistry` / `FICTIONAL_NAMING_REGISTRY.json`. *(Python verified; Unity C# compile pending Unity `6000.7.1f1` workstation)*
- [ ] Verify Unity compilation & Edit/Play Mode baseline on a workstation with Unity `6000.7.1f1`. *(Blocked on this VM)*
- [ ] Install/verify Blood `0.0.25` toolchain and build Linux `libnh44_sim.so`. *(Blocked on this VM)*
- [ ] Verify Blood runtime license and add repository `LICENSE`.

## Milestone 1 — Technical Foundation *(Implemented — Unity/Blender Execution Blocked)*
- [x] Add zero-dependency `NH44.Core` assembly definition with `Nh44Logger`, `DeterministicActionArbitrator`, `WorldClockService`, and atomic `LocalSaveSystem`.
- [x] Build headless `bpy` Blender-to-Unity exporter (`tools/blender/export_asset.py`), standalone `validate_asset_report.py`, Unity `Nh44AssetPostprocessor`, and `Nh44SceneValidator`. *(Blender/Unity runtime checks pending workstation)*
- [ ] Add Unity Edit Mode / Play Mode tests for registry resolution, ABI marshaling, and save/load schema. *(Blocked on Unity Editor)*

## Milestone 2 — Visual Quality Benchmark (Keshvara) *(Blockout Generators Implemented — Render Review Blocked)*
- [x] Author repeatable `bpy` generators for `prop.keshvara_tea_cart`, `veh.vahan_sedan`, and accessible `env.keshvara_copper_hearth` exterior/interior; register in `ASSET_REGISTRY.json`.
- [x] Add `GraphicsQualityPresets.cs` (`Low` → `Cinematic`) under `NH44.Core`.
- [ ] Run generators in Blender, bake PBR maps, export FBX, and visually review inside Unity `6000.7.1f1`. *(Blocked on Blender/Unity/GPU)*

## Milestone 3 — Playable Vertical Slice (Keshvara & The Meridian Corridor) *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `IInteractable` reservation contract, `ThirdPersonMotor` (`CharacterController` locomotion + jump buffer), `LeftHandTrafficGraph` (highway + service roads), `AudioBusManager` (7 buses), and `KeshvaraVerticalSliceDescriptor`.
- [ ] Wire vertical slice scene prefabs, Cinemachine camera, vehicle physics, and audio clips inside Unity `6000.7.1f1`. *(Blocked on Unity/Blender/audio assets)*

## Milestone 4 — Living World *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `NpcIdentityRecord` (bounded short/long-term memory), `AiLodHysteresisController` (`Tier 0`–`Tier 3` with hysteresis), `NpcScheduleResolver` (weather-aware daily routines), and `AiDebugSnapshot`.
- [ ] Run multi-NPC Play Mode social & NLOD soak tests in Unity `6000.7.1f1`. *(Blocked on Unity Editor)*

## Milestone 5 — World Scalability *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `WorldChunkIndex` (2D partition coords + floating-origin shift), `ChunkStreamingScheduler` (look-ahead visual/simulation radii), and `DeterministicDistrictSeed` (SplitMix64 PRNG + authored overrides).
- [ ] Profile Addressables additive chunk loading and streaming memory in Unity `6000.7.1f1`. *(Blocked on Unity Editor & GPU)*

## Milestone 6 — Supernatural Gameplay *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `SupernaturalAnomalyState`, `AbilityRuntime` (cooldown/energy/stamina ruleset), and `HollowExpanseDungeonState` (persistent underground progression).
- [ ] Build dungeon geometry, anomaly VFX, and boss encounter scenes inside Blender + Unity `6000.7.1f1`. *(Blocked on Blender/Unity/GPU)*

## Milestone 7 — Game Depth *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `QuestGraphState` (softlock-safe recovery), `EconomyLedger` (Meridian Credit `MC` + faction reputation), and `ProtagonistRoster` (multi-protagonist switching).
- [ ] Author dialogue trees, combat animation sync, and Play Mode quest integration tests in Unity `6000.7.1f1`. *(Blocked on Unity Editor)*

## Milestone 8 — Production Expansion *(Core Modules Implemented — Runtime Verification Blocked)*
- [x] Add `CorridorRegionRegistry` (all 12 fictional Meridian Corridor regions verified against registry) and `WorldEventScheduler` (regional dynamic events).
- [ ] Expand authored regional Blender kits, interiors, and additional dungeons. *(Blocked on Blender/Unity/GPU)*

## Milestone 9 — Alpha & Beta Stabilization *(Headless Preflight Implemented — Runtime QA Blocked)*
- [x] Add `AccessibilitySettings` (`NH44.Core`) and standalone reproducible `tools/ci/preflight.py` (5/5 headless checks passing).
- [ ] Execute Unity Edit/Play Mode suites, save-corruption soak tests, and performance profiling. *(Blocked on Unity Editor & GPU)*

## Milestone 10 — Release Preparation *(Headless Gates Ready — Commercial Ship Blocked)*
- [x] Add `tools/ci/build_manifest.py` and `RELEASE_READINESS.md` documenting all completed and blocked release gates.
- [ ] Clear Unity/Blender/Blood standalone build, GPU profiling, asset licensing (`5` warnings), and legal IP review gates before commercial release.
