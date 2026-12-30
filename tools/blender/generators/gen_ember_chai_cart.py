#!/usr/bin/env python3
"""
Showcase-quality repeatable Blender (bpy) generator for the Keshvara Ember Chai Cart.
Features beveled hardwood joinery, slatted side panels, spoked iron wheels, rolled steel
counter, scalloped striped canopy on fluted poles, hanging brass lanterns, hammered brass
kettle with spout/handle, charcoal brazier, stacked kulhad clay cups, and glass jars.

Metric units (1 Blender unit = 1m), origin at ground contact (0, 0, 0).
Original fictional design — no real-world branding.
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

try:
    import bpy  # type: ignore
except ImportError:
    bpy = None


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Generate Showcase Keshvara Ember Chai Cart (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.65, emission=None):
    mat = bpy.data.materials.new(name=name)
    if mat.node_tree is None:
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = emission
            bsdf.inputs["Emission Strength"].default_value = 3.5
    return mat


def bevel_obj(obj, width: float = 0.015, segments: int = 2):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def add_box(name: str, loc, dim, mat, rot=(0.0, 0.0, 0.0), bev: float = 0.012):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bev > 0.0:
        bevel_obj(obj, min(bev, min(dim) * 0.25), 2)
    obj.data.materials.append(mat)
    return obj


def add_cyl(name: str, loc, radius: float, depth: float, mat, rot=(0.0, 0.0, 0.0), verts: int = 20):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


def add_torus(name: str, loc, major_r: float, minor_r: float, mat, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=24, minor_segments=10,
        major_radius=major_r, minor_radius=minor_r,
        location=loc, rotation=rot,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


def add_spoked_wheel(name: str, cx: float, cy: float, cz: float, radius: float, rubber_mat, iron_mat, brass_mat):
    rot = (math.pi * 0.5, 0.0, 0.0)
    add_torus(f"{name}_Tire", (cx, cy, cz), radius - 0.025, 0.028, rubber_mat, rot=rot)
    add_torus(f"{name}_Rim", (cx, cy, cz), radius - 0.052, 0.014, iron_mat, rot=rot)
    add_cyl(f"{name}_Hub", (cx, cy, cz), 0.042, 0.085, brass_mat, rot=rot, verts=16)
    for s in range(8):
        ang = s * (math.pi / 4.0)
        sx = math.cos(ang) * (radius - 0.055)
        sz = math.sin(ang) * (radius - 0.055)
        add_cyl(
            f"{name}_Spoke_{s}",
            (cx + sx * 0.5, cy, cz + sz * 0.5),
            0.008, (radius - 0.055),
            iron_mat,
            rot=(0.0, math.pi * 0.5 - ang, 0.0),
            verts=8,
        )


def build_tea_cart() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    wood_mat = make_mat("M_CartWood", (0.28, 0.16, 0.09, 1.0), 0.0, 0.72)
    teal_mat = make_mat("M_CartTeal", (0.06, 0.30, 0.28, 1.0), 0.12, 0.42)
    steel_mat = make_mat("M_CounterSteel", (0.72, 0.75, 0.77, 1.0), 0.88, 0.26)
    brass_mat = make_mat("M_KettleBrass", (0.80, 0.56, 0.22, 1.0), 0.92, 0.26)
    copper_mat = make_mat("M_Copper", (0.72, 0.36, 0.18, 1.0), 0.90, 0.30)
    iron_mat = make_mat("M_Iron", (0.14, 0.13, 0.15, 1.0), 0.55, 0.48)
    rubber_mat = make_mat("M_Rubber", (0.06, 0.06, 0.07, 1.0), 0.0, 0.86)
    canopy_a = make_mat("M_CanopyTerracotta", (0.68, 0.24, 0.14, 1.0), 0.0, 0.82)
    canopy_b = make_mat("M_CanopyIvory", (0.90, 0.82, 0.66, 1.0), 0.0, 0.85)
    clay_mat = make_mat("M_KulhadClay", (0.68, 0.38, 0.22, 1.0), 0.0, 0.76)
    glass_mat = make_mat("M_JarGlass", (0.78, 0.88, 0.90, 1.0), 0.1, 0.12)
    ember_mat = make_mat("M_EmberGlow", (0.98, 0.36, 0.08, 1.0), 0.0, 0.6, emission=(1.0, 0.38, 0.06, 1.0))

    # Undercarriage chassis rails & axle rods
    add_box("Chassis_Rail_L", (0.0, -0.42, 0.30), (2.06, 0.08, 0.08), iron_mat, bev=0.01)
    add_box("Chassis_Rail_R", (0.0, 0.42, 0.30), (2.06, 0.08, 0.08), iron_mat, bev=0.01)
    add_cyl("Axle_Front", (0.76, 0.0, 0.28), 0.022, 1.12, iron_mat, rot=(math.pi * 0.5, 0.0, 0.0), verts=12)
    add_cyl("Axle_Rear", (-0.76, 0.0, 0.28), 0.022, 1.12, iron_mat, rot=(math.pi * 0.5, 0.0, 0.0), verts=12)

    # Lower wood storage shelf & slatted skirt
    add_box("Lower_Shelf", (0.0, 0.0, 0.36), (1.92, 0.82, 0.045), wood_mat, bev=0.008)

    # Main beveled teal-painted cabinet body + dark timber corner posts & trim
    add_box("Cart_Cabinet", (0.0, 0.0, 0.69), (2.04, 0.90, 0.60), teal_mat, bev=0.018)
    for sx in (-1.02, 1.02):
        for sy in (-0.45, 0.45):
            add_box(f"CornerPost_{sx:+.1f}_{sy:+.1f}", (sx, sy, 0.69), (0.075, 0.075, 0.64), wood_mat, bev=0.012)
    # Recessed horizontal molding & vertical slats on front/back
    for i in range(-3, 4):
        add_box(f"Slat_F_{i}", (i * 0.26, -0.46, 0.69), (0.04, 0.025, 0.52), wood_mat, bev=0.006)
        add_box(f"Slat_B_{i}", (i * 0.26, 0.46, 0.69), (0.04, 0.025, 0.52), wood_mat, bev=0.006)
    add_box("Trim_Top", (0.0, 0.0, 0.96), (2.10, 0.96, 0.045), brass_mat, bev=0.008)
    add_box("Trim_Bot", (0.0, 0.0, 0.42), (2.10, 0.96, 0.045), wood_mat, bev=0.008)

    # Rolled stainless steel counter top + rear backsplash guard
    add_box("Counter_Top", (0.0, 0.0, 1.015), (2.18, 1.04, 0.05), steel_mat, bev=0.016)
    add_box("Counter_Backsplash", (0.0, 0.49, 1.11), (2.14, 0.035, 0.16), steel_mat, bev=0.008)

    # Push handlebar on left end
    add_cyl("Handle_Arm_L", (-1.18, -0.34, 0.90), 0.018, 0.36, iron_mat, rot=(0.0, math.pi * 0.5, 0.0), verts=12)
    add_cyl("Handle_Arm_R", (-1.18, 0.34, 0.90), 0.018, 0.36, iron_mat, rot=(0.0, math.pi * 0.5, 0.0), verts=12)
    add_cyl("Handle_Grip", (-1.34, 0.0, 0.90), 0.022, 0.72, wood_mat, rot=(math.pi * 0.5, 0.0, 0.0), verts=12)

    # Four authentic spoked iron wheels touching z = 0
    for idx, (wx, wy) in enumerate(((-0.76, -0.52), (0.76, -0.52), (-0.76, 0.52), (0.76, 0.52))):
        add_spoked_wheel(f"Wheel_{idx}", wx, wy, 0.28, 0.28, rubber_mat, iron_mat, brass_mat)

    # Fluted brass/iron canopy poles with diagonal braces
    for sx in (-0.98, 0.98):
        for sy in (-0.43, 0.43):
            add_cyl(f"Pole_{sx:+.1f}_{sy:+.1f}", (sx, sy, 1.62), 0.024, 1.24, brass_mat, verts=16)
            add_cyl(f"PoleCollar_{sx:+.1f}_{sy:+.1f}", (sx, sy, 1.07), 0.042, 0.06, iron_mat, verts=14)
    add_box("Canopy_Beam_F", (0.0, -0.43, 2.22), (2.22, 0.05, 0.055), wood_mat, bev=0.008)
    add_box("Canopy_Beam_B", (0.0, 0.43, 2.22), (2.22, 0.05, 0.055), wood_mat, bev=0.008)

    # Pitched striped scalloped canopy roof (alternating terracotta & ivory panels)
    stripe_count = 9
    total_w = 2.42
    sw = total_w / stripe_count
    for i in range(stripe_count):
        sx = -total_w * 0.5 + sw * (i + 0.5)
        mat = canopy_a if (i % 2 == 0) else canopy_b
        # Front slope
        add_box(f"RoofF_{i}", (sx, -0.32, 2.34), (sw - 0.004, 0.72, 0.032), mat, rot=(0.28, 0.0, 0.0), bev=0.006)
        # Back slope
        add_box(f"RoofB_{i}", (sx, 0.32, 2.34), (sw - 0.004, 0.72, 0.032), mat, rot=(-0.28, 0.0, 0.0), bev=0.006)
        # Front scalloped valence flap
        add_box(f"ValenceF_{i}", (sx, -0.66, 2.15), (sw - 0.008, 0.028, 0.16), mat, bev=0.006)
    add_cyl("Roof_Ridge", (0.0, 0.0, 2.46), 0.035, 2.48, brass_mat, rot=(0.0, math.pi * 0.5, 0.0), verts=14)

    # Hanging warm brass lanterns under front corners
    for lx in (-0.86, 0.86):
        add_cyl(f"LanternChain_{lx:+.1f}", (lx, -0.46, 2.08), 0.006, 0.24, iron_mat, verts=8)
        add_cyl(f"LanternCap_{lx:+.1f}", (lx, -0.46, 1.96), 0.068, 0.04, brass_mat, verts=12)
        add_cyl(f"LanternGlow_{lx:+.1f}", (lx, -0.46, 1.88), 0.048, 0.12, ember_mat, verts=12)
        add_cyl(f"LanternBase_{lx:+.1f}", (lx, -0.46, 1.81), 0.058, 0.03, brass_mat, verts=12)

    # Authentic chai stove brazier & hammered copper kettle with spout & handle
    add_box("Stove_Frame", (-0.54, -0.02, 1.10), (0.48, 0.42, 0.12), iron_mat, bev=0.014)
    add_cyl("Ember_Bed", (-0.54, -0.02, 1.16), 0.17, 0.035, ember_mat, verts=18)
    add_cyl("Kettle_Body", (-0.54, -0.02, 1.31), 0.155, 0.25, copper_mat, verts=24)
    add_cyl("Kettle_Shoulder", (-0.54, -0.02, 1.44), 0.125, 0.05, copper_mat, verts=24)
    add_cyl("Kettle_Lid", (-0.54, -0.02, 1.48), 0.095, 0.035, brass_mat, verts=20)
    add_torus("Kettle_Handle", (-0.54, -0.02, 1.54), 0.11, 0.014, iron_mat, rot=(math.pi * 0.5, 0.0, 0.0))
    add_cyl("Kettle_Spout", (-0.36, -0.02, 1.35), 0.024, 0.18, brass_mat, rot=(0.0, 1.05, 0.0), verts=12)

    # Milk canister, stacked kulhad clay cups, and glass rusk jars
    add_cyl("Milk_Can", (-0.04, 0.18, 1.22), 0.11, 0.36, steel_mat, verts=20)
    add_cyl("Milk_Can_Lid", (-0.04, 0.18, 1.41), 0.12, 0.035, steel_mat, verts=20)
    for row in range(3):
        for col in range(3):
            add_cyl(f"Kulhad_{row}_{col}", (0.34 + col * 0.09, -0.22 + row * 0.09, 1.095), 0.034, 0.10, clay_mat, verts=14)
            add_cyl(f"KulhadTop_{row}_{col}", (0.34 + col * 0.09, -0.22 + row * 0.09, 1.19), 0.032, 0.09, clay_mat, verts=14)
    for jx in (0.72, 0.90):
        add_cyl(f"GlassJar_{jx:.2f}", (jx, 0.16, 1.14), 0.072, 0.20, glass_mat, verts=16)
        add_cyl(f"JarLid_{jx:.2f}", (jx, 0.16, 1.255), 0.076, 0.03, brass_mat, verts=16)

    # Hidden collision proxy following NH44 convention (_Col)
    col = add_box("Cart_Col", (0.0, 0.0, 1.20), (2.42, 1.34, 2.40), wood_mat, bev=0.0)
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
