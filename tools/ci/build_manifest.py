#!/usr/bin/env python3
"""
Generates a reproducible NH44 build & release readiness manifest in JSON.
Records verified source revision, Unity version, asset license gates, and
never fabricates runtime/GPU/standalone build test outcomes.

Usage:
    python3 tools/ci/build_manifest.py --out build_manifest.json
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def git_out(*args: str) -> str:
    proc = subprocess.run(["git", *args], cwd=REPO, capture_output=True, text=True)
    return proc.stdout.strip() if proc.returncode == 0 else "unknown"


def read_unity_version() -> str:
    pv = REPO / "NH44/ProjectSettings/ProjectVersion.txt"
    if not pv.exists():
        return "unknown"
    for line in pv.read_text(encoding="utf-8").splitlines():
        if line.startswith("m_EditorVersion:"):
            return line.split(":", 1)[1].strip()
    return "unknown"


def summarize_asset_gates() -> dict:
    reg = json.loads((REPO / "ASSET_REGISTRY.json").read_text(encoding="utf-8"))
    assets = reg.get("assets", [])
    blockers = []
    for a in assets:
        if a.get("commercial_use") in ("review_required", "remove_before_release", "unknown"):
            blockers.append({
                "asset_id": a.get("asset_id"),
                "commercial_use": a.get("commercial_use"),
                "review_status": a.get("review_status"),
            })
    return {
        "total_registered_assets": len(assets),
        "commercial_release_blockers": blockers,
    }


def main() -> int:
    p = argparse.ArgumentParser(description="Generate NH44 build manifest JSON")
    p.add_argument("--out", default="", help="Optional output JSON path (defaults to stdout)")
    args = p.parse_args()

    manifest = {
        "codename": "NH44",
        "codename_commercial_approved": False,
        "generated_at_utc": datetime.now(timezone.utc).isoformat(),
        "git_branch": git_out("branch", "--show-current"),
        "git_commit": git_out("rev-parse", "HEAD"),
        "git_short_commit": git_out("rev-parse", "--short", "HEAD"),
        "git_dirty": bool(git_out("status", "--porcelain")),
        "unity_version": read_unity_version(),
        "render_pipeline": "URP 17.7.0",
        "fictional_registry_present": (REPO / "FICTIONAL_NAMING_REGISTRY.json").exists(),
        "asset_licensing": summarize_asset_gates(),
        "standalone_build_status": "not_executed_no_unity_editor",
        "gpu_benchmark_status": "blocked_no_gpu",
        "legal_ip_review_status": "pending_external_review",
    }

    text = json.dumps(manifest, indent=2)
    if args.out:
        out_path = Path(args.out)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_text(text + "\n", encoding="utf-8")
        print(f"[BUILD_MANIFEST] Wrote {out_path}")
    else:
        print(text)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
