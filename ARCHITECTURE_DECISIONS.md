# NH44 — Architecture Decision Records (ADR)

## ADR-001: Keep URP (`17.7.0`) Until Hardware & HDRP Benchmark Justify Migration
- **Context:** Project currently ships on Unity `6000.7.1f1` with URP `17.7.0`. This VM has no GPU and no Unity Editor.
- **Decision:** Retain URP during Milestones 0–2. Do not migrate to HDRP blindly without a target GPU, Unity Editor verification, and documented shader/asset compatibility check.
- **Trade-offs:** URP is lighter and more portable across hardware tiers; HDRP offers higher-end volumetric/GI features later if justified.

## ADR-002: Keep Blood (`0.0.25`) Isolated Behind `Nh44Native` C ABI v1
- **Context:** Blood is pre-alpha (`0.0.25`), the `blood` compiler is not installed on this Linux VM, and `.dll`/`.dylib` prebuilt binaries are committed.
- **Decision:** Do not modify `.blood` files until the compiler is available. Keep Blood strictly behind the `Nh44Native` P/Invoke boundary with deterministic C# fallback.
- **Trade-offs:** Prevents breaking existing Windows/macOS builds; requires matching `blood` toolchain before adding Linux `.so` or ABI v2 fields.

## ADR-003: Decouple Fictional Display Names via `FICTIONAL_NAMING_REGISTRY.json`
- **Context:** Legacy prototype code/docs contain real-world cities, landmarks, and highway designations.
- **Decision:** Introduce `FICTIONAL_NAMING_REGISTRY.json` mapping immutable `internal_id` and legacy numeric IDs to provisional fictional display names.
- **Trade-offs:** Allows safe renaming without breaking save IDs or Blood ABI v1 compatibility.

## ADR-004: Default Project Skills via `AGENTS.md` + `.agents/skills/`
- **Context:** User requested using skills in this project folder by default and adding `https://github.com/Graphify-Labs/graphify.git`.
- **Decision:** Vendored `graphify` skill into `.agents/skills/graphify/`, registered it via `save_skill`, and documented default usage in root `AGENTS.md`.
