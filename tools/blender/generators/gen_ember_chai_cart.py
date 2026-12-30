#!/usr/bin/env python3
"""
Repeatable Blender (bpy) generator for the Keshvara Ember Chai Cart hero prop.
Origin at ground contact (0, 0, 0), metric units (1 Blender unit = 1m).
Original fictional design — no real-world branding.

Usage:
    blender --background --python tools/blender/generators/gen_ember_chai_cart.py -- \
        --out build/assets/keshvara_tea_cart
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
    p = argparse.ArgumentParser(description="Generate Keshvara Ember Chai Cart (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.65):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def add_box(name: str, loc: tuple[float, float, float], dim: tuple[float, float, float], mat):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (dim[0], dim[1], dim[2])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    return obj


def add_cyl(name: str, loc: tuple[float, float, float], radius: float, depth: float, mat, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


def build_tea_cart() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    wood_mat = make_mat("M_CartWood", (0.34, 0.21, 0.12, 1.0), metallic=0.0, roughness=0.78)
    steel_mat = make_mat("M_CounterSteel", (0.72, 0.74, 0.76, 1.0), metallic=0.85, roughness=0.32)
    brass_mat = make_mat("M_KettleBrass", (0.78, 0.56, 0.22, 1.0), metallic=0.90, roughness=0.28)
    canopy_mat = make_mat("M_CanopyOchre", (0.72, 0.36, 0.10, 1.0), metallic=0.0, roughness=0.85)
    rubber_mat = make_mat("M_WheelRubber", (0.08, 0.08, 0.09, 1.0), metallic=0.0, roughness=0.88)

    # Chassis & counter (2.1m x 0.95m)
    add_box("Cart_CounterBase", (0.0, 0.62, 0.0), (2.10, 0.95, 0.72), wood_mat)
    add_box("Cart_CounterTop", (0.0, 0.99, 0.0), (2.18, 1.02, 0.05), steel_mat)
    add_box("Cart_LowerShelf", (0.0, 0.26, 0.0), (1.92, 0.80, 0.04), wood_mat)

    # Canopy poles & pitched tarp roof
    for sx in (-0.98, 0.98):
        for sy in (-0.42, 0.42):
            add_cyl(f"Pole_{sx:+.1f}_{sy:+.1f}", (sx, sy, 1.56), 0.024, 1.18, steel_mat)
    add_box("Cart_CanopyRoof", (0.0, 0.0, 2.18), (2.36, 1.24, 0.07), canopy_mat)

    # Four spoked-style cart wheels with proper ground contact (z = 0.28)
    for idx, (wx, wy) in enumerate(((-0.78, -0.50), (0.78, -0.50), (-0.78, 0.50), (0.78, 0.50))):
        add_cyl(f"Wheel_{idx}", (wx, wy, 0.28), 0.28, 0.07, rubber_mat, rot=(1.5708, 0.0, 0.0))

    # Burner pot, brass kettle, and glass jar props
    add_box("Stove_Frame", (-0.52, 0.0, 1.08), (0.48, 0.40, 0.14), steel_mat)
    add_cyl("Chai_Kettle", (-0.52, 0.0, 1.28), 0.15, 0.26, brass_mat)
    add_cyl("Sugar_Jar", (0.18, -0.18, 1.12), 0.08, 0.20, steel_mat)
    add_cyl("Cup_Stack", (0.46, 0.10, 1.11), 0.06, 0.18, brass_mat)

    # Collision proxy mesh for Unity import convention (_Col)
    col = add_box("Cart_Col", (0.0, 0.0, 1.10), (2.36, 1.24, 2.20), wood_mat)
    col.hide_render = True


def main() -> int:
    if bpy is None:
        print("ERROR: Run inside Blender: blender --background --python gen_ember_chai_cart.py -- --out <dir>", file=sys.stderr)
        return 2
    args = parse_args()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    build_tea_cart()
    blend_path = out_dir / "prop_keshvara_tea_cart.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"[NH44][Blender] Saved {blend_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
