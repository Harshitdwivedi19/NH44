# NH44 — Known Issues & Blockers

| ID | Severity | Area | Description | Status |
|---|---|---|---|---|
| KI-001 | Medium | Legal / Naming | Unity C# (`Nh44Native.cs`, `Nh44WorldController.cs`, `Nh44Hud.cs`) and `live-preview/` (`server.py`, `index.html`) display strings now resolve via `FICTIONAL_NAMING_REGISTRY.json`. Legacy real-world names remain in `nh44-sim/*.blood` (internal ABI v1 comments/constants), `live-preview/server.ps1`, and `README.md`. | Partially Resolved |
| KI-002 | High | Toolchain | Unity `6000.7.1f1`, Blender, and Blood `0.0.25` are not installed in this Linux dev VM; no hardware GPU is available for rendering verification or profiling. | Open (Environment Blocker) |
| KI-003 | High | Runtime Plugin | No Linux `libnh44_sim.so` binary exists in `NH44/Assets/Plugins/`; `live-preview/server.py` cannot run on Linux without rebuilding Blood. | Open (Blocked by KI-002) |
| KI-004 | Medium | Architecture | `Nh44WorldController.cs` is a 1,092-line monolith combining P/Invoke, procedural world generation, rendering, camera, and neural inference in `Assembly-CSharp`. | Open |
| KI-005 | Medium | Asset Quality | Zero Blender/FBX/animation/audio assets exist; all scene meshes are Unity primitives (`Prototype` tier). | Open |
| KI-006 | Medium | Licensing | No root `LICENSE` file; Blood `0.0.25` runtime redistribution terms and `NH44/Assets/TutorialInfo/` cleanup remain pending. | Open |
| KI-007 | Low | Code Hygiene | `Nh44WorldController.cs` `ApplyCameraPreset(3)` now snaps immediately to Hero follow framing; pending Unity Play Mode verification. | Fixed (Unverified in Unity) |
