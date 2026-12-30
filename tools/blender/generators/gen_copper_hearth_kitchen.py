#!/usr/bin/env python3
"""
Repeatable Blender (bpy) generator for the Keshvara Copper Hearth Highway Kitchen
(exterior shell + accessible interior floor/counter/seating + doorway opening).
Metric scale, origin at ground contact (0, 0, 0).

Usage:
    blender --background --python tools/blender/generators/gen_copper_hearth_kitchen.py -- \
        --out build/assets/copper_hearth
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
    p = argparse.ArgumentParser(description="Generate Copper Hearth Highway Kitchen (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.72):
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


def build_kitchen() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    plaster_mat = make_mat("M_LimestonePlaster", (0.76, 0.72, 0.65, 1.0), 0.0, 0.85)
    brick_mat = make_mat("M_TerracottaRoof", (0.58, 0.28, 0.20, 1.0), 0.0, 0.78)
    concrete_mat = make_mat("M_FloorConcrete", (0.48, 0.47, 0.44, 1.0), 0.0, 0.88)
    copper_mat = make_mat("M_CopperSign", (0.74, 0.42, 0.16, 1.0), 0.75, 0.35)
    wood_mat = make_mat("M_TableWood", (0.36, 0.22, 0.12, 1.0), 0.0, 0.74)

    # Accessible 12m x 8m apron & floor slab
    add_box("Apron_Slab", (0.0, 0.0, 0.08), (14.0, 11.0, 0.16), concrete_mat)
    # Walls with open front doorway (2.4m wide) so player can enter the interior
    add_box("Wall_Back", (0.0, 3.85, 2.0), (11.6, 0.30, 3.8), plaster_mat)
    add_box("Wall_Left", (-5.65, 0.0, 2.0), (0.30, 7.7, 3.8), plaster_mat)
    add_box("Wall_Right", (5.65, 0.0, 2.0), (0.30, 7.7, 3.8), plaster_mat)
    add_box("Wall_Front_L", (-3.4, -3.85, 2.0), (4.5, 0.30, 3.8), plaster_mat)
    add_box("Wall_Front_R", (3.4, -3.85, 2.0), (4.5, 0.30, 3.8), plaster_mat)
    add_box("Wall_DoorHeader", (0.0, -3.85, 3.25), (2.4, 0.30, 1.3), plaster_mat)

    # Overhanging highway canopy & fascia sign board
    add_box("Roof_Canopy", (0.0, -0.4, 4.10), (13.4, 10.6, 0.38), brick_mat)
    add_box("Sign_Fascia", (0.0, -5.65, 4.65), (7.6, 0.22, 1.05), copper_mat)

    # Interior counter & dining tables
    add_box("Interior_Counter", (0.0, 2.4, 0.62), (7.2, 0.85, 0.96), concrete_mat)
    for tx in (-3.0, 0.0, 3.0):
        add_box(f"Table_{tx:+.0f}", (tx, -0.8, 0.56), (1.6, 0.9, 0.78), wood_mat)


def main() -> int:
    if bpy is None:
        print("ERROR: Run inside Blender: blender --background --python gen_copper_hearth_kitchen.py -- --out <dir>", file=sys.stderr)
        return 2
    args = parse_args()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    build_kitchen()
    blend_path = out_dir / "env_keshvara_copper_hearth.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"[NH44][Blender] Saved {blend_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
