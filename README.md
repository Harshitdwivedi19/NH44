# NH44 — A Living World

An experimental open-world simulation and game prototype along the **Delhi–Chandigarh NH-44 corridor**, combining:

- **Blood (`0.0.25`) native simulation & neural inference core** ([nh44-sim/](nh44-sim/))
- **Unity (`6000.7.1f1`, URP) playable host** ([NH44/](NH44/))
- **Live web corridor monitor** ([live-preview/](live-preview/)) powered directly by the compiled Blood DLL (`nh44_sim.dll`)

> **Early prototype:** Blood is pre-alpha (no backward compatibility before 1.0). Neural MLP weights in `neural.blood` are currently baseline rule-seeded FP32 weights, not yet PyTorch-trained.

## Architecture

| Path | Contents |
|---|---|
| `nh44-sim/lib.blood` | 12-city NH-44 corridor (`Delhi`, `Gurugram`, `Noida`, `Sonipat`, `Murthal`, `Panipat`, `Karnal`, `Kurukshetra`, `Ambala`, `Chandigarh`, `Mohali`, `Panchkula`), autonomous NPC society, Arjun Sharma demo profile, and AI Laboratory policy levers |
| `nh44-sim/neural.blood` | Hybrid neural NPC engine: `64 -> 64 (ReLU) -> 32 (ReLU) -> 24 (logits + softmax)` MLP (**7,032 FP32 params / 27.5 KiB**) and NLOD tiers `0–3` with importance override |
| `live-preview/` | Local PowerShell HTTP host + interactive HTML5 canvas dashboard ticking `nh44_sim.dll` live at `http://localhost:4444/` |
| `NH44/Assets/Scripts/` | Unity C# P/Invoke bridge (`Nh44Native.cs`), single-source palette (`Palette.cs`), corridor controller (`Nh44WorldController.cs`), and uGUI HUD (`Nh44Hud.cs`) |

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
```powershell
cd nh44-sim
blood test
blood check
blood build nh44_sim --emit cdylib --emit-header dist\nh44_sim.h -o dist\nh44_sim.dll
```

Copy the built DLL into Unity:
```powershell
Copy-Item nh44-sim\dist\nh44_sim.dll NH44\Assets\Plugins\x86_64\nh44_sim.dll -Force
```

### 2. Live NH-44 Corridor Monitor
```powershell
powershell -ExecutionPolicy Bypass -File live-preview\server.ps1 -Port 4444 -NpcCount 1200
```
Open `http://localhost:4444/` in your browser.

### 3. Unity Project
Open `NH44/` in Unity Hub using **Unity `6000.7.1f1`**.
