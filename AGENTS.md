# NH44 — Agent Instructions

## Default Project Skills

Always consult and apply skills installed under `.agents/skills/` before executing repository tasks:

- **graphify** (`.agents/skills/graphify/SKILL.md`): Use for codebase architecture questions, file relationships, cross-file tracing, and knowledge graph queries. If `graphify-out/graph.json` exists, query it first before raw file searches.

## Package-Specific Instructions

- `nh44-sim/`: See `nh44-sim/AGENTS.md` for Blood package rules (`blood check`, `blood test`).

## Engineering & Legal Compliance Rules

1. Never use real-world city names, highway designations, commercial brands, or landmark names for public-facing content; always resolve display names through `FICTIONAL_NAMING_REGISTRY.json`.
2. Track every asset's source, license, and AI-generation status in `ASSET_REGISTRY.json`.
3. Never fabricate test results, build outputs, or performance measurements. Distinguish **Passed**, **Failed**, **Blocked**, and **Not executed**.
4. Preserve working functionality and avoid destructive operations without explicit authorization.
