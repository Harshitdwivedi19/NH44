# NH44 — Test Report

**Test Date:** 2026-12-30  
**Environment:** Headless Linux x86_64 VM (4 CPU, 15 GiB RAM, no GPU; no Unity/Blender/Blood).

| Test / Check | Command | Status | Actual Output |
|---|---|---|---|
| Python MLP weight verification | `python3 training/train_npc_mlp.py --verify-only training/nh44_mlp_weights.bin` | **Passed** | `220/220 (100.0%)`, zero per-class misses; Scenario A → `Flee (100.0%)`, Scenario B → `ObserveAnomaly (100.0%)` |
| StreamingAssets weight parity | `cmp -s training/nh44_mlp_weights.bin NH44/Assets/StreamingAssets/nh44_mlp_weights.bin` | **Passed** | Identical, `28,128` bytes |
| Python syntax check | `python3 -m py_compile training/train_npc_mlp.py live-preview/server.py` | **Passed** | Zero syntax errors |
| Fictional registry JSON & parity | `python3 -m json.tool` + `cmp -s` | **Passed** | Valid JSON; root and `StreamingAssets` copies identical |
| `live-preview/server.py` registry smoke test | Python `importlib` assertion check | **Passed** | Loaded 12 cities (`Vayantara` → `Keshvara` → `Avarnagar`), 30 landmarks, `MC`, `Arnav Verma`, `The Meridian Corridor` |
| Blender pipeline Python syntax | `python3 -m py_compile tools/blender/export_asset.py tools/blender/validate_asset_report.py` | **Passed** | Zero syntax errors |
| Milestone 2 `bpy` generator syntax | `python3 -m py_compile tools/blender/generators/*.py` | **Passed** | Zero syntax errors (`gen_ember_chai_cart.py`, `gen_vahan_sedan.py`, `gen_copper_hearth_kitchen.py`) |
| Asset provenance validator | `python3 tools/blender/validate_asset_report.py --registry ASSET_REGISTRY.json` | **Passed** | `9` assets checked, `0` errors, `5` commercial-release gate warnings |
| Vertical-slice ID cross-check | Python regex check vs `FICTIONAL_NAMING_REGISTRY.json` | **Passed** | All `7` IDs (`city.keshvara`, `road.meridian_corridor`, `org.keshvara_tea`, `poi.keshvara_*`) verified |
| Corridor region ID cross-check | Python check vs `FICTIONAL_NAMING_REGISTRY.json` | **Passed** | All `12/12` cities match `CorridorRegionRegistry.cs` |
| Unified CI preflight suite | `python3 tools/ci/preflight.py` | **Passed** | `5/5` suites passed (JSON/parity, `.meta`, Python syntax, registry IDs, asset validator & MLP weights) |
| Release build manifest | `python3 tools/ci/build_manifest.py` | **Passed** | Emitted JSON manifest (`Unity 6000.7.1f1`, `URP 17.7.0`, `9` assets, `5` license gates) |
| Unity `.meta` file completeness | Scan `NH44/Assets/` | **Passed** | Zero missing `.meta` files |
| `live-preview/server.py --selftest-abi` | Requires `libnh44_sim.so` | **Blocked** | Linux `.so` not present; Blood compiler not installed |
| Blood `blood check` / `blood test` | Requires `blood` compiler | **Blocked** | `blood` CLI not installed on VM |
| Unity `6000.7.1f1` compile & Edit/Play Mode tests | Requires Unity Editor | **Blocked** | Unity Editor not installed on VM |
| Blender `bpy` asset validation | Requires Blender | **Blocked** | Blender not installed on VM |
| GPU / FPS / Frame-time profiling | Requires GPU + Unity | **Blocked** | No GPU present on VM |
