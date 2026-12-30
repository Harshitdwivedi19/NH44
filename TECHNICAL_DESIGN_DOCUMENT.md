# NH44 — Technical Design Document (TDD)

## 1. Current Architecture (Baseline)
- **Simulation Core (`nh44-sim/`):** Blood `0.0.25` native library (`nh44_sim.dll`, `libnh44_sim.dylib`) exporting C ABI v1 (`nh44_*`) for 12-city population ticking, 30 landmarks, 12-edge road graph, atmosphere sampling, and a `64 -> 64 -> 32 -> 24` FP32 MLP (7,032 params).
- **Unity Host (`NH44/`):** Unity `6000.7.1f1`, URP `17.7.0`. Currently structured as:
  - `Assets/Scripts/` (`Nh44Native.cs`, `Nh44WorldController.cs`, `Nh44Hud.cs`, `Palette.cs`) — default `Assembly-CSharp`.
  - `Assets/LiveOps/` (`.asmdef`)
  - `Assets/PlayerAuthentication/` (`.asmdef`)
  - `Assets/PlayerSave/` (`.asmdef`)
- **Offline ML (`training/train_npc_mlp.py`):** Zero-dependency Python trainer (optional PyTorch) outputting exact 28,128-byte little-endian FP32 weights consumed by Blood and Unity `StreamingAssets`.
- **Preview Host (`live-preview/server.py`):** Single-threaded Python HTTP server calling Blood via `ctypes`.

## 2. Target Modular Architecture (Milestone 1+)
Split monolithic `Nh44WorldController.cs` into explicit assembly-defined modules:
- `NH44.Core` (lifecycle, logging, fictional naming registry, immutable entity IDs)
- `NH44.SimulationBridge` (Blood P/Invoke isolation, deterministic fallback)
- `NH44.World` (chunk streaming, atmosphere service, district descriptors)
- `NH44.Rendering` (graphics presets, lighting controllers, material standards)
- `NH44.Characters` (third-person controller, animation bridge, IK)
- `NH44.AI` (perception, utility/FSM arbitration, NLOD scheduler, neural validation)
- `NH44.Traffic` (road-graph lanes, left-hand traffic, vehicle dynamics)
- `NH44.Gameplay` (interaction contracts, quests, inventory, economy, combat)
- `NH44.Persistence` (versioned JSON/binary atomic saves, migration, backup recovery)
- `NH44.UI` (original HUD, menus, accessibility)
- `NH44.Editor` (Blender import validation, `AssetPostprocessor`, scene checks)

## 3. Data Ownership & Event Contracts
- **Immutable IDs:** Public display names live in `FICTIONAL_NAMING_REGISTRY.json`; runtime/save references store numeric or string `internal_id` keys only.
- **Neural Arbitration:** MLP outputs action probability scores only; deterministic C# arbitration validates availability, navigation, and gameplay constraints before state mutation.
- **Threading:** Blood FFI calls require thread registration (`blood_thread_enter()` / `blood_thread_leave()`); keep native simulation calls on a single owned thread until thread-safety is proven.

## 4. Testing Strategy
- **Python:** `training/train_npc_mlp.py --verify-only` (active).
- **Blood:** `blood check` and `blood test` (blocked on VM without compiler).
- **Unity:** Edit Mode & Play Mode tests via Unity Test Framework (planned, Milestone 1; blocked on VM without Unity Editor).
