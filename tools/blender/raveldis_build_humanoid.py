"""Build Raveldis P1.2-004 Original Modular Humanoid Prototype (CHR_Human_Prototype).
Art direction: Hybrid B+E (80% anime cel-shading + 20% grounded semi-realistic medieval detail).
Height: 1.75m, ~7.2 head proportions, modular separable hair/cloak/bag/clothing, Unity Humanoid rig (~61 bones).
Run:
  blender --background --python tools/blender/raveldis_build_humanoid.py -- --root D:/Raveldis-Art/Characters/HumanPrototype01
"""
import bpy
import bmesh
import json
import math
import os
import sys
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_ROOT = os.path.join(os.path.dirname(os.path.dirname(SCRIPT_DIR)), "artifacts", "Characters", "HumanPrototype01")


def get_arg(flag, default=None):
    if flag in sys.argv:
        idx = sys.argv.index(flag)
        if idx + 1 < len(sys.argv):
            return sys.argv[idx + 1]
    return default


ROOT = os.environ.get("RAVELDIS_CHAR_ROOT", get_arg("--root", DEFAULT_ROOT))
DIRS = {k: os.path.join(ROOT, k) for k in ("Blender", "FBX", "Textures", "Rig", "Previews", "Validation", "Reports")}
for d in DIRS.values():
    os.makedirs(d, exist_ok=True)


def hex_rgba(h, a=1.0):
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, a)


PALETTE = {
    "Skin": hex_rgba("#F2D2BE"),
    "Hair": hex_rgba("#382D2A"),
    "EyeIris": hex_rgba("#A97839"),
    "EyeWhite": hex_rgba("#F5F2EB"),
    "EyePupil": hex_rgba("#231A16"),
    "Eyebrow": hex_rgba("#302521"),
    "Linen": hex_rgba("#D8C6A1"),
    "Cloak": hex_rgba("#98483A"),
    "Trousers": hex_rgba("#493B33"),
    "Boots": hex_rgba("#67452F"),
    "Belt": hex_rgba("#503427"),
    "Metal": hex_rgba("#A9956D"),
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, rgba, roughness=0.68, metallic=0.0):
    mat = bpy.data.materials.new(name=f"MAT_CHR_{name}")
    mat.diffuse_color = rgba
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return mat


def make_empty(name, parent=None, loc=(0, 0, 0)):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    if parent:
        obj.parent = parent
    return obj


def add_tube_loft(bm, rings, segments=16, close_start=False, close_end=False):
    """rings: list of (center_vec, rx, ry, rot_euler_or_None)."""
    all_verts = []
    for c, rx, ry, rot in rings:
        ring = []
        rmat = rot.to_matrix() if rot else Matrix.Identity(3)
        for i in range(segments):
            ang = 2.0 * math.pi * i / segments
            local = Vector((math.cos(ang) * rx, math.sin(ang) * ry, 0.0))
            pos = c + (rmat @ local)
            ring.append(bm.verts.new(pos))
        all_verts.append(ring)

    for r_idx in range(len(all_verts) - 1):
        r0 = all_verts[r_idx]
        r1 = all_verts[r_idx + 1]
        for i in range(segments):
            j = (i + 1) % segments
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))

    if close_start:
        c = bm.verts.new(rings[0][0])
        r0 = all_verts[0]
        for i in range(segments):
            bm.faces.new((r0[(i + 1) % segments], r0[i], c))
    if close_end:
        c = bm.verts.new(rings[-1][0])
        r1 = all_verts[-1]
        for i in range(segments):
            bm.faces.new((r1[i], r1[(i + 1) % segments], c))


def finalize_mesh(name, bm, mat, parent, collection=None, smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
    # Smart UV unwrap
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    if parent:
        obj.parent = parent
    return obj


def build_armature(root_empty):
    arm_data = bpy.data.armatures.new("CHR_Human_Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    arm_obj.parent = root_empty
    arm_obj.show_in_front = True

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent_name=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent_name:
            b.parent = eb[parent_name]
            b.use_connect = connect
        return b

    # Core spine (1.75m adult, feet at Z=0, facing -Y)
    add_bone("Hips", (0, 0, 0.96), (0, 0, 1.07))
    add_bone("Spine", (0, 0, 1.07), (0, -0.005, 1.21), "Hips", True)
    add_bone("Chest", (0, -0.005, 1.21), (0, -0.01, 1.36), "Spine", True)
    add_bone("UpperChest", (0, -0.01, 1.36), (0, -0.005, 1.46), "Chest", True)
    add_bone("Neck", (0, -0.005, 1.46), (0, -0.005, 1.54), "UpperChest", True)
    add_bone("Head", (0, -0.005, 1.54), (0, -0.005, 1.75), "Neck", True)
    add_bone("LeftEye", (0.032, -0.088, 1.635), (0.032, -0.115, 1.635), "Head")
    add_bone("RightEye", (-0.032, -0.088, 1.635), (-0.032, -0.115, 1.635), "Head")

    # Arms (A-pose ~30 deg downward)
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        add_bone(f"{side}Shoulder", (0.055 * s, 0.0, 1.43), (0.17 * s, 0.0, 1.425), "UpperChest")
        add_bone(f"{side}UpperArm", (0.17 * s, 0.0, 1.425), (0.37 * s, 0.015, 1.23), f"{side}Shoulder", True)
        add_bone(f"{side}LowerArm", (0.37 * s, 0.015, 1.23), (0.55 * s, 0.0, 1.05), f"{side}UpperArm", True)
        add_bone(f"{side}Hand", (0.55 * s, 0.0, 1.05), (0.615 * s, 0.0, 0.99), f"{side}LowerArm", True)

        # 5 stylized fingers x 3 bones (Unity Humanoid friendly -> ~61 total bones)
        hand_base = Vector((0.595 * s, 0.0, 1.005))
        d_arm = Vector((0.65 * s, 0.0, -0.60)).normalized()
        for f_name, f_off, f_len in (
            ("Thumb", Vector((-0.015 * s, -0.028, 0.02)), 0.022),
            ("Index", Vector((0.022 * s, -0.024, -0.015)), 0.024),
            ("Middle", Vector((0.026 * s, -0.004, -0.018)), 0.026),
            ("Ring", Vector((0.023 * s, 0.014, -0.016)), 0.024),
            ("Little", Vector((0.018 * s, 0.030, -0.012)), 0.020),
        ):
            p0 = hand_base + f_off
            prev = f"{side}Hand"
            for seg_i, seg_name in enumerate(("Proximal", "Intermediate", "Distal")):
                p1 = p0 + d_arm * (f_len * (1.0 - 0.12 * seg_i))
                bname = f"{side}Hand{f_name}{seg_i + 1}"
                add_bone(bname, p0, p1, prev, seg_i > 0)
                prev = bname
                p0 = p1

    # Legs
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        add_bone(f"{side}UpperLeg", (0.098 * s, 0.0, 0.94), (0.105 * s, -0.01, 0.51), "Hips")
        add_bone(f"{side}LowerLeg", (0.105 * s, -0.01, 0.51), (0.108 * s, 0.01, 0.095), f"{side}UpperLeg", True)
        add_bone(f"{side}Foot", (0.108 * s, 0.01, 0.095), (0.108 * s, -0.105, 0.028), f"{side}LowerLeg", True)
        add_bone(f"{side}Toes", (0.108 * s, -0.105, 0.028), (0.108 * s, -0.175, 0.018), f"{side}Foot", True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_body_meshes(body_root, mats):
    # Torso + Pelvis + Neck (deformable multi-loop anatomical loft)
    bm = bmesh.new()
    torso_rings = [
        (Vector((0, 0.005, 0.89)), 0.138, 0.096, None),
        (Vector((0, 0.002, 0.95)), 0.150, 0.104, None),
        (Vector((0, 0.000, 1.03)), 0.136, 0.092, None),
        (Vector((0, -0.003, 1.12)), 0.128, 0.088, None),
        (Vector((0, -0.008, 1.22)), 0.146, 0.098, None),
        (Vector((0, -0.010, 1.32)), 0.168, 0.108, None),
        (Vector((0, -0.008, 1.40)), 0.174, 0.102, None),
        (Vector((0, -0.005, 1.45)), 0.118, 0.084, None),
        (Vector((0, -0.005, 1.47)), 0.056, 0.056, None),
        (Vector((0, -0.005, 1.54)), 0.053, 0.054, None),
    ]
    add_tube_loft(bm, torso_rings, segments=20, close_start=True, close_end=True)
    torso = finalize_mesh("CHR_Body_Torso", bm, mats["Skin"], body_root)

    # Head (clean anime jaw & cranium proportions ~0.23m tall)
    bm = bmesh.new()
    head_rings = [
        (Vector((0, -0.022, 1.525)), 0.022, 0.024, None),
        (Vector((0, -0.024, 1.545)), 0.054, 0.064, None),
        (Vector((0, -0.018, 1.575)), 0.072, 0.084, None),
        (Vector((0, -0.010, 1.615)), 0.084, 0.096, None),
        (Vector((0, -0.004, 1.655)), 0.088, 0.102, None),
        (Vector((0, 0.004, 1.695)), 0.082, 0.098, None),
        (Vector((0, 0.006, 1.725)), 0.062, 0.078, None),
        (Vector((0, 0.006, 1.744)), 0.028, 0.036, None),
    ]
    add_tube_loft(bm, head_rings, segments=24, close_start=True, close_end=True)
    # Ears
    for s in (1.0, -1.0):
        bmesh.ops.create_uvsphere(
            bm, u_segments=10, v_segments=8, radius=0.022,
            matrix=Matrix.Translation((0.087 * s, 0.002, 1.622)) @ Matrix.Diagonal((0.45, 0.72, 1.15, 1.0))
        )
    # Subtle stylized nose bridge
    bmesh.ops.create_uvsphere(
        bm, u_segments=8, v_segments=6, radius=0.013,
        matrix=Matrix.Translation((0.0, -0.101, 1.608)) @ Matrix.Diagonal((0.75, 1.0, 1.15, 1.0))
    )
    head = finalize_mesh("CHR_Body_Head", bm, mats["Skin"], body_root)

    # Arms + Hands (orient loft rings perpendicular to actual arm axis!)
    arm_objs = []
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        bm = bmesh.new()
        p_start = Vector((0.155 * s, 0.0, 1.425))
        p_end = Vector((0.635 * s, 0.0, 0.968))
        arm_dir = (p_end - p_start).normalized()
        rot = arm_dir.to_track_quat("Z", "Y").to_euler()
        arm_pts = [
            (0.00, 0.056, 0.054),
            (0.14, 0.050, 0.049),
            (0.32, 0.045, 0.044),
            (0.42, 0.041, 0.040),  # elbow loop 1
            (0.46, 0.039, 0.039),  # elbow center
            (0.51, 0.040, 0.040),  # elbow loop 2
            (0.68, 0.036, 0.035),
            (0.82, 0.029, 0.027),  # wrist
            (0.91, 0.038, 0.020),  # palm
            (1.00, 0.030, 0.014),  # fingers silhouette
        ]
        arm_rings = [(p_start.lerp(p_end, t), rx, ry, rot) for t, rx, ry in arm_pts]
        add_tube_loft(bm, arm_rings, segments=14, close_start=True, close_end=True)
        # Thumb
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=8, radius1=0.012, radius2=0.008, depth=0.050,
            matrix=Matrix.Translation((0.580 * s, -0.032, 1.012)) @ Euler((math.radians(52), math.radians(-20 * s), 0)).to_matrix().to_4x4()
        )
        arm_objs.append(finalize_mesh(f"CHR_Body_{side}Arm", bm, mats["Skin"], body_root))

    # Legs (hidden base under trousers/boots, clean knee deformation loops)
    leg_objs = []
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        bm = bmesh.new()
        leg_rings = [
            (Vector((0.098 * s, 0.0, 0.94)), 0.080, 0.084, None),
            (Vector((0.100 * s, -0.004, 0.78)), 0.072, 0.075, None),
            (Vector((0.104 * s, -0.008, 0.56)), 0.058, 0.060, None),  # knee loop 1
            (Vector((0.105 * s, -0.010, 0.51)), 0.055, 0.056, None),  # knee center
            (Vector((0.106 * s, -0.005, 0.46)), 0.056, 0.057, None),  # knee loop 2
            (Vector((0.107 * s, 0.006, 0.31)), 0.055, 0.058, None),   # calf
            (Vector((0.108 * s, 0.010, 0.14)), 0.040, 0.042, None),   # ankle
            (Vector((0.108 * s, 0.010, 0.085)), 0.040, 0.042, None),
        ]
        add_tube_loft(bm, leg_rings, segments=14, close_start=True, close_end=True)
        leg_objs.append(finalize_mesh(f"CHR_Body_{side}Leg", bm, mats["Skin"], body_root))

    return [torso, head] + arm_objs + leg_objs


def build_appearance(app_root, mats):
    # Hair: stylized sculpted clumps (#382D2A), separable!
    bm = bmesh.new()
    # Cranium base cap
    bmesh.ops.create_uvsphere(
        bm, u_segments=20, v_segments=14, radius=0.102,
        matrix=Matrix.Translation((0.0, 0.014, 1.668)) @ Matrix.Diagonal((0.96, 1.06, 0.94, 1.0))
    )
    # Front bangs clumps hugging forehead cleanly
    for x, z, tilt, sc in (
        (-0.056, 1.678, -0.18, (0.028, 0.030, 0.062)),
        (-0.024, 1.684, -0.08, (0.030, 0.028, 0.068)),
        (0.010, 1.686, 0.06, (0.031, 0.028, 0.070)),
        (0.046, 1.680, 0.16, (0.028, 0.030, 0.064)),
    ):
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=10, radius1=sc[0], radius2=0.006, depth=sc[2] * 1.35,
            matrix=Matrix.Translation((x, -0.082, z - 0.010)) @ Euler((math.radians(164), tilt, 0)).to_matrix().to_4x4()
        )
    # Side locks framing jaw
    for s in (1.0, -1.0):
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=10, radius1=0.032, radius2=0.008, depth=0.125,
            matrix=Matrix.Translation((0.086 * s, -0.018, 1.615)) @ Euler((math.radians(176), math.radians(6 * s), 0)).to_matrix().to_4x4()
        )
    # Back layered clumps
    for i, ang in enumerate((-0.45, -0.18, 0.0, 0.18, 0.45)):
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=8, radius1=0.042, radius2=0.010, depth=0.155,
            matrix=Matrix.Translation((math.sin(ang) * 0.095, 0.082 + math.cos(ang) * 0.022, 1.605))
            @ Euler((math.radians(-162), math.radians(math.degrees(ang) * 0.35), 0)).to_matrix().to_4x4()
        )
    hair = finalize_mesh("CHR_Appearance_Hair", bm, mats["Hair"], app_root)

    # Eyes (anime stylized sclera + warm amber iris sitting cleanly on face front)
    bm = bmesh.new()
    for s in (1.0, -1.0):
        bmesh.ops.create_uvsphere(
            bm, u_segments=14, v_segments=10, radius=0.017,
            matrix=Matrix.Translation((0.032 * s, -0.097, 1.630)) @ Matrix.Diagonal((1.05, 0.45, 1.18, 1.0))
        )
    eyes = finalize_mesh("CHR_Appearance_Eyes", bm, mats["EyeIris"], app_root)

    # Eyebrows
    bm = bmesh.new()
    for s in (1.0, -1.0):
        bmesh.ops.create_cube(
            bm, size=1.0,
            matrix=Matrix.Translation((0.033 * s, -0.102, 1.656))
            @ Euler((0, math.radians(-8 * s), 0)).to_matrix().to_4x4()
            @ Matrix.Diagonal((0.040, 0.010, 0.006, 1.0))
        )
    brows = finalize_mesh("CHR_Appearance_Eyebrows", bm, mats["Eyebrow"], app_root)
    return [hair, eyes, brows]


def build_equipment(eq_root, mats):
    # UpperClothing: cream linen shirt (#D8C6A1) + rolled sleeves
    bm = bmesh.new()
    shirt_rings = [
        (Vector((0, 0.002, 0.965)), 0.156, 0.112, None),
        (Vector((0, 0.000, 1.04)), 0.144, 0.100, None),
        (Vector((0, -0.003, 1.13)), 0.136, 0.096, None),
        (Vector((0, -0.008, 1.23)), 0.155, 0.106, None),
        (Vector((0, -0.010, 1.33)), 0.178, 0.116, None),
        (Vector((0, -0.008, 1.41)), 0.184, 0.110, None),
        (Vector((0, -0.005, 1.465)), 0.098, 0.084, None),
    ]
    add_tube_loft(bm, shirt_rings, segments=22, close_start=False, close_end=False)
    # Sleeves oriented cleanly along arm axis, tucked into torso socket with rounded shoulder cap
    for s in (1.0, -1.0):
        p_start = Vector((0.122 * s, 0.0, 1.418))
        p_end = Vector((0.635 * s, 0.0, 0.968))
        rot = (p_end - p_start).normalized().to_track_quat("Z", "Y").to_euler()
        sleeve_pts = [(0.00, 0.056, 0.056), (0.06, 0.070, 0.068), (0.22, 0.062, 0.060), (0.44, 0.056, 0.055), (0.64, 0.052, 0.051)]
        sleeve_rings = [(p_start.lerp(p_end, t), rx, ry, rot) for t, rx, ry in sleeve_pts]
        add_tube_loft(bm, sleeve_rings, segments=14, close_start=True, close_end=False)
    upper = finalize_mesh("CHR_Equip_UpperClothing", bm, mats["Linen"], eq_root)

    # LowerClothing: dark brown trousers (#493B33)
    bm = bmesh.new()
    pelvis_rings = [
        (Vector((0, 0.005, 0.87)), 0.148, 0.106, None),
        (Vector((0, 0.002, 0.96)), 0.156, 0.110, None),
        (Vector((0, 0.002, 1.00)), 0.148, 0.104, None),
    ]
    add_tube_loft(bm, pelvis_rings, segments=20, close_start=True, close_end=False)
    for s in (1.0, -1.0):
        pant_rings = [
            (Vector((0.098 * s, 0.0, 0.94)), 0.089, 0.093, None),
            (Vector((0.100 * s, -0.004, 0.78)), 0.080, 0.084, None),
            (Vector((0.104 * s, -0.008, 0.56)), 0.066, 0.068, None),
            (Vector((0.105 * s, -0.010, 0.51)), 0.064, 0.065, None),
            (Vector((0.106 * s, -0.005, 0.46)), 0.065, 0.066, None),
            (Vector((0.107 * s, 0.006, 0.32)), 0.063, 0.066, None),
            (Vector((0.108 * s, 0.010, 0.24)), 0.056, 0.058, None),
        ]
        add_tube_loft(bm, pant_rings, segments=16, close_start=True, close_end=False)
    lower = finalize_mesh("CHR_Equip_LowerClothing", bm, mats["Trousers"], eq_root)

    # Footwear: simple leather boots (#67452F) with cuffed top & rounded toe, soles flat at Z=0.0
    bm = bmesh.new()
    for s in (1.0, -1.0):
        boot_rings = [
            (Vector((0.108 * s, 0.010, 0.30)), 0.072, 0.074, None),
            (Vector((0.108 * s, 0.010, 0.25)), 0.064, 0.066, None),
            (Vector((0.108 * s, 0.010, 0.16)), 0.056, 0.058, None),
            (Vector((0.108 * s, 0.010, 0.08)), 0.052, 0.056, None),
        ]
        add_tube_loft(bm, boot_rings, segments=16, close_start=False, close_end=False)
        bmesh.ops.create_uvsphere(
            bm, u_segments=14, v_segments=10, radius=1.0,
            matrix=Matrix.Translation((0.108 * s, -0.056, 0.044)) @ Matrix.Diagonal((0.056, 0.125, 0.044, 1.0))
        )
    boots = finalize_mesh("CHR_Equip_Footwear", bm, mats["Boots"], eq_root)

    # Belt + brass buckle (#503427 / #A9956D) with clean radial clearance outside shirt hem
    bm = bmesh.new()
    belt_rings = [
        (Vector((0, 0.001, 0.990)), 0.168, 0.124, None),
        (Vector((0, 0.000, 1.040)), 0.163, 0.119, None),
    ]
    add_tube_loft(bm, belt_rings, segments=22, close_start=False, close_end=False)
    bmesh.ops.create_cube(
        bm, size=1.0,
        matrix=Matrix.Translation((0.0, -0.126, 1.015)) @ Matrix.Diagonal((0.058, 0.018, 0.050, 1.0))
    )
    belt = finalize_mesh("CHR_Equip_Belt", bm, mats["Belt"], eq_root)

    # Short earthy-red traveling cloak (#98483A), separable!
    bm = bmesh.new()
    cols = 10
    rows = 6
    grid = []
    for r in range(rows):
        t = r / (rows - 1)
        z = 1.46 - t * 0.56
        radius_x = 0.165 + t * 0.105
        radius_y = 0.118 + t * 0.085
        row_v = []
        for c in range(cols):
            u = c / (cols - 1)
            ang = math.radians(-10 + u * 200)  # wraps around back & shoulders
            px = math.cos(ang) * radius_x
            py = math.sin(ang) * radius_y + 0.028
            row_v.append(bm.verts.new(Vector((px, py, z))))
        grid.append(row_v)
    for r in range(rows - 1):
        for c in range(cols - 1):
            bm.faces.new((grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.014)
    cloak = finalize_mesh("CHR_Equip_Cloak", bm, mats["Cloak"], eq_root)

    # ShoulderBag: small leather pouch at right hip + strap across torso, separable!
    bm = bmesh.new()
    bmesh.ops.create_cube(
        bm, size=1.0,
        matrix=Matrix.Translation((-0.185, 0.018, 0.945))
        @ Euler((0, math.radians(-6), math.radians(10))).to_matrix().to_4x4()
        @ Matrix.Diagonal((0.085, 0.165, 0.195, 1.0))
    )
    bmesh.ops.create_cube(
        bm, size=1.0,
        matrix=Matrix.Translation((-0.01, -0.108, 1.215))
        @ Euler((0, math.radians(38), 0)).to_matrix().to_4x4()
        @ Matrix.Diagonal((0.030, 0.014, 0.52, 1.0))
    )
    bag = finalize_mesh("CHR_Equip_ShoulderBag", bm, mats["Boots"], eq_root)

    return [upper, lower, boots, belt, cloak, bag]


def auto_skin_mesh(mesh_obj, arm_obj):
    """Distance-based smooth bone weighting normalized with max 4 influences per vertex."""
    # Force-rigid map for appearance / accessories attached cleanly to single bones
    name = mesh_obj.name
    rigid_bone = None
    if "Hair" in name or "Eyes" in name or "Eyebrows" in name or "Body_Head" in name:
        rigid_bone = "Head"
    elif "Belt" in name or "ShoulderBag" in name:
        rigid_bone = "Hips"
    elif "Cloak" in name:
        rigid_bone = "UpperChest"

    deform_bones = [b for b in arm_obj.data.bones if not b.name.startswith("LeftHand") or len(b.name) < 12]
    # Keep only core body bones for automatic weighting so finger bones don't pull torso/arms
    core_names = {
        "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes",
        "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes",
    }
    deform_bones = [b for b in arm_obj.data.bones if b.name in core_names]

    mesh_obj.modifiers.new(name="Armature", type="ARMATURE").object = arm_obj
    for b in arm_obj.data.bones:
        if b.name not in mesh_obj.vertex_groups:
            mesh_obj.vertex_groups.new(name=b.name)

    if rigid_bone:
        vg = mesh_obj.vertex_groups[rigid_bone]
        vg.add(list(range(len(mesh_obj.data.vertices))), 1.0, "REPLACE")
        return

    # Precompute bone segments in world space
    segs = []
    for b in deform_bones:
        h = arm_obj.matrix_world @ b.head_local
        t = arm_obj.matrix_world @ b.tail_local
        segs.append((b.name, h, t))

    def dist_to_seg(p, a, b):
        ab = b - a
        l2 = ab.length_squared
        if l2 < 1e-8:
            return (p - a).length
        u = max(0.0, min(1.0, (p - a).dot(ab) / l2))
        return (p - (a + ab * u)).length

    mw = mesh_obj.matrix_world
    for v in mesh_obj.data.vertices:
        p = mw @ v.co
        # Filter left/right side strictly for limbs so opposite limbs never steal weights
        weights = []
        for bname, h, t in segs:
            if p.x > 0.04 and bname.startswith("Right"):
                continue
            if p.x < -0.04 and bname.startswith("Left"):
                continue
            if "Arm" in name and not (bname.startswith("Left" if "Left" in name else "Right") and ("Shoulder" in bname or "Arm" in bname or "Hand" in bname)):
                continue
            if "Leg" in name and not (bname.startswith("Left" if "Left" in name else "Right") and ("Leg" in bname or "Foot" in bname or "Toes" in bname or bname == "Hips")):
                continue
            d = dist_to_seg(p, h, t)
            w = 1.0 / (d ** 3.2 + 1e-4)
            weights.append((bname, w))
        if not weights:
            weights = [("Hips", 1.0)]
        weights.sort(key=lambda kv: kv[1], reverse=True)
        top4 = weights[:4]
        s = sum(w for _, w in top4)
        for bname, w in top4:
            mesh_obj.vertex_groups[bname].add([v.index], w / s, "REPLACE")


def validate_rig_and_weights(mesh_objs, arm_obj):
    unweighted = 0
    max_influences = 0
    total_tris = 0
    for obj in mesh_objs:
        mesh = obj.data
        total_tris += sum(max(0, len(p.vertices) - 2) for p in mesh.polygons)
        for v in mesh.vertices:
            infs = [g for g in v.groups if g.weight > 1e-5]
            if not infs:
                unweighted += 1
            if len(infs) > max_influences:
                max_influences = len(infs)
    return {
        "bones": len(arm_obj.data.bones),
        "meshes": len(mesh_objs),
        "total_tris": total_tris,
        "unweighted_vertices": unweighted,
        "max_influences_per_vertex": max_influences,
        "height_m": round(max(v.co.z for o in mesh_objs for v in o.data.vertices) - min(v.co.z for o in mesh_objs for v in o.data.vertices), 3),
    }


def setup_render(res_x=800, res_y=800):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.image_settings.file_format = "PNG"
    scene.world = bpy.data.worlds.new("WarmGray")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.62, 0.59, 0.56, 1.0)
        bg.inputs["Strength"].default_value = 0.45
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = -0.35
    # Key + fill sun
    sun_d = bpy.data.lights.new("KeyLight", "SUN")
    sun_d.energy = 1.9
    sun_o = bpy.data.objects.new("KeyLight", sun_d)
    bpy.context.collection.objects.link(sun_o)
    sun_o.rotation_euler = (math.radians(52), math.radians(15), math.radians(-35))

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50
    cam_o = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o
    return cam_o


def point_cam(cam, loc, target):
    cam.location = Vector(loc)
    direction = Vector(target) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def render_to(filepath):
    bpy.context.scene.render.filepath = filepath
    bpy.ops.render.render(write_still=True)


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)


def apply_pose(arm_obj, pose_id):
    reset_pose(arm_obj)
    p = arm_obj.pose.bones
    def rot(name, x=0, y=0, z=0):
        if name in p:
            p[name].rotation_euler = (math.radians(x), math.radians(y), math.radians(z))

    if pose_id == "RIG-01":  # Neutral standing
        rot("LeftUpperArm", 0, -28, 0); rot("RightUpperArm", 0, 28, 0)
    elif pose_id == "RIG-02":  # A-pose
        pass
    elif pose_id == "RIG-03":  # T-pose
        rot("LeftUpperArm", 0, 42, 0); rot("RightUpperArm", 0, -42, 0)
    elif pose_id == "RIG-04":  # Arms raised
        rot("LeftUpperArm", 0, 115, 0); rot("RightUpperArm", 0, -115, 0)
    elif pose_id == "RIG-05":  # Elbows 90 deg
        rot("LeftLowerArm", -90, 0, 0); rot("RightLowerArm", -90, 0, 0)
    elif pose_id == "RIG-06":  # Knees 90 deg
        rot("LeftUpperLeg", 45, 0, 0); rot("LeftLowerLeg", -90, 0, 0)
    elif pose_id == "RIG-07":  # Crouch
        p["Hips"].location = (0, 0, -0.32)
        rot("LeftUpperLeg", 65, 0, 0); rot("LeftLowerLeg", -110, 0, 0)
        rot("RightUpperLeg", 65, 0, 0); rot("RightLowerLeg", -110, 0, 0)
        rot("Spine", 22, 0, 0); rot("LeftUpperArm", 35, 0, 0); rot("RightUpperArm", 35, 0, 0)
    elif pose_id == "RIG-08":  # Forward stride
        rot("LeftUpperLeg", 36, 0, 0); rot("LeftLowerLeg", -18, 0, 0)
        rot("RightUpperLeg", -28, 0, 0); rot("RightLowerLeg", -26, 0, 0)
        rot("LeftUpperArm", -32, 0, 0); rot("RightUpperArm", 34, 0, 0)
    elif pose_id == "RIG-09":  # Torso twist
        rot("Spine", 0, 0, 22); rot("Chest", 0, 0, 18); rot("Head", 0, 0, -18)
    elif pose_id == "RIG-10":  # Jump prep
        p["Hips"].location = (0, 0, -0.22)
        rot("LeftUpperLeg", 52, 0, 0); rot("LeftLowerLeg", -85, 0, 0)
        rot("RightUpperLeg", 52, 0, 0); rot("RightLowerLeg", -85, 0, 0)
        rot("LeftUpperArm", -45, 0, 0); rot("RightUpperArm", -45, 0, 0)
    elif pose_id == "RIG-11":  # Jump airborne
        p["Hips"].location = (0, 0, 0.25)
        rot("LeftUpperLeg", 48, 0, 0); rot("LeftLowerLeg", -72, 0, 0)
        rot("RightUpperLeg", -20, 0, 0); rot("RightLowerLeg", -32, 0, 0)
        rot("LeftUpperArm", 0, 88, 0); rot("RightUpperArm", 0, -88, 0)
    elif pose_id == "RIG-12":  # Landing pose
        p["Hips"].location = (0, 0, -0.26)
        rot("LeftUpperLeg", 58, 0, 0); rot("LeftLowerLeg", -95, 0, 0)
        rot("RightUpperLeg", 42, 0, 0); rot("RightLowerLeg", -70, 0, 0)
        rot("Spine", 20, 0, 0); rot("LeftUpperArm", 20, 28, 0); rot("RightUpperArm", 20, -28, 0)
    bpy.context.view_layer.update()


def main():
    clear_scene()
    mats = {k: make_mat(k, v, roughness=0.45 if k == "Metal" else 0.72, metallic=0.65 if k == "Metal" else 0.0) for k, v in PALETTE.items()}

    root = make_empty("CHR_Human_Prototype")
    arm_obj = build_armature(root)
    body_root = make_empty("Body", root)
    app_root = make_empty("Appearance", root)
    eq_root = make_empty("Equipment", root)
    sock_root = make_empty("Sockets", root)

    for sname, loc in (
        ("Socket_Head", (0, 0, 1.76)),
        ("Socket_Back", (0, 0.14, 1.32)),
        ("Socket_RightHand", (-0.61, 0, 0.99)),
        ("Socket_LeftHand", (0.61, 0, 0.99)),
        ("Socket_WaistLeft", (0.16, 0, 1.00)),
        ("Socket_WaistRight", (-0.16, 0, 1.00)),
    ):
        make_empty(sname, sock_root, loc)

    body = build_body_meshes(body_root, mats)
    app = build_appearance(app_root, mats)
    eq = build_equipment(eq_root, mats)
    all_meshes = body + app + eq

    for m in all_meshes:
        auto_skin_mesh(m, arm_obj)

    report = validate_rig_and_weights(all_meshes, arm_obj)
    min_z = min(v.co.z for o in all_meshes for v in o.data.vertices)
    max_z = max(v.co.z for o in all_meshes for v in o.data.vertices)
    report["vertex_min_z_m"] = round(min_z, 4)
    report["vertex_max_z_m"] = round(max_z, 4)
    report["version"] = "v2.1"
    report["objects"] = {m.name: sum(max(0, len(p.vertices) - 2) for p in m.data.polygons) for m in all_meshes}
    with open(os.path.join(DIRS["Validation"], "rig-validation.json"), "w") as f:
        json.dump(report, f, indent=2)
    print("[RAVELDIS_HUMANOID] VALIDATION:", json.dumps(report))

    blend_path = os.path.join(DIRS["Blender"], "CHR_Human_Prototype.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    # Export FBX (clean A-pose, Unity friendly)
    fbx_path = os.path.join(DIRS["FBX"], "CHR_Human_Prototype.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for m in all_meshes:
        m.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        apply_scale_options="FBX_SCALE_UNITS",
    )

    # Renders: front, side, back, 3/4, pose previews
    cam = setup_render(720, 720)
    point_cam(cam, (0.0, -3.1, 0.92), (0.0, 0.0, 0.88))
    render_to(os.path.join(DIRS["Previews"], "01_front_apose.png"))
    point_cam(cam, (3.1, 0.0, 0.92), (0.0, 0.0, 0.88))
    render_to(os.path.join(DIRS["Previews"], "02_side_apose.png"))
    point_cam(cam, (0.0, 3.1, 0.92), (0.0, 0.0, 0.88))
    render_to(os.path.join(DIRS["Previews"], "03_back_apose.png"))
    point_cam(cam, (2.2, -2.2, 1.15), (0.0, 0.0, 0.88))
    render_to(os.path.join(DIRS["Previews"], "04_three_quarter.png"))
    point_cam(cam, (0.35, -0.95, 1.63), (0.0, 0.0, 1.62))
    render_to(os.path.join(DIRS["Previews"], "05_face_closeup.png"))

    # Render 12 deformation poses (RIG-01..RIG-12)
    point_cam(cam, (1.8, -2.55, 1.05), (0.0, 0.0, 0.88))
    for i in range(1, 13):
        pid = f"RIG-{i:02d}"
        apply_pose(arm_obj, pid)
        render_to(os.path.join(DIRS["Previews"], f"pose_{pid}.png"))
    reset_pose(arm_obj)
    print(f"[RAVELDIS_HUMANOID] COMPLETE: blend={blend_path} | fbx={fbx_path}")


if __name__ == "__main__":
    main()
