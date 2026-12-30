# NH44 — Performance Budgets

> **Policy:** Never invent hardware capabilities or unmeasured results. Separate *target budgets* from *measured values*.

## 1. Verified Audit Environment (Non-GPU Dev VM)
- CPU: 4-core x86_64 Linux
- RAM: 15 GiB
- GPU / VRAM: None (headless CPU VM; rendering benchmarks **Blocked** here)

## 2. Historical Measurements (Recorded in `README.md`, NOT Re-run on This VM)
These figures are carried verbatim from the repository `README.md` (Windows x86-64, single-threaded C# P/Invoke):
- Population tick (`nh44_sim.dll`):
  - 100 NPCs: `0.003 ms/tick`
  - 10,000 NPCs: `0.728 ms/tick`
  - 100,000 NPCs: `6.822 ms/tick`
- Neural MLP (`64->64->32->24`, 7,032 FP32 params):
  - `10.84 µs/inference` (`92,229` inferences/sec)
  - 200 active NLOD 0/1 NPCs (`720` inf/sec): `7.81 ms/sec` (`0.781%` of 1 CPU core)

## 3. Target Vertical Slice Budgets (Pending Hardware Tier Confirmation)
| Metric | Provisional Target (60 FPS = 16.67 ms) | Measured Status |
|---|---|---|
| Total CPU frame time | ≤ 12.0 ms | Not executed |
| Total GPU frame time | ≤ 12.0 ms | Blocked (no GPU) |
| Blood simulation tick (1,200 NPCs) | ≤ 0.5 ms | Not executed on Linux |
| Neural inference batch (active NLOD 0/1) | ≤ 0.5 ms/frame | Not executed on Linux |
| GC allocation during steady gameplay | ~0 B/frame (pooled) | Not executed |
