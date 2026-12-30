#!/usr/bin/env python3
"""
Showcase-quality repeatable Blender (bpy) generator for the Keshvara Copper Hearth
Highway Kitchen (exterior pavilion + arched colonnade + tiled canopy + accessible
interior counter, hanging copper lamps, framed windows with chhajja shades, dining
tables with legs & benches, and entry steps).

Metric scale, origin at ground contact (0, 0, 0).
Original fictional architecture — no real-world branding.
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
    p = argparse.ArgumentParser(description="Generate Showcase Copper Hearth Highway Kitchen (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.72, emission=None):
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
            bsdf.inputs["Emission Strength"].default_value = 2.8
    return mat


def bevel_obj(obj, width: float = 0.03, segments: int = 2):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def add_box(name: str, loc, dim, mat, rot=(0.0, 0.0, 0.0), bev: float = 0.025):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bev > 0.0:
        bevel_obj(obj, min(bev, min(dim) * 0.22), 2)
    obj.data.materials.append(mat)
    return obj


def add_cyl(name: str, loc, radius: float, depth: float, mat, rot=(0.0, 0.0, 0.0), verts: int = 18):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


def add_dining_set(name: str, cx: float, cy: float, wood_mat, iron_mat):
    # Table top + 4 angled metal legs
    add_box(f"{name}_Top", (cx, cy, 0.90), (1.75, 0.92, 0.07), wood_mat, bev=0.015)
    for sx in (-0.72, 0.72):
        for sy in (-0.34, 0.34):
            add_cyl(f"{name}_Leg_{sx:+.1f}_{sy:+.1f}", (cx + sx, cy + sy, 0.52), 0.032, 0.74, iron_mat, verts=10)
    # Two bench seats flanking the table
    for by in (-0.72, 0.72):
        add_box(f"{name}_Bench_{by:+.1f}", (cx, cy + by, 0.58), (1.65, 0.34, 0.055), wood_mat, bev=0.012)
        for sx in (-0.64, 0.64):
            add_cyl(f"{name}_BLeg_{by:+.1f}_{sx:+.1f}", (cx + sx, cy + by, 0.36), 0.028, 0.42, iron_mat, verts=10)


def build_kitchen() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    sandstone_mat = make_mat("M_Sandstone", (0.64, 0.45, 0.31, 1.0), 0.0, 0.80)
    terracotta_mat = make_mat("M_TerracottaRoof", (0.56, 0.25, 0.17, 1.0), 0.0, 0.76)
    plaster_mat = make_mat("M_WarmPlaster", (0.68, 0.58, 0.46, 1.0), 0.0, 0.86)
    dado_mat = make_mat("M_BrickDado", (0.48, 0.25, 0.19, 1.0), 0.0, 0.82)
    concrete_mat = make_mat("M_FloorStone", (0.42, 0.40, 0.37, 1.0), 0.0, 0.84)
    copper_mat = make_mat("M_CopperTrim", (0.76, 0.42, 0.18, 1.0), 0.86, 0.30)
    wood_mat = make_mat("M_TeakWood", (0.30, 0.18, 0.10, 1.0), 0.0, 0.68)
    iron_mat = make_mat("M_WroughtIron", (0.14, 0.14, 0.16, 1.0), 0.65, 0.44)
    glass_mat = make_mat("M_WindowGlow", (0.95, 0.74, 0.40, 1.0), 0.05, 0.25, emission=(1.0, 0.70, 0.28, 1.0))

    # 1. Stepped sandstone forecourt plinth + front entrance steps
    add_box("Apron_Base", (0.0, -0.4, 0.08), (15.0, 12.6, 0.16), concrete_mat, bev=0.03)
    add_box("Apron_Plinth", (0.0, 0.2, 0.22), (12.8, 9.6, 0.16), sandstone_mat, bev=0.025)
    add_box("Entry_Step_1", (0.0, -5.05, 0.14), (4.2, 0.75, 0.14), sandstone_mat, bev=0.02)
    add_box("Entry_Step_2", (0.0, -4.60, 0.22), (3.8, 0.65, 0.16), sandstone_mat, bev=0.02)

    # 2. Thick beveled main walls with lower brick dado band & open 2.8m doorway
    add_box("Wall_Back", (0.0, 4.10, 2.25), (12.0, 0.38, 4.10), plaster_mat, bev=0.03)
    add_box("Wall_Left", (-5.82, 0.25, 2.25), (0.38, 7.8, 4.10), plaster_mat, bev=0.03)
    add_box("Wall_Right", (5.82, 0.25, 2.25), (0.38, 7.8, 4.10), plaster_mat, bev=0.03)
    add_box("Wall_Front_L", (-3.72, -3.55, 2.25), (4.55, 0.38, 4.10), plaster_mat, bev=0.03)
    add_box("Wall_Front_R", (3.72, -3.55, 2.25), (4.55, 0.38, 4.10), plaster_mat, bev=0.03)
    add_box("Wall_DoorHeader", (0.0, -3.55, 3.55), (2.95, 0.38, 1.50), plaster_mat, bev=0.025)

    # Lower dado brick wainscot trim wrapping exterior walls
    add_box("Dado_Back", (0.0, 4.30, 0.85), (12.16, 0.08, 1.15), dado_mat, bev=0.015)
    add_box("Dado_Left", (-6.02, 0.25, 0.85), (0.08, 8.0, 1.15), dado_mat, bev=0.015)
    add_box("Dado_Right", (6.02, 0.25, 0.85), (0.08, 8.0, 1.15), dado_mat, bev=0.015)
    add_box("Dado_Front_L", (-3.72, -3.76, 0.85), (4.60, 0.08, 1.15), dado_mat, bev=0.015)
    add_box("Dado_Front_R", (3.72, -3.76, 0.85), (4.60, 0.08, 1.15), dado_mat, bev=0.015)

    # 3. Carved doorway frame + mullioned warm glowing windows with chhajja sunshades
    add_box("Door_Jamb_L", (-1.45, -3.60, 1.62), (0.20, 0.48, 2.75), wood_mat, bev=0.02)
    add_box("Door_Jamb_R", (1.45, -3.60, 1.62), (0.20, 0.48, 2.75), wood_mat, bev=0.02)
    add_box("Door_Lintel", (0.0, -3.60, 2.95), (3.20, 0.52, 0.22), wood_mat, bev=0.02)

    for wx in (-3.8, 3.8):
        add_box(f"Win_Glass_{wx:+.1f}", (wx, -3.74, 2.20), (1.95, 0.08, 1.35), glass_mat, bev=0.0)
        add_box(f"Win_Sill_{wx:+.1f}", (wx, -3.86, 1.48), (2.28, 0.34, 0.14), sandstone_mat, bev=0.02)
        add_box(f"Win_FrameL_{wx:+.1f}", (wx - 1.0, -3.78, 2.20), (0.14, 0.16, 1.48), wood_mat, bev=0.015)
        add_box(f"Win_FrameR_{wx:+.1f}", (wx + 1.0, -3.78, 2.20), (0.14, 0.16, 1.48), wood_mat, bev=0.015)
        # Traditional angled stone chhajja overhang above each window
        add_box(f"Win_Chhajja_{wx:+.1f}", (wx, -4.08, 3.06), (2.50, 0.72, 0.10), terracotta_mat, rot=(0.30, 0.0, 0.0), bev=0.015)

    # 4. Corner pilasters + front veranda colonnade with capitals
    for px in (-5.85, 5.85):
        for py in (-3.65, 4.15):
            add_box(f"Pilaster_{px:+.1f}_{py:+.1f}", (px, py, 2.25), (0.56, 0.56, 4.15), sandstone_mat, bev=0.03)
            add_box(f"PilCap_{px:+.1f}_{py:+.1f}", (px, py, 4.18), (0.76, 0.76, 0.24), sandstone_mat, bev=0.025)

    for cx in (-5.0, -1.9, 1.9, 5.0):
        add_box(f"ColBase_{cx:+.1f}", (cx, -5.25, 0.45), (0.64, 0.64, 0.36), sandstone_mat, bev=0.025)
        add_cyl(f"ColShaft_{cx:+.1f}", (cx, -5.25, 2.22), 0.21, 3.25, sandstone_mat, verts=16)
        add_box(f"ColCap_{cx:+.1f}", (cx, -5.25, 3.92), (0.66, 0.66, 0.26), sandstone_mat, bev=0.025)

    # 5. Deep overhanging pitched terracotta-tiled roof canopy + exposed rafters
    add_box("Roof_Deck", (0.0, 0.0, 4.30), (13.6, 11.4, 0.34), concrete_mat, bev=0.03)
    add_box("Roof_Slope_F", (0.0, -3.15, 4.78), (13.9, 6.2, 0.22), terracotta_mat, rot=(0.18, 0.0, 0.0), bev=0.03)
    add_box("Roof_Slope_B", (0.0, 3.15, 4.78), (13.9, 6.2, 0.22), terracotta_mat, rot=(-0.18, 0.0, 0.0), bev=0.03)
    add_cyl("Roof_Ridge", (0.0, 0.0, 5.36), 0.16, 14.0, copper_mat, rot=(0.0, 1.5708, 0.0), verts=16)

    # Exposed timber rafters underneath front veranda overhang
    for rx in range(-6, 7):
        add_box(f"Rafter_{rx}", (rx * 1.02, -4.65, 4.08), (0.14, 2.4, 0.20), wood_mat, bev=0.015)

    # Hammered copper fascia signboard (no text/logos) + ornate roof finial domes
    add_box("Sign_Fascia", (0.0, -5.90, 4.72), (8.2, 0.26, 0.96), copper_mat, bev=0.03)
    add_box("Sign_TrimTop", (0.0, -5.96, 5.22), (8.45, 0.34, 0.12), wood_mat, bev=0.015)
    add_box("Sign_TrimBot", (0.0, -5.96, 4.22), (8.45, 0.34, 0.12), wood_mat, bev=0.015)
    for fx in (-5.6, 5.6):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.38, location=(fx, -5.35, 5.15))
        d = bpy.context.active_object
        d.name = f"RoofFinial_{fx:+.1f}"
        d.data.materials.append(copper_mat)
        add_cyl(f"RoofFinialSpire_{fx:+.1f}", (fx, -5.35, 5.62), 0.04, 0.38, copper_mat, verts=10)

    # Hanging copper pendant lamps under front veranda
    for lx in (-3.45, 0.0, 3.45):
        add_cyl(f"LampRod_{lx:+.1f}", (lx, -4.75, 3.72), 0.018, 0.72, iron_mat, verts=8)
        add_cyl(f"LampShade_{lx:+.1f}", (lx, -4.75, 3.32), 0.22, 0.18, copper_mat, verts=14)
        add_cyl(f"LampCore_{lx:+.1f}", (lx, -4.75, 3.18), 0.09, 0.12, glass_mat, verts=12)

    # 6. Interior counter + copper warming vessels + detailed dining tables & benches
    add_box("Interior_Counter", (0.0, 2.55, 0.74), (7.6, 0.96, 0.96), wood_mat, bev=0.025)
    add_box("Interior_CounterTop", (0.0, 2.55, 1.24), (7.8, 1.08, 0.08), concrete_mat, bev=0.018)
    for vx in (-2.4, -0.8, 0.8, 2.4):
        add_cyl(f"CopperVessel_{vx:+.1f}", (vx, 2.55, 1.44), 0.24, 0.32, copper_mat, verts=18)

    for idx, tx in enumerate((-3.4, 0.0, 3.4)):
        add_dining_set(f"DiningSet_{idx}", tx, -0.75, wood_mat, iron_mat)

    # Outdoor courtyard planter bollards
    for bx in (-5.6, -2.5, 2.5, 5.6):
        add_box(f"Planter_{bx:+.1f}", (bx, -6.15, 0.42), (0.85, 0.85, 0.68), sandstone_mat, bev=0.025)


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
