#!/usr/bin/env python3
"""
Headless Blender-to-Unity asset validation & FBX export automation for NH44.

Usage:
    blender --background path/to/asset.blend --python tools/blender/export_asset.py -- \
        --asset-id prop.keshvara_tea_cart --out build/exports --max-tris 15000 --generate-lods

Emits:
    <out>/<asset-id>.fbx
    <out>/<asset-id>.report.json
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

try:
    import bpy  # type: ignore
except ImportError:
    bpy = None


def parse_args() -> argparse.Namespace:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser(description="NH44 headless Blender-to-Unity exporter")
    p.add_argument("--asset-id", required=True, help="Immutable asset ID from ASSET_REGISTRY.json")
    p.add_argument("--out", required=True, help="Output directory for FBX and JSON report")
    p.add_argument("--max-tris", type=int, default=50000, help="Triangle budget for LOD0")
    p.add_argument("--generate-lods", action="store_true", help="Create decimated LOD1/LOD2 duplicates")
    return p.parse_args(argv)


def triangle_count(obj) -> int:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    eval_obj.to_mesh_clear()
    return count


def validate_scene(args: argparse.Namespace) -> dict:
    errors = []
    warnings = []
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        errors.append("no_mesh_objects_in_scene")

    unit_settings = bpy.context.scene.unit_settings
    if unit_settings.system != "METRIC" or abs(unit_settings.scale_length - 1.0) > 1e-4:
        warnings.append(f"non_metric_or_scaled_units:{unit_settings.system}:{unit_settings.scale_length}")

    total_tris = 0
    mesh_reports = []
    for obj in meshes:
        tris = triangle_count(obj)
        total_tris += tris
        unapplied_scale = any(abs(s - 1.0) > 1e-3 for s in obj.scale)
        has_uv = len(obj.data.uv_layers) > 0
        has_mat = len(obj.data.materials) > 0
        if unapplied_scale:
            warnings.append(f"unapplied_scale:{obj.name}")
        if not has_uv:
            warnings.append(f"missing_uv:{obj.name}")
        if not has_mat:
            warnings.append(f"missing_material:{obj.name}")
        mesh_reports.append({
            "name": obj.name,
            "triangles": tris,
            "has_uv": has_uv,
            "material_count": len(obj.data.materials),
            "scale": [round(s, 4) for s in obj.scale],
        })

    if total_tris > args.max_tris:
        errors.append(f"triangle_budget_exceeded:{total_tris}>{args.max_tris}")

    return {
        "asset_id": args.asset_id,
        "blender_version": bpy.app.version_string,
        "unit_system": unit_settings.system,
        "scale_length": unit_settings.scale_length,
        "mesh_count": len(meshes),
        "total_triangles": total_tris,
        "max_triangles": args.max_tris,
        "errors": errors,
        "warnings": warnings,
        "meshes": mesh_reports,
        "status": "failed" if errors else "passed",
    }


def maybe_generate_lods() -> list[str]:
    created = []
    sources = [o for o in list(bpy.context.scene.objects) if o.type == "MESH" and "_LOD" not in o.name]
    for src in sources:
        for lod_idx, ratio in ((1, 0.5), (2, 0.25)):
            dup = src.copy()
            dup.data = src.data.copy()
            dup.name = f"{src.name}_LOD{lod_idx}"
            bpy.context.collection.objects.link(dup)
            mod = dup.modifiers.new(name=f"Decimate_LOD{lod_idx}", type="DECIMATE")
            mod.ratio = ratio
            created.append(dup.name)
    return created


def main() -> int:
    if bpy is None:
        print("ERROR: Must be executed inside Blender (`blender --background ... --python export_asset.py`).", file=sys.stderr)
        return 2

    args = parse_args()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    report = validate_scene(args)
    if args.generate_lods and not report["errors"]:
        report["generated_lods"] = maybe_generate_lods()

    fbx_path = out_dir / f"{args.asset_id}.fbx"
    if not report["errors"]:
        bpy.ops.export_scene.fbx(
            filepath=str(fbx_path),
            use_selection=False,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z",
            axis_up="Y",
            bake_space_transform=True,
            mesh_smooth_type="FACE",
            use_mesh_modifiers=True,
            add_leaf_bones=False,
        )
        report["fbx_path"] = str(fbx_path)

    report_path = out_dir / f"{args.asset_id}.report.json"
    report_path.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"[NH44][Blender] {args.asset_id}: {report['status']} -> {report_path}")
    return 1 if report["errors"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
