#!/usr/bin/env python3
"""
Standalone asset registry & Blender export report validator for NH44.
Works without Blender or Unity installed so CI and headless VMs can enforce
provenance, licensing, and technical asset budgets.

Usage:
    python3 tools/blender/validate_asset_report.py --registry ASSET_REGISTRY.json
    python3 tools/blender/validate_asset_report.py --registry ASSET_REGISTRY.json --report path/to/asset.report.json
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

REQUIRED_REGISTRY_FIELDS = (
    "asset_id",
    "path",
    "creator",
    "source",
    "license",
    "commercial_use",
    "attribution_required",
    "modification_allowed",
    "redistribution_restrictions",
    "ai_generated",
    "quality_class",
    "review_status",
)

VALID_QUALITY_CLASSES = {
    "Blockout",
    "Prototype",
    "Gameplay-ready",
    "Art-review candidate",
    "Production-approved",
}


def validate_registry(registry_path: Path) -> tuple[list[str], list[str], int]:
    errors: list[str] = []
    warnings: list[str] = []
    data = json.loads(registry_path.read_text(encoding="utf-8"))
    assets = data.get("assets", [])
    seen_ids: set[str] = set()

    for idx, entry in enumerate(assets):
        aid = entry.get("asset_id", f"<index:{idx}>")
        if aid in seen_ids:
            errors.append(f"duplicate_asset_id:{aid}")
        seen_ids.add(aid)

        for field in REQUIRED_REGISTRY_FIELDS:
            if field not in entry:
                errors.append(f"missing_field:{aid}:{field}")

        qclass = entry.get("quality_class")
        if qclass not in VALID_QUALITY_CLASSES:
            errors.append(f"invalid_quality_class:{aid}:{qclass}")

        if entry.get("commercial_use") in ("review_required", "remove_before_release", "unknown"):
            warnings.append(f"commercial_release_gate:{aid}:{entry.get('commercial_use')}")

    return errors, warnings, len(assets)


def validate_export_report(report_path: Path) -> list[str]:
    errors: list[str] = []
    report = json.loads(report_path.read_text(encoding="utf-8"))
    if report.get("status") != "passed":
        errors.append(f"export_report_failed:{report.get('asset_id')}:{report.get('errors')}")
    if report.get("total_triangles", 0) > report.get("max_triangles", 0):
        errors.append(f"tri_budget_exceeded:{report.get('asset_id')}")
    return errors


def main() -> int:
    p = argparse.ArgumentParser(description="Validate NH44 ASSET_REGISTRY.json and Blender export reports")
    p.add_argument("--registry", default="ASSET_REGISTRY.json", help="Path to ASSET_REGISTRY.json")
    p.add_argument("--report", action="append", default=[], help="Optional Blender .report.json files")
    args = p.parse_args()

    errors, warnings, count = validate_registry(Path(args.registry))
    for rep in args.report:
        errors.extend(validate_export_report(Path(rep)))

    print(f"[NH44][AssetValidator] Checked {count} registered asset(s): {len(errors)} error(s), {len(warnings)} warning(s)")
    for w in warnings:
        print(f"  WARN: {w}")
    for e in errors:
        print(f"  ERR:  {e}", file=sys.stderr)
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
