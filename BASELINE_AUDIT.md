# NH44 — Baseline Discovery & Audit Report

**Audit Date:** 2026-12-30  
**Repository:** `/home/antigravity/Harshitdwivedi19/NH44`  
**HEAD Commit:** `7eb9990 Fix UpdateWorldAtmosphere NullReferenceException and Unity 6000.7 warnings`  
**Git Status:** Clean prior to audit (no uncommitted modifications).

---

## 1. Environment & Toolchain Verification

| Component | Detected Value / Status |
|---|---|
| OS / Kernel | Linux x86_64 (`6.18.65 #1-DevBox SMP PREEMPT_DYNAMIC`) |
| CPU | 4 cores |
| RAM / Swap | 15 GiB RAM / 8.0 GiB Swap |
| Disk | 100 GiB root (`vda`) |
| GPU / VRAM | None detected (`lspci` returned no VGA/3D device) |
| Unity Editor | **NOT FOUND** (Project requires `6000.7.1f1 (d6f3d73be958)`) |
| Blender | **NOT FOUND** |
| Blood Compiler (`blood`) | **NOT FOUND** (no `~/.blood/bin`) |
| Python | Python `3.12.16` (`/opt/pyenv/shims/python3`) |
| .NET SDK | `10.0.115` (`/usr/lib/dotnet/dotnet`) |
| Node / npm | `v22.23.5` / `12.2.2` |
| Git / Git LFS | `git 2.56.1` / `git-lfs: NOT FOUND` |

---

## 2. Unity Project Snapshot

- **Unity Version:** `6000.7.1f1 (d6f3d73be958)`
- **Active Render Pipeline:** URP (`com.unity.render-pipelines.universal` `17.7.0`), NOT HDRP.
- **Installed Key Packages:**
  - `com.unity.inputsystem` `6.7.0`
  - `com.unity.ugui` `2.7.0`
  - `com.unity.cinemachine` `3.1.8`
  - `com.unity.pipeline` `1.2.0`
  - `com.unity.services.authentication` `3.9.1`
  - `com.unity.remote-config` `4.3.1`
  - `com.unity.services.cloudsave` `3.4.2`
- **Build Scenes:** `Assets/Scenes/SampleScene.unity` (enabled)
- **Meta File Check:** Zero missing `.meta` files under `NH44/Assets/`.
- **Existing Native Plugins:**
  - `NH44/Assets/Plugins/x86_64/nh44_sim.dll` (PE32+ x86-64, 79 KiB)
  - `NH44/Assets/Plugins/macOS/libnh44_sim.dylib` (Mach-O arm64, 134 KiB)
  - **Missing:** Linux `x86_64/libnh44_sim.so` (cannot run `live-preview/server.py` natively on this VM without rebuilding Blood for Linux).
- **Existing Models/Textures/Animations:** Zero `.fbx`/`.blend`/`.png`/`.anim` assets. All visuals in `SampleScene` are procedurally created Unity primitives and runtime C# textures (`Palette.cs`).
- **Automated Tests:** Zero Edit Mode / Play Mode Unity tests. Only `training/train_npc_mlp.py --verify-only` exists.

---

## 3. Blood Toolchain Assessment

- `nh44-sim/` contains a working Blood `0.0.25` package (`package.blood`, `lib.blood`, `world.blood`, `neural.blood`) exporting `nh44_*` C ABI symbols.
- Blood is pre-alpha (per `README.md`, no backward compatibility before 1.0) and the compiler is not installed in this Linux VM.
- **Decision:** Do NOT modify `.blood` files until a matching `blood` compiler is available to run `blood check`, `blood test`, and rebuild binaries. Keep Blood isolated behind the existing `Nh44Native` P/Invoke boundary.

---

## 4. Subsystem Classification

| Subsystem | Classification | Evidence / Notes |
|---|---|---|
| Core simulation (`nh44-sim/lib.blood`, `world.blood`) | Prototype | Pre-built `.dll` and `.dylib` present; uses real-world city/landmark names requiring fictionalization. |
| Neural MLP & NLOD (`nh44-sim/neural.blood`, `training/train_npc_mlp.py`) | Prototype | `64->64->32->24` MLP (7,032 FP32 params). Python verification passed **220/220 (100.0%)** against `nh44_mlp_weights.bin`. |
| Unity P/Invoke bridge (`Nh44Native.cs`) | Functional but incomplete | Struct layouts align (`NpcState`=96B, `PolicyState`=24B, `WorldSummary`=48B, `CityProfile`=56B, `WorldLandmark`=40B, `RoadEdge`=24B, `WorldAtmosphere`=32B). Hardcodes real-world names. |
| World host & procedural scene (`Nh44WorldController.cs`) | Prototype | Monolithic 1,092-line MonoBehaviour using Unity primitives and runtime textures; camera is free-fly/presets, not a third-person character controller. |
| Material/texture palette (`Palette.cs`) | Prototype | Clean procedural albedo/emission textures; no normal, roughness, or AO maps baked from DCC. |
| HUD (`Nh44Hud.cs`) | Prototype | Functional uGUI overlay; displays legacy real-world names and `₹` currency. |
| Live preview (`live-preview/`) | Functional but incomplete | Python syntax valid; blocked on Linux by missing `libnh44_sim.so`. |
| Cloud services (`LiveOps`, `PlayerAuthentication`, `PlayerSave`) | Prototype | Unity template service wrappers present with `.asmdef`; not integrated into gameplay persistence. |
| Third-person character controller & animation | Missing | Not implemented. |
| Blender-to-Unity asset pipeline | Missing | No Blender files, `bpy` scripts, or `AssetPostprocessor`. |
| Physics-based vehicles & road traffic graph | Missing | NPCs currently interpolate positions directly from Blood; no WheelCollider/lane physics. |
| Quests, dialogue, inventory, combat, economy UI | Missing | Not implemented. |
| Audio systems | Missing | Not implemented. |
| Local versioned save/load | Missing | Only anonymous Cloud Save wrapper exists. |
| Automated Unity tests | Missing | No Edit/Play Mode test assemblies. |
| Legal/fictional naming compliance | Broken | Active code/docs use real-world cities (`Delhi`, `Karnal`, etc.), landmarks (`India Gate`, `DLF Cyber City`), and `NH-44` designation. Registry created in `FICTIONAL_NAMING_REGISTRY.json`. |
| Asset licensing records | Unverified | Initial registry created in `ASSET_REGISTRY.json`; Blood license and repo LICENSE still need review. |
