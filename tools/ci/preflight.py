#!/usr/bin/env python3
"""
NH44 reproducible repository preflight check (zero external dependencies).
Runs every check executable without Unity Editor, Blender, or Blood compiler.

Usage:
    python3 tools/ci/preflight.py
"""

from __future__ import annotations

import filecmp
import json
import py_compile
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def check_json_and_parity() -> list[str]:
    errs = []
    root_reg = REPO / "FICTIONAL_NAMING_REGISTRY.json"
    sa_reg = REPO / "NH44/Assets/StreamingAssets/FICTIONAL_NAMING_REGISTRY.json"
    asset_reg = REPO / "ASSET_REGISTRY.json"

    for p in (root_reg, sa_reg, asset_reg):
        try:
            json.loads(p.read_text(encoding="utf-8"))
        except Exception as e:
            errs.append(f"invalid_json:{p.relative_to(REPO)}:{e}")

    if root_reg.exists() and sa_reg.exists() and not filecmp.cmp(root_reg, sa_reg, shallow=False):
        errs.append("streaming_assets_fictional_registry_mismatch")

    tr_w = REPO / "training/nh44_mlp_weights.bin"
    sa_w = REPO / "NH44/Assets/StreamingAssets/nh44_mlp_weights.bin"
    if tr_w.exists() and sa_w.exists() and not filecmp.cmp(tr_w, sa_w, shallow=False):
        errs.append("streaming_assets_mlp_weights_mismatch")
    return errs


def check_meta_files() -> list[str]:
    errs = []
    assets_dir = REPO / "NH44/Assets"
    for item in assets_dir.rglob("*"):
        if item.suffix == ".meta":
            continue
        meta = item.with_name(item.name + ".meta")
        if not meta.exists():
            errs.append(f"missing_meta:{item.relative_to(REPO)}")
    return errs


def check_python_syntax() -> list[str]:
    errs = []
    for folder in ("tools", "training", "live-preview"):
        for py in (REPO / folder).rglob("*.py"):
            try:
                py_compile.compile(str(py), doraise=True)
            except Exception as e:
                errs.append(f"py_syntax:{py.relative_to(REPO)}:{e}")
    return errs


def check_registry_ids() -> list[str]:
    errs = []
    reg = json.loads((REPO / "FICTIONAL_NAMING_REGISTRY.json").read_text(encoding="utf-8"))
    all_ids = {reg["currency"]["internal_id"]}
    for section in ("highways", "supernatural_regions", "cities", "landmarks", "organizations", "protagonists"):
        for item in reg.get(section, []):
            all_ids.add(item["internal_id"])

    vs_cs = (REPO / "NH44/Assets/Scripts/Core/KeshvaraVerticalSliceDescriptor.cs").read_text(encoding="utf-8")
    for iid in re.findall(r'"((?:city|road|org|poi)\.[a-z0-9_]+)"', vs_cs):
        if iid not in all_ids:
            errs.append(f"unknown_vertical_slice_id:{iid}")

    city_map = {c["city_id"]: c["internal_id"] for c in reg["cities"]}
    reg_cs = (REPO / "NH44/Assets/Scripts/Core/CorridorRegionRegistry.cs").read_text(encoding="utf-8")
    pairs = [(int(cid), iid) for cid, iid in re.findall(r'CityId\s*=\s*(\d+),\s*InternalId\s*=\s*"(city\.[a-z0-9_]+)"', reg_cs)]
    if len(pairs) != 12:
        errs.append(f"corridor_region_count:{len(pairs)}!=12")
    for cid, iid in pairs:
        if city_map.get(cid) != iid:
            errs.append(f"corridor_region_mismatch:{cid}:{iid}")
    return errs


def check_subprocesses() -> list[str]:
    errs = []
    cmds = [
        [sys.executable, str(REPO / "tools/blender/validate_asset_report.py"), "--registry", str(REPO / "ASSET_REGISTRY.json")],
        [sys.executable, str(REPO / "training/train_npc_mlp.py"), "--verify-only", str(REPO / "training/nh44_mlp_weights.bin")],
    ]
    for cmd in cmds:
        proc = subprocess.run(cmd, capture_output=True, text=True)
        if proc.returncode != 0:
            errs.append(f"subprocess_failed:{' '.join(cmd)}:{proc.stderr.strip()}")
    return errs


def main() -> int:
    checks = [
        ("JSON & StreamingAssets parity", check_json_and_parity),
        ("Unity .meta completeness", check_meta_files),
        ("Python syntax", check_python_syntax),
        ("Registry ID consistency", check_registry_ids),
        ("Asset validator & MLP weights", check_subprocesses),
    ]
    all_errors: list[str] = []
    for label, fn in checks:
        errs = fn()
        status = "PASSED" if not errs else f"FAILED ({len(errs)})"
        print(f"[PREFLIGHT] {label}: {status}")
        all_errors.extend(errs)

    if all_errors:
        for e in all_errors:
            print(f"  ERR: {e}", file=sys.stderr)
        return 1
    print("[PREFLIGHT] All headless repository checks PASSED.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
