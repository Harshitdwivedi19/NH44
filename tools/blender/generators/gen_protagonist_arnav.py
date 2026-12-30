#!/usr/bin/env python3
"""
Repeatable Blender (bpy) generator for NH44 protagonist: Arnav Verma (Rev 2).
Designed explicitly against the create-game-assets art-direction contract:
  - 3-value palette separation (deep teal-indigo shell, warm stone/ochre accents,
    dark olive-charcoal cargo trousers, off-white sneaker ground anchors).
  - Rear-camera third-person detail density (folded hood/collar, back yoke, dual
    backpack straps + reflective ochre strip, side steel water bottle, cargo pockets,
    rolled jacket hem, heel counters).
  - Clear PBR roughness separation across nylon jacket, matte canvas, leather trim,
    brushed metal hardware, natural skin, and hair.
  - Proportionate ~1.78m rigged humanoid with Unity-ready armature bones.

Metric units (1 Blender unit = 1m), feet resting at z = 0, facing -Y.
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
    from mathutils import Vector  # type: ignore
except ImportError:
    bpy = None


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Generate Arnav Verma Rev 2 protagonist (.blend)")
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


def make_loft_mesh(name: str, rings: list[tuple[float, float, float, float, float]], mat, segs: int = 18, close_caps: bool = True):
    bm = bmesh.new()
    ring_verts = []
    for z, cx, cy, rx, ry in rings:
        row = []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            row.append(bm.verts.new((cx + math.cos(ang) * rx, cy + math.sin(ang) * ry, z)))
        ring_verts.append(row)

    for r in range(len(ring_verts) - 1):
        a, b = ring_verts[r], ring_verts[r + 1]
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

    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            co = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
            uv_layer.data[loop_idx].uv = (co.x * 2.0 + 0.5, co.z * 0.65)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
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


def add_cyl(name: str, loc, radius: float, depth: float, mat, rot=(0.0, 0.0, 0.0), verts: int = 16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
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
        mod.width = min(bev, min(dim) * 0.30)
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def attach_to_bone(obj, arm_obj, bone_name: str):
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
        bone(f"UpperArm.{side}", (sx * 0.215, 0.0, 1.42), (sx * 0.255, 0.0, 1.15), "Chest")
        bone(f"LowerArm.{side}", (sx * 0.255, 0.0, 1.15), (sx * 0.275, -0.02, 0.90), f"UpperArm.{side}")
        bone(f"Hand.{side}", (sx * 0.275, -0.02, 0.90), (sx * 0.275, -0.02, 0.80), f"LowerArm.{side}")
        bone(f"UpperLeg.{side}", (sx * 0.102, 0.0, 0.94), (sx * 0.102, 0.0, 0.50), "Hips")
        bone(f"LowerLeg.{side}", (sx * 0.102, 0.0, 0.50), (sx * 0.102, 0.012, 0.09), f"UpperLeg.{side}")
        bone(f"Foot.{side}", (sx * 0.102, 0.012, 0.09), (sx * 0.102, -0.16, 0.03), f"LowerLeg.{side}")

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_protagonist() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    # Art-directed 3-value palette with distinct PBR roughness separation
    jacket_mat = make_mat("M_Arnav_NylonJacket", (0.055, 0.20, 0.26, 1.0), 0.05, 0.48)    # deep teal-indigo technical shell
    yoke_mat = make_mat("M_Arnav_ShoulderYoke", (0.08, 0.28, 0.34, 1.0), 0.06, 0.44)      # subtle lighter shoulder panel
    hood_mat = make_mat("M_Arnav_WarmScarf", (0.76, 0.68, 0.56, 1.0), 0.0, 0.84)          # warm stone-ivory hood/scarf contrast
    pants_mat = make_mat("M_Arnav_CargoPants", (0.14, 0.16, 0.14, 1.0), 0.0, 0.86)        # matte olive-charcoal canvas
    leather_mat = make_mat("M_Arnav_LeatherTrim", (0.18, 0.10, 0.06, 1.0), 0.08, 0.38)    # satin leather belt & pack base
    shoe_mat = make_mat("M_Arnav_Sneaker", (0.16, 0.17, 0.19, 1.0), 0.05, 0.56)
    sole_mat = make_mat("M_Arnav_Sole", (0.86, 0.84, 0.78, 1.0), 0.0, 0.74)
    accent_mat = make_mat("M_Arnav_AccentOchre", (0.88, 0.48, 0.08, 1.0), 0.10, 0.46)     # focal ochre safety accent
    skin_mat = make_mat("M_Arnav_Skin", (0.60, 0.41, 0.29, 1.0), 0.0, 0.58)
    hair_mat = make_mat("M_Arnav_Hair", (0.05, 0.04, 0.035, 1.0), 0.04, 0.42)
    pack_mat = make_mat("M_Arnav_PackCanvas", (0.20, 0.18, 0.16, 1.0), 0.0, 0.86)         # warm dark umber canvas (separates from teal jacket!)
    steel_mat = make_mat("M_Arnav_BrushedSteel", (0.74, 0.77, 0.80, 1.0), 0.90, 0.26)     # bottle, buckles, zips

    arm = build_armature()

    # 1. Athletic lofted torso with flared jacket hem & tapered waist
    torso = make_loft_mesh(
        "Torso_Jacket",
        [
            (0.91, 0.0, 0.0, 0.190, 0.128),  # rolled jacket hem overhanging hips
            (0.97, 0.0, 0.0, 0.172, 0.114),
            (1.06, 0.0, 0.0, 0.158, 0.106),  # athletic waist taper
            (1.18, 0.0, -0.004, 0.180, 0.120),
            (1.32, 0.0, -0.008, 0.214, 0.132),  # broad ribcage/lats
            (1.43, 0.0, -0.004, 0.222, 0.122),
            (1.485, 0.0, 0.0, 0.138, 0.090),
        ],
        jacket_mat,
        segs=20,
    )
    attach_to_bone(torso, arm, "Chest")

    # Shoulder yoke panel + rolled hem seam (clear rear silhouette read)
    yoke = make_loft_mesh(
        "Jacket_Yoke",
        [(1.34, 0.0, 0.004, 0.220, 0.132), (1.445, 0.0, 0.002, 0.228, 0.124)],
        yoke_mat,
        segs=20,
    )
    attach_to_bone(yoke, arm, "Chest")
    hem = make_loft_mesh(
        "Jacket_Hem",
        [(0.895, 0.0, 0.0, 0.194, 0.131), (0.928, 0.0, 0.0, 0.192, 0.129)],
        yoke_mat,
        segs=20,
    )
    attach_to_bone(hem, arm, "Chest")

    # Inner shirt placket, ochre front zip pull & folded warm stone hood/collar
    placket = add_beveled_box("Shirt_Front", (0.0, -0.120, 1.24), (0.095, 0.032, 0.48), hood_mat, bev=0.012)
    attach_to_bone(placket, arm, "Chest")
    collar = make_loft_mesh(
        "Jacket_Collar",
        [(1.455, 0.0, 0.010, 0.105, 0.092), (1.530, 0.0, 0.018, 0.102, 0.088)],
        hood_mat,
        segs=18,
    )
    attach_to_bone(collar, arm, "Neck")
    # Folded hood resting across upper back (iconic rear-camera focal read)
    hood_fold = add_beveled_box("Jacket_FoldedHood", (0.0, 0.095, 1.458), (0.215, 0.125, 0.085), hood_mat, rot=(0.24, 0.0, 0.0), bev=0.032)
    attach_to_bone(hood_fold, arm, "Chest")

    # Pelvis & leather belt
    hips = make_loft_mesh(
        "Pelvis_Trousers",
        [(0.85, 0.0, 0.0, 0.172, 0.116), (0.94, 0.0, 0.0, 0.178, 0.120), (0.99, 0.0, 0.0, 0.168, 0.112)],
        pants_mat,
        segs=18,
    )
    attach_to_bone(hips, arm, "Hips")
    belt = make_loft_mesh("Belt", [(0.955, 0.0, 0.0, 0.176, 0.120), (0.990, 0.0, 0.0, 0.176, 0.120)], leather_mat, segs=18)
    attach_to_bone(belt, arm, "Hips")
    buckle = add_beveled_box("Belt_Buckle", (0.0, -0.120, 0.972), (0.056, 0.022, 0.038), steel_mat, bev=0.005)
    attach_to_bone(buckle, arm, "Hips")

    # 2. Arms with contoured shoulder caps, rolled cuffs, forearms, and hands
    for side, sx in (("L", -1.0), ("R", 1.0)):
        u_arm = make_loft_mesh(
            f"UpperArm_{side}",
            [
                (1.15, sx * 0.252, 0.0, 0.052, 0.052),
                (1.28, sx * 0.240, 0.0, 0.060, 0.060),
                (1.40, sx * 0.220, 0.0, 0.072, 0.068),
                (1.455, sx * 0.198, 0.0, 0.066, 0.064),
            ],
            jacket_mat,
            segs=14,
        )
        attach_to_bone(u_arm, arm, f"UpperArm.{side}")

        cuff = make_loft_mesh(
            f"SleeveCuff_{side}",
            [(1.132, sx * 0.254, 0.0, 0.058, 0.058), (1.168, sx * 0.252, 0.0, 0.058, 0.058)],
            yoke_mat,
            segs=14,
        )
        attach_to_bone(cuff, arm, f"UpperArm.{side}")

        l_arm = make_loft_mesh(
            f"Forearm_{side}",
            [
                (0.90, sx * 0.272, -0.02, 0.036, 0.034),
                (1.03, sx * 0.262, -0.01, 0.044, 0.044),
                (1.15, sx * 0.250, 0.0, 0.048, 0.048),
            ],
            skin_mat,
            segs=12,
        )
        attach_to_bone(l_arm, arm, f"LowerArm.{side}")

        hand = add_smooth_sphere(f"Hand_{side}", (sx * 0.274, -0.022, 0.855), (0.036, 0.028, 0.056), skin_mat, 12, 8)
        attach_to_bone(hand, arm, f"Hand.{side}")

    # 3. Cargo trousers with thigh pockets, tapered calves & detailed sneakers
    for side, sx in (("L", -1.0), ("R", 1.0)):
        thigh = make_loft_mesh(
            f"Thigh_{side}",
            [
                (0.50, sx * 0.102, 0.0, 0.070, 0.074),
                (0.68, sx * 0.102, 0.0, 0.084, 0.090),
                (0.86, sx * 0.100, 0.0, 0.094, 0.098),
                (0.94, sx * 0.098, 0.0, 0.092, 0.095),
            ],
            pants_mat,
            segs=16,
        )
        attach_to_bone(thigh, arm, f"UpperLeg.{side}")

        pocket_c = add_beveled_box(f"CargoPocket_{side}", (sx * 0.174, 0.0, 0.69), (0.038, 0.115, 0.145), pants_mat, bev=0.012)
        pocket_flap = add_beveled_box(f"CargoFlap_{side}", (sx * 0.180, 0.0, 0.748), (0.042, 0.120, 0.034), leather_mat, bev=0.008)
        attach_to_bone(pocket_c, arm, f"UpperLeg.{side}")
        attach_to_bone(pocket_flap, arm, f"UpperLeg.{side}")

        calf = make_loft_mesh(
            f"Calf_{side}",
            [
                (0.105, sx * 0.102, 0.012, 0.052, 0.056),
                (0.28, sx * 0.102, 0.014, 0.064, 0.068),
                (0.42, sx * 0.102, 0.010, 0.068, 0.072),
                (0.52, sx * 0.102, 0.0, 0.068, 0.072),
            ],
            pants_mat,
            segs=14,
        )
        attach_to_bone(calf, arm, f"LowerLeg.{side}")

        # Sneaker with thick off-white sole, heel counter, and ochre accent tab
        sole = add_beveled_box(f"ShoeSole_{side}", (sx * 0.102, -0.055, 0.020), (0.110, 0.262, 0.040), sole_mat, bev=0.012)
        upper = add_beveled_box(f"ShoeUpper_{side}", (sx * 0.102, -0.045, 0.068), (0.100, 0.228, 0.076), shoe_mat, bev=0.022)
        heel = add_beveled_box(f"ShoeHeel_{side}", (sx * 0.102, 0.062, 0.074), (0.092, 0.034, 0.068), accent_mat, bev=0.010)
        stripe = add_beveled_box(f"ShoeStripe_{side}", (sx * 0.154, -0.040, 0.056), (0.012, 0.118, 0.024), accent_mat, bev=0.004)
        for p in (sole, upper, heel, stripe):
            attach_to_bone(p, arm, f"Foot.{side}")

    # 4. Sculpted head, ears, facial features & fuller layered back-hair silhouette
    neck = make_loft_mesh("Neck", [(1.47, 0.0, 0.0, 0.062, 0.060), (1.585, 0.0, -0.005, 0.055, 0.055)], skin_mat, segs=14)
    attach_to_bone(neck, arm, "Neck")

    head = make_loft_mesh(
        "Head_Sculpt",
        [
            (1.565, 0.0, -0.025, 0.045, 0.052),
            (1.605, 0.0, -0.010, 0.076, 0.088),
            (1.655, 0.0, -0.005, 0.088, 0.104),
            (1.710, 0.0, -0.002, 0.094, 0.110),
            (1.755, 0.0, 0.006, 0.082, 0.098),
            (1.782, 0.0, 0.010, 0.038, 0.044),
        ],
        skin_mat,
        segs=18,
    )
    attach_to_bone(head, arm, "Head")

    nose = add_beveled_box("Nose", (0.0, -0.108, 1.662), (0.026, 0.036, 0.042), skin_mat, bev=0.009)
    attach_to_bone(nose, arm, "Head")
    for side, sx in (("L", -1.0), ("R", 1.0)):
        ear = add_smooth_sphere(f"Ear_{side}", (sx * 0.094, 0.004, 1.668), (0.016, 0.022, 0.032), skin_mat, 10, 8)
        eye = add_smooth_sphere(f"Eye_{side}", (sx * 0.034, -0.094, 1.688), (0.012, 0.008, 0.011), hair_mat, 10, 8)
        brow = add_beveled_box(f"Brow_{side}", (sx * 0.035, -0.096, 1.708), (0.034, 0.012, 0.009), hair_mat, bev=0.003)
        for p in (ear, eye, brow):
            attach_to_bone(p, arm, "Head")

    # Fuller multi-volume hair reading cleanly from rear third-person camera
    hair_top = add_smooth_sphere("Hair_Crown", (0.0, 0.018, 1.744), (0.104, 0.120, 0.072), hair_mat, 16, 10)
    hair_back = add_smooth_sphere("Hair_Back", (0.0, 0.062, 1.674), (0.096, 0.072, 0.090), hair_mat, 14, 10)
    hair_nape = add_beveled_box("Hair_Nape", (0.0, 0.088, 1.618), (0.118, 0.046, 0.065), hair_mat, bev=0.018)
    hair_front = add_beveled_box("Hair_Sweep", (0.020, -0.054, 1.766), (0.150, 0.108, 0.052), hair_mat, rot=(0.18, 0.0, -0.14), bev=0.022)
    for p in (hair_top, hair_back, hair_nape, hair_front):
        attach_to_bone(p, arm, "Head")

    # 5. Hero rear-camera focal prop: leather-base commuter pack + steel water bottle + ochre reflective strip
    pack_main = add_beveled_box("Backpack_Main", (0.0, 0.180, 1.245), (0.295, 0.148, 0.405), pack_mat, bev=0.042)
    pack_base = add_beveled_box("Backpack_LeatherBase", (0.0, 0.182, 1.075), (0.300, 0.152, 0.090), leather_mat, bev=0.026)
    pack_flap = add_beveled_box("Backpack_TopFlap", (0.0, 0.215, 1.385), (0.292, 0.115, 0.105), pack_mat, rot=(-0.18, 0.0, 0.0), bev=0.030)
    pack_pocket = add_beveled_box("Backpack_Pocket", (0.0, 0.258, 1.195), (0.232, 0.056, 0.190), pack_mat, bev=0.022)
    pack_accent = add_beveled_box("Backpack_ReflectStrip", (0.0, 0.288, 1.268), (0.218, 0.016, 0.034), accent_mat, bev=0.008)
    pack_handle = add_beveled_box("Backpack_GrabLoop", (0.0, 0.145, 1.468), (0.095, 0.022, 0.035), leather_mat, bev=0.008)
    for p in (pack_main, pack_base, pack_flap, pack_pocket, pack_accent, pack_handle):
        attach_to_bone(p, arm, "Chest")

    # Dual vertical compression straps with brushed steel buckles
    for sx in (-0.088, 0.088):
        s_bar = add_beveled_box(f"PackCompStrap_{sx:+.2f}", (sx, 0.264, 1.305), (0.026, 0.018, 0.210), leather_mat, bev=0.005)
        s_buck = add_beveled_box(f"PackBuckle_{sx:+.2f}", (sx, 0.276, 1.318), (0.034, 0.016, 0.036), steel_mat, bev=0.004)
        attach_to_bone(s_bar, arm, "Chest")
        attach_to_bone(s_buck, arm, "Chest")

    # Brushed steel water bottle tucked into right side pouch
    bottle = add_cyl("Side_WaterBottle", (0.175, 0.185, 1.185), 0.038, 0.220, steel_mat, verts=16)
    bottle_cap = add_cyl("Side_BottleCap", (0.175, 0.185, 1.305), 0.034, 0.032, accent_mat, verts=14)
    attach_to_bone(bottle, arm, "Chest")
    attach_to_bone(bottle_cap, arm, "Chest")

    # Shoulder straps + front sternum strap
    for side, sx in (("L", -1.0), ("R", 1.0)):
        strap_top = add_beveled_box(f"PackStrap_{side}", (sx * 0.118, 0.0, 1.452), (0.050, 0.275, 0.026), pack_mat, bev=0.008)
        strap_f = add_beveled_box(f"PackStrapF_{side}", (sx * 0.118, -0.126, 1.258), (0.048, 0.024, 0.370), pack_mat, bev=0.008)
        attach_to_bone(strap_top, arm, "Chest")
        attach_to_bone(strap_f, arm, "Chest")
    sternum = add_beveled_box("Pack_SternumStrap", (0.0, -0.132, 1.320), (0.240, 0.018, 0.024), leather_mat, bev=0.005)
    attach_to_bone(sternum, arm, "Chest")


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
