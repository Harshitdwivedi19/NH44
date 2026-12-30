#!/usr/bin/env python3
"""
Repeatable Blender (bpy) generator for the Vahan Works Utility Sedan (original design).
Metric scale, ground-contact wheel pivots (Wheel_FL/FR/RL/RR), and collision proxy.

Usage:
    blender --background --python tools/blender/generators/gen_vahan_sedan.py -- \
        --out build/assets/vahan_sedan
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

try:
    import bpy  # type: ignore
except ImportError:
    bpy = None


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Generate Vahan Works original sedan (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.4):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def add_box(name: str, loc, dim, mat):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    return obj


def build_sedan() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    paint_mat = make_mat("M_VahanPaint", (0.76, 0.78, 0.80, 1.0), metallic=0.45, roughness=0.25)
    glass_mat = make_mat("M_VahanGlass", (0.09, 0.14, 0.20, 1.0), metallic=0.10, roughness=0.08)
    rubber_mat = make_mat("M_TireRubber", (0.06, 0.06, 0.07, 1.0), metallic=0.0, roughness=0.88)
    trim_mat = make_mat("M_VahanTrim", (0.14, 0.15, 0.17, 1.0), metallic=0.20, roughness=0.60)
    head_mat = make_mat("M_Headlamp", (0.98, 0.96, 0.88, 1.0), metallic=0.0, roughness=0.12)
    tail_mat = make_mat("M_Taillamp", (0.78, 0.10, 0.08, 1.0), metallic=0.0, roughness=0.18)

    # Lower body (4.35m long x 1.78m wide)
    add_box("Body_Chassis", (0.0, 0.0, 0.68), (1.78, 4.35, 0.64), paint_mat)
    # Cabin greenhouse
    add_box("Body_Cabin", (0.0, -0.18, 1.24), (1.52, 2.15, 0.54), glass_mat)
    # Roof cap
    add_box("Body_Roof", (0.0, -0.22, 1.52), (1.44, 1.78, 0.08), paint_mat)
    # Bumpers
    add_box("Bumper_Front", (0.0, 2.18, 0.44), (1.76, 0.16, 0.28), trim_mat)
    add_box("Bumper_Rear", (0.0, -2.18, 0.46), (1.76, 0.16, 0.30), trim_mat)

    # Lights
    for sx in (-0.62, 0.62):
        add_box(f"Headlamp_{'L' if sx < 0 else 'R'}", (sx, 2.17, 0.74), (0.36, 0.06, 0.16), head_mat)
        add_box(f"Taillamp_{'L' if sx < 0 else 'R'}", (sx, -2.17, 0.78), (0.38, 0.06, 0.14), tail_mat)

    # Functional wheel pivots (radius 0.33m, touching z=0)
    wheel_coords = {
        "Wheel_FL": (-0.82, 1.32, 0.33),
        "Wheel_FR": (0.82, 1.32, 0.33),
        "Wheel_RL": (-0.82, -1.32, 0.33),
        "Wheel_RR": (0.82, -1.32, 0.33),
    }
    for name, loc in wheel_coords.items():
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.33, depth=0.22, location=loc, rotation=(0.0, 1.5708, 0.0))
        wheel = bpy.context.active_object
        wheel.name = name
        wheel.data.materials.append(rubber_mat)

    col = add_box("Vehicle_Col", (0.0, 0.0, 0.85), (1.82, 4.42, 1.52), trim_mat)
    col.hide_render = True


def main() -> int:
    if bpy is None:
        print("ERROR: Run inside Blender: blender --background --python gen_vahan_sedan.py -- --out <dir>", file=sys.stderr)
        return 2
    args = parse_args()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    build_sedan()
    blend_path = out_dir / "veh_vahan_sedan.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"[NH44][Blender] Saved {blend_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
