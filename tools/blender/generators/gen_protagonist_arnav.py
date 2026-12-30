#!/usr/bin/env python3
"""
Repeatable Blender (bpy) generator for the NH44 protagonist: Arnav Verma.
Produces a proportioned, smoothed, multi-material humanoid (~1.78m tall, ~7.5 heads)
using lofted bmesh anatomical profiles, layered utility jacket & collar, tapered
trousers, sneakers with soles, sculpted head & layered hair, contoured backpack
with shoulder straps, and a clean Unity-ready armature skeleton.

Metric units (1 Blender unit = 1m), feet resting at z = 0, facing -Y (Blender forward).
Original fictional character — no real-world brands.
"""

from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

try:
    import bmesh  # type: ignore
    import bpy  # type: ignore
    from mathutils import Matrix, Vector  # type: ignore
except ImportError:
    bpy = None


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Generate Arnav Verma protagonist (.blend)")
    p.add_argument("--out", required=True, help="Output directory for .blend file")
    return p.parse_args(argv)


def make_mat(name: str, rgba: tuple[float, float, float, float], metallic: float = 0.0, roughness: float = 0.65):
    mat = bpy.data.materials.new(name=name)
    if mat.node_tree is None:
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_loft_mesh(name: str, rings: list[tuple[float, float, float, float, float]], mat, segs: int = 16, close_caps: bool = True, smooth: bool = True):
    """
    Lofts elliptical cross-section rings along Z.
    Each ring tuple: (z, cx, cy, rx, ry).
    """
    bm = bmesh.new()
    ring_verts = []
    for z, cx, cy, rx, ry in rings:
        row = []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            v = bm.verts.new((cx + math.cos(ang) * rx, cy + math.sin(ang) * ry, z))
            row.append(v)
        ring_verts.append(row)

    for r in range(len(ring_verts) - 1):
        a = ring_verts[r]
        b = ring_verts[r + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((a[s], a[sn], b[sn], b[s]))

    if close_caps and len(ring_verts) >= 2:
        bm.faces.new(list(reversed(ring_verts[0])))
        bm.faces.new(ring_verts[-1])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    # Smart box-ish UV projection
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            co = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
            uv_layer.data[loop_idx].uv = (co.x * 2.0 + 0.5, co.z * 0.65)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    return obj


def add_smooth_sphere(name: str, loc, scale, mat, segs: int = 18, rings: int = 12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def add_beveled_box(name: str, loc, dim, mat, rot=(0.0, 0.0, 0.0), bev: float = 0.018):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bev > 0.0:
        mod = obj.modifiers.new(name="Bevel", type="BEVEL")
        mod.width = min(bev, min(dim) * 0.3)
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def attach_to_bone(obj, arm_obj, bone_name: str):
    """Binds a rigid/lofted mesh cleanly to a single armature bone via vertex group."""
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    mod = obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    obj.parent = arm_obj


def build_armature() -> object:
    arm_data = bpy.data.armatures.new("Arnav_Armature")
    arm_obj = bpy.data.objects.new("Arnav_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def bone(name: str, head, tail, parent=None):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = eb[parent]
        return b

    bone("Hips", (0.0, 0.0, 0.94), (0.0, 0.0, 1.06))
    bone("Spine", (0.0, 0.0, 1.06), (0.0, 0.0, 1.24), "Hips")
    bone("Chest", (0.0, 0.0, 1.24), (0.0, 0.0, 1.48), "Spine")
    bone("Neck", (0.0, 0.0, 1.48), (0.0, 0.0, 1.56), "Chest")
    bone("Head", (0.0, 0.0, 1.56), (0.0, 0.0, 1.78), "Neck")

    for side, sx in (("L", -1.0), ("R", 1.0)):
        bone(f"UpperArm.{side}", (sx * 0.21, 0.0, 1.42), (sx * 0.25, 0.0, 1.15), "Chest")
        bone(f"LowerArm.{side}", (sx * 0.25, 0.0, 1.15), (sx * 0.27, -0.02, 0.90), f"UpperArm.{side}")
        bone(f"Hand.{side}", (sx * 0.27, -0.02, 0.90), (sx * 0.27, -0.02, 0.80), f"LowerArm.{side}")

        bone(f"UpperLeg.{side}", (sx * 0.10, 0.0, 0.94), (sx * 0.10, 0.0, 0.50), "Hips")
        bone(f"LowerLeg.{side}", (sx * 0.10, 0.0, 0.50), (sx * 0.10, 0.01, 0.09), f"UpperLeg.{side}")
        bone(f"Foot.{side}", (sx * 0.10, 0.01, 0.09), (sx * 0.10, -0.16, 0.03), f"LowerLeg.{side}")

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_protagonist() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    # Grounded modern North Indian commuter palette
    jacket_mat = make_mat("M_Arnav_Jacket", (0.08, 0.28, 0.36, 1.0), 0.04, 0.62)
    shirt_mat = make_mat("M_Arnav_Shirt", (0.82, 0.78, 0.70, 1.0), 0.0, 0.80)
    pants_mat = make_mat("M_Arnav_Trousers", (0.14, 0.15, 0.18, 1.0), 0.0, 0.78)
    belt_mat = make_mat("M_Arnav_Belt", (0.16, 0.10, 0.07, 1.0), 0.1, 0.45)
    shoe_mat = make_mat("M_Arnav_Sneaker", (0.18, 0.19, 0.21, 1.0), 0.05, 0.58)
    sole_mat = make_mat("M_Arnav_Sole", (0.88, 0.86, 0.80, 1.0), 0.0, 0.74)
    accent_mat = make_mat("M_Arnav_AccentOchre", (0.86, 0.48, 0.10, 1.0), 0.1, 0.50)
    skin_mat = make_mat("M_Arnav_Skin", (0.62, 0.43, 0.31, 1.0), 0.0, 0.56)
    hair_mat = make_mat("M_Arnav_Hair", (0.06, 0.05, 0.04, 1.0), 0.04, 0.48)
    pack_mat = make_mat("M_Arnav_Backpack", (0.17, 0.19, 0.22, 1.0), 0.04, 0.70)
    zip_mat = make_mat("M_Arnav_Metal", (0.72, 0.74, 0.76, 1.0), 0.88, 0.32)

    arm = build_armature()

    # 1. Anatomical lofted torso & utility jacket (ribcage broader than waist, sloped shoulders)
    torso = make_loft_mesh(
        "Torso_Jacket",
        [
            (0.94, 0.0, 0.0, 0.175, 0.115),
            (1.04, 0.0, 0.0, 0.160, 0.108),
            (1.16, 0.0, -0.005, 0.175, 0.118),
            (1.30, 0.0, -0.010, 0.205, 0.128),
            (1.42, 0.0, -0.005, 0.215, 0.118),
            (1.48, 0.0, 0.0, 0.135, 0.088),
        ],
        jacket_mat,
        segs=20,
    )
    attach_to_bone(torso, arm, "Chest")

    # Inner shirt placket & jacket raised collar
    placket = add_beveled_box("Shirt_Front", (0.0, -0.118, 1.24), (0.10, 0.032, 0.46), shirt_mat, bev=0.012)
    attach_to_bone(placket, arm, "Chest")
    collar = make_loft_mesh(
        "Jacket_Collar",
        [
            (1.46, 0.0, 0.01, 0.095, 0.085),
            (1.525, 0.0, 0.015, 0.090, 0.080),
        ],
        jacket_mat,
        segs=18,
    )
    attach_to_bone(collar, arm, "Neck")

    # Pelvis & belt waist
    hips = make_loft_mesh(
        "Pelvis_Trousers",
        [
            (0.86, 0.0, 0.0, 0.170, 0.115),
            (0.94, 0.0, 0.0, 0.178, 0.120),
            (0.99, 0.0, 0.0, 0.168, 0.112),
        ],
        pants_mat,
        segs=18,
    )
    attach_to_bone(hips, arm, "Hips")
    belt = make_loft_mesh(
        "Belt",
        [(0.96, 0.0, 0.0, 0.172, 0.116), (0.995, 0.0, 0.0, 0.172, 0.116)],
        belt_mat,
        segs=18,
    )
    attach_to_bone(belt, arm, "Hips")
    buckle = add_beveled_box("Belt_Buckle", (0.0, -0.118, 0.978), (0.055, 0.022, 0.038), zip_mat, bev=0.005)
    attach_to_bone(buckle, arm, "Hips")

    # 2. Arms, rolled cuffs, forearms, and hands
    for side, sx in (("L", -1.0), ("R", 1.0)):
        u_arm = make_loft_mesh(
            f"UpperArm_{side}",
            [
                (1.15, sx * 0.245, 0.0, 0.052, 0.052),
                (1.28, sx * 0.235, 0.0, 0.058, 0.058),
                (1.40, sx * 0.215, 0.0, 0.068, 0.066),
                (1.45, sx * 0.195, 0.0, 0.064, 0.062),
            ],
            jacket_mat,
            segs=14,
        )
        attach_to_bone(u_arm, arm, f"UpperArm.{side}")

        cuff = make_loft_mesh(
            f"SleeveCuff_{side}",
            [
                (1.135, sx * 0.247, 0.0, 0.055, 0.055),
                (1.165, sx * 0.245, 0.0, 0.056, 0.056),
            ],
            jacket_mat,
            segs=14,
        )
        attach_to_bone(cuff, arm, f"UpperArm.{side}")

        l_arm = make_loft_mesh(
            f"Forearm_{side}",
            [
                (0.90, sx * 0.268, -0.02, 0.036, 0.034),
                (1.03, sx * 0.258, -0.01, 0.044, 0.044),
                (1.15, sx * 0.246, 0.0, 0.048, 0.048),
            ],
            skin_mat,
            segs=12,
        )
        attach_to_bone(l_arm, arm, f"LowerArm.{side}")

        hand = add_smooth_sphere(f"Hand_{side}", (sx * 0.270, -0.022, 0.855), (0.036, 0.028, 0.055), skin_mat, 12, 8)
        attach_to_bone(hand, arm, f"Hand.{side}")

    # 3. Tapered trousers & detailed sneakers resting at z = 0
    for side, sx in (("L", -1.0), ("R", 1.0)):
        thigh = make_loft_mesh(
            f"Thigh_{side}",
            [
                (0.50, sx * 0.102, 0.0, 0.068, 0.072),
                (0.68, sx * 0.102, 0.0, 0.082, 0.088),
                (0.86, sx * 0.100, 0.0, 0.092, 0.096),
                (0.94, sx * 0.098, 0.0, 0.090, 0.094),
            ],
            pants_mat,
            segs=16,
        )
        attach_to_bone(thigh, arm, f"UpperLeg.{side}")

        calf = make_loft_mesh(
            f"Calf_{side}",
            [
                (0.10, sx * 0.102, 0.012, 0.052, 0.056),
                (0.28, sx * 0.102, 0.014, 0.062, 0.066),
                (0.42, sx * 0.102, 0.010, 0.068, 0.072),
                (0.52, sx * 0.102, 0.0, 0.066, 0.070),
            ],
            pants_mat,
            segs=14,
        )
        attach_to_bone(calf, arm, f"LowerLeg.{side}")

        sole = add_beveled_box(f"ShoeSole_{side}", (sx * 0.102, -0.055, 0.018), (0.105, 0.255, 0.036), sole_mat, bev=0.010)
        upper = add_beveled_box(f"ShoeUpper_{side}", (sx * 0.102, -0.045, 0.064), (0.098, 0.225, 0.074), shoe_mat, bev=0.022)
        stripe = add_beveled_box(f"ShoeStripe_{side}", (sx * 0.152, -0.040, 0.055), (0.012, 0.115, 0.022), accent_mat, bev=0.004)
        for p in (sole, upper, stripe):
            attach_to_bone(p, arm, f"Foot.{side}")

    # 4. Neck, sculpted head, ears, brow, nose & layered styled hair
    neck = make_loft_mesh(
        "Neck",
        [(1.47, 0.0, 0.0, 0.060, 0.058), (1.58, 0.0, -0.005, 0.054, 0.054)],
        skin_mat,
        segs=14,
    )
    attach_to_bone(neck, arm, "Neck")

    head = make_loft_mesh(
        "Head_Sculpt",
        [
            (1.565, 0.0, -0.025, 0.045, 0.052),  # chin
            (1.605, 0.0, -0.010, 0.076, 0.088),  # jaw
            (1.655, 0.0, -0.005, 0.088, 0.104),  # cheeks
            (1.710, 0.0, -0.002, 0.092, 0.108),  # brow/temple
            (1.755, 0.0, 0.006, 0.080, 0.095),   # crown
            (1.780, 0.0, 0.010, 0.036, 0.042),   # apex
        ],
        skin_mat,
        segs=18,
    )
    attach_to_bone(head, arm, "Head")

    nose = add_beveled_box("Nose", (0.0, -0.108, 1.662), (0.026, 0.036, 0.042), skin_mat, bev=0.009)
    attach_to_bone(nose, arm, "Head")
    for side, sx in (("L", -1.0), ("R", 1.0)):
        ear = add_smooth_sphere(f"Ear_{side}", (sx * 0.092, 0.004, 1.668), (0.016, 0.022, 0.032), skin_mat, 10, 8)
        eye = add_smooth_sphere(f"Eye_{side}", (sx * 0.034, -0.094, 1.688), (0.012, 0.008, 0.011), hair_mat, 10, 8)
        brow = add_beveled_box(f"Brow_{side}", (sx * 0.035, -0.096, 1.708), (0.034, 0.012, 0.009), hair_mat, bev=0.003)
        for p in (ear, eye, brow):
            attach_to_bone(p, arm, "Head")

    # Multi-volume swept hair (replaces sphere cap)
    hair_top = add_smooth_sphere("Hair_Crown", (0.0, 0.016, 1.742), (0.098, 0.114, 0.068), hair_mat, 16, 10)
    hair_back = add_smooth_sphere("Hair_Back", (0.0, 0.056, 1.675), (0.088, 0.066, 0.082), hair_mat, 14, 10)
    hair_front = add_beveled_box("Hair_Sweep", (0.018, -0.052, 1.762), (0.145, 0.105, 0.048), hair_mat, rot=(0.18, 0.0, -0.14), bev=0.020)
    for p in (hair_top, hair_back, hair_front):
        attach_to_bone(p, arm, "Head")

    # 5. Contoured commuter backpack + ochre accent flap + shoulder straps
    pack = add_beveled_box("Backpack_Main", (0.0, 0.175, 1.255), (0.285, 0.145, 0.395), pack_mat, bev=0.038)
    pocket = add_beveled_box("Backpack_Pocket", (0.0, 0.250, 1.185), (0.225, 0.055, 0.195), pack_mat, bev=0.022)
    accent = add_beveled_box("Backpack_Accent", (0.0, 0.252, 1.365), (0.220, 0.032, 0.038), accent_mat, bev=0.012)
    zip_bar = add_beveled_box("Backpack_Zip", (0.0, 0.278, 1.255), (0.185, 0.012, 0.014), zip_mat, bev=0.004)
    for p in (pack, pocket, accent, zip_bar):
        attach_to_bone(p, arm, "Chest")

    for side, sx in (("L", -1.0), ("R", 1.0)):
        strap = add_beveled_box(f"PackStrap_{side}", (sx * 0.115, 0.0, 1.445), (0.048, 0.265, 0.024), pack_mat, bev=0.008)
        strap_f = add_beveled_box(f"PackStrapF_{side}", (sx * 0.115, -0.122, 1.255), (0.046, 0.024, 0.365), pack_mat, bev=0.008)
        attach_to_bone(strap, arm, "Chest")
        attach_to_bone(strap_f, arm, "Chest")


def main() -> int:
    if bpy is None:
        print("ERROR: Run inside Blender: blender --background --python gen_protagonist_arnav.py -- --out <dir>", file=sys.stderr)
        return 2
    args = parse_args()
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    build_protagonist()
    blend_path = out_dir / "char_arnav_verma.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    print(f"[NH44][Blender] Saved {blend_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
