# NH44 — A Living World

An experimental open-world simulation and game prototype along the **Delhi–Chandigarh NH-44 corridor**, combining:

- **Blood (`0.0.25`) native simulation & neural inference core** ([nh44-sim/](nh44-sim/))
- **Unity (`6000.7.1f1`, URP) playable host** ([NH44/](NH44/))
- **Live web corridor monitor** ([live-preview/](live-preview/)) powered directly by the compiled Blood DLL (`nh44_sim.dll`)
- **Pure-Python / PyTorch MLP trainer** ([training/train_npc_mlp.py](training/train_npc_mlp.py)) exporting Blood-compatible FP32 weights (`28,128` bytes)

> **Early prototype:** Blood is pre-alpha (no backward compatibility before 1.0). Both Unity and the live preview fall back to `nh44_neural_init_baseline_weights` when no trained `nh44_mlp_weights.bin` is present.

## Architecture

| Path | Contents |
|---|---|
| `nh44-sim/lib.blood` | 12-city NH-44 corridor (`Delhi`, `Gurugram`, `Noida`, `Sonipat`, `Murthal`, `Panipat`, `Karnal`, `Kurukshetra`, `Ambala`, `Chandigarh`, `Mohali`, `Panchkula`), autonomous NPC society, Arjun Sharma demo profile, and AI Laboratory policy levers |
| `nh44-sim/world.blood` | Authoritative world building in Blood: `CityProfile`, **30 NH-44 landmarks** (dhabas, toll plazas, IT hubs, heritage sites, transit, markets, anomalies), **12-edge road graph**, day/night/weather atmosphere sampler, and nearest-landmark queries |
| `nh44-sim/neural.blood` | Hybrid neural NPC engine: `64 -> 64 (ReLU) -> 32 (ReLU) -> 24 (logits + softmax)` MLP (**7,032 FP32 params / 27.5 KiB**), NLOD tiers `0–3` with importance override, and Blood-native feature extraction |
| `training/train_npc_mlp.py` | Zero-dependency Python SGD trainer (auto-uses PyTorch if installed) matching `neural.blood`'s exact flat FP32 layout and `exp_approx` verification; exports `training/nh44_mlp_weights.bin` |
| `live-preview/` | Local PowerShell HTTP host (auto-locates `nh44_sim.dll` and optional `nh44_mlp_weights.bin`) + interactive HTML5 canvas dashboard with live **Neural MLP & NLOD** inspector at `http://localhost:4444/` |
| `NH44/Assets/Scripts/` | Unity C# P/Invoke bridge (`Nh44Native.cs`, including neural/NLOD bindings), single-source palette (`Palette.cs`), corridor controller (`Nh44WorldController.cs`), and throttled uGUI HUD (`Nh44Hud.cs`) |
| `NH44/Assets/Scenes/SampleScene.unity` | Pre-wired `NH44_Bootstrap` GameObject (`Nh44WorldController` + `Nh44Hud`) and `Main Camera` `far clip plane: 3500` |

## Measured Benchmarks (Windows x86-64, single-threaded C# P/Invoke)

- **Population tick (`nh44_sim.dll`):**
  - 100 NPCs: `0.003 ms/tick`
  - 10,000 NPCs: `0.728 ms/tick`
  - 100,000 NPCs: `6.822 ms/tick`
- **Neural MLP (`64->64->32->24`, 7,032 FP32 params):**
  - `10.84 us/inference` (`92,229` inferences/sec)
  - 200 active NLOD 0/1 NPCs (`720` inf/sec): `7.81 ms/sec` (`0.781%` of 1 CPU core)

## Build & Run

### 1. Blood simulation library

**macOS (`libnh44_sim.dylib`):**
```bash
cd nh44-sim
blood test
blood check
blood build nh44_sim --emit cdylib --emit-header dist/nh44_sim.h -o dist/libnh44_sim.dylib
mkdir -p ../NH44/Assets/Plugins/macOS
cp dist/libnh44_sim.dylib ../NH44/Assets/Plugins/macOS/libnh44_sim.dylib
cd ..
```

**Windows (`nh44_sim.dll`):**
```powershell
cd nh44-sim
blood test
blood check
blood build nh44_sim --emit cdylib --emit-header dist\nh44_sim.h -o dist\nh44_sim.dll
Copy-Item dist\nh44_sim.dll ..\NH44\Assets\Plugins\x86_64\nh44_sim.dll -Force
cd ..
```

### 2. Train / verify neural MLP weights (optional)
```bash
python3 training/train_npc_mlp.py --out training/nh44_mlp_weights.bin
mkdir -p NH44/Assets/StreamingAssets
cp training/nh44_mlp_weights.bin NH44/Assets/StreamingAssets/nh44_mlp_weights.bin
```
If you skip copying to `StreamingAssets`, Unity falls back cleanly to `nh44_neural_init_baseline_weights`.

### 3. Live NH-44 Corridor Monitor

**macOS / Linux / Windows (Python, auto-discovers `.dylib` / `.so` / `.dll`):**
```bash
python3 live-preview/server.py --port 4444 --npc-count 1200
```

**Windows (PowerShell legacy host):**
```powershell
powershell -ExecutionPolicy Bypass -File live-preview\server.ps1 -Port 4444 -NpcCount 1200
```
Open `http://localhost:4444/` in your browser. Both hosts auto-pick up `training/nh44_mlp_weights.bin` and Blood's `nh44_extract_npc_features` once rebuilt.

### 4. Unity Project (with Unity CLI `1.0+` / Pipeline `1.2.0`)
**macOS one-command workflow** (builds `libnh44_sim.dylib`, verifies `.meta` files, and opens Unity ready for Pipeline CLI):
```bash
./scripts/dev-mac.sh all       # blood + verify + open --until-ready
./scripts/dev-mac.sh preview   # start live corridor monitor at http://localhost:4444/
./scripts/dev-mac.sh status    # inspect running Unity Editor via Pipeline CLI
```
Or open `NH44/` in Unity Hub using **Unity `6000.7.1f1`**, open `Assets/Scenes/SampleScene.unity`, and press **Play**.
