"""Rig and convert an unrigged humanoid GLB character into a Unity-ready Humanoid FBX
plus 5 matched locomotion animation clips (Idle, Walk, Jog, Airborne, SoftLanding)
and unpacked 2K textures.

Run:
  blender --background --factory-startup --python tools/blender/raveldis_rig_glb_character.py -- \
    --glb <path.glb> --fbx-out <ModelsDir> --anim-out <AnimationsDir> --tex-out <TexturesDir> --preview-out <PreviewDir>
"""
import bpy
import bmesh
import math
import os
import sys
from mathutils import Euler, Matrix, Vector


def get_arg(flag, default=None):
    if flag in sys.argv:
        i = sys.argv.index(flag)
        if i + 1 < len(sys.argv):
            return sys.argv[i + 1]
    return default


GLB_PATH = get_arg("--glb")
FBX_OUT_DIR = get_arg("--fbx-out")
ANIM_OUT_DIR = get_arg("--anim-out")
TEX_OUT_DIR = get_arg("--tex-out")
PREVIEW_OUT_DIR = get_arg("--preview-out")
TARGET_HEIGHT = float(get_arg("--height", "1.75"))
TARGET_TRIS = int(get_arg("--target-tris", "28000"))
FPS = 30


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_and_normalize_mesh(glb_path):
    bpy.ops.import_scene.gltf(filepath=glb_path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError("No MESH found in GLB")

    # Join if multiple meshes exist
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()

    obj = bpy.context.view_layer.objects.active
    obj.name = "CHR_Traveler_Body"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Compute world bounds
    coords = [obj.matrix_world @ v.co for v in obj.data.vertices]
    min_x = min(c.x for c in coords)
    max_x = max(c.x for c in coords)
    min_y = min(c.y for c in coords)
    max_y = max(c.y for c in coords)
    min_z = min(c.z for c in coords)
    max_z = max(c.z for c in coords)
    height = max_z - min_z
    scale_f = TARGET_HEIGHT / max(height, 1e-4)
    center_x = 0.5 * (min_x + max_x)
    center_y = 0.5 * (min_y + max_y)

    # Center X/Y, place feet at Z=0, scale uniformly to TARGET_HEIGHT
    for v in obj.data.vertices:
        v.co.x = (v.co.x - center_x) * scale_f
        v.co.y = (v.co.y - center_y) * scale_f
        v.co.z = (v.co.z - min_z) * scale_f
    obj.data.update()

    # Weld tiny seam duplicates so heat weighting behaves cleanly
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0004)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    cur_tris = sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)
    if cur_tris > TARGET_TRIS:
        ratio = max(0.25, min(0.95, float(TARGET_TRIS) / float(cur_tris)))
        mod = obj.modifiers.new("DecimateBudget", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    final_tris = sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)
    for p in obj.data.polygons:
        p.use_smooth = True
    print(f"[RAVELDIS_GLB] NORMALIZED {obj.name} | scale={scale_f:.4f} | verts={len(obj.data.vertices)} | tris={final_tris}")
    return obj


def extract_textures(tex_out_dir):
    os.makedirs(tex_out_dir, exist_ok=True)
    saved = {}
    for img in bpy.data.images:
        if img.size[0] == 0 or img.size[1] == 0:
            continue
        lname = img.name.lower()
        if "normal" in lname:
            out_name = "TEX_CHR_Traveler_Normal.png"
        elif "metallic" in lname or "roughness" in lname:
            out_name = "TEX_CHR_Traveler_ORM.png"
        else:
            out_name = "TEX_CHR_Traveler_BaseMap.png"

        # Downscale 4K -> 2K for optimal mobile + PC memory budget while keeping sharp anime details
        if img.size[0] > 2048 or img.size[1] > 2048:
            img.scale(2048, 2048)
        out_path = os.path.join(tex_out_dir, out_name)
        img.filepath_raw = out_path
        img.file_format = "PNG"
        img.save()
        saved[out_name] = out_path
        print(f"[RAVELDIS_GLB] TEXTURE SAVED: {out_path} ({img.size[0]}x{img.size[1]})")
    return saved


def build_humanoid_armature():
    arm_data = bpy.data.armatures.new("CHR_Human_Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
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

    # Spine & Head fitted precisely to scaled 1.75m Traveler GLB (facing -Y, feet at Z=0)
    add_bone("Hips", (0.0, 0.000, 0.87), (0.0, 0.000, 1.00))
    add_bone("Spine", (0.0, 0.000, 1.00), (0.0, 0.000, 1.18), "Hips", True)
    add_bone("Chest", (0.0, 0.000, 1.18), (0.0, 0.000, 1.35), "Spine", True)
    add_bone("UpperChest", (0.0, 0.000, 1.35), (0.0, 0.000, 1.45), "Chest", True)
    add_bone("Neck", (0.0, 0.000, 1.45), (0.0, -0.005, 1.53), "UpperChest", True)
    add_bone("Head", (0.0, -0.005, 1.53), (0.0, -0.010, 1.74), "Neck", True)

    # Arms fitted precisely to GLB sleeves/elbows/wrists (~24 deg gentle A-pose)
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        add_bone(f"{side}Shoulder", (0.055 * s, 0.005, 1.39), (0.165 * s, 0.005, 1.37), "UpperChest")
        add_bone(f"{side}UpperArm", (0.165 * s, 0.005, 1.37), (0.285 * s, 0.015, 1.10), f"{side}Shoulder", True)
        add_bone(f"{side}LowerArm", (0.285 * s, 0.015, 1.10), (0.365 * s, -0.020, 0.88), f"{side}UpperArm", True)
        add_bone(f"{side}Hand", (0.365 * s, -0.020, 0.88), (0.405 * s, -0.032, 0.76), f"{side}LowerArm", True)

    # Legs fitted precisely to GLB trousers & boots
    for side, s in (("Left", 1.0), ("Right", -1.0)):
        add_bone(f"{side}UpperLeg", (0.105 * s, 0.005, 0.86), (0.120 * s, 0.010, 0.48), "Hips")
        add_bone(f"{side}LowerLeg", (0.120 * s, 0.010, 0.48), (0.135 * s, 0.030, 0.12), f"{side}UpperLeg", True)
        add_bone(f"{side}Foot", (0.135 * s, 0.030, 0.12), (0.138 * s, -0.060, 0.035), f"{side}LowerLeg", True)
        add_bone(f"{side}Toes", (0.138 * s, -0.060, 0.035), (0.140 * s, -0.135, 0.025), f"{side}Foot", True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def point_seg_dist(p, a, b):
    ab = b - a
    denom = ab.length_squared
    if denom < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / denom))
    proj = a + ab * t
    return (p - proj).length


def apply_fallback_anatomical_weights(mesh_obj, arm_obj, only_unweighted=False):
    bones = [(b.name, b.head_local.copy(), b.tail_local.copy()) for b in arm_obj.data.bones]
    vgs = {}
    for bname, _, _ in bones:
        vg = mesh_obj.vertex_groups.get(bname)
        if vg is None:
            vg = mesh_obj.vertex_groups.new(name=bname)
        vgs[bname] = vg

    arm_set_L = {"LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand"}
    arm_set_R = {"RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand"}
    leg_set_L = {"LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes"}
    leg_set_R = {"RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes"}
    torso_set = {"Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"}

    fixed = 0
    for v in mesh_obj.data.vertices:
        if only_unweighted:
            total_w = sum(g.weight for g in v.groups)
            if total_w > 0.01:
                continue
        p = v.co
        # Restrict candidate bones by anatomical side/region to prevent cross-limb sticking
        if p.z < 0.84:
            if p.x > 0.24 and p.z > 0.65:
                allowed = arm_set_L
            elif p.x < -0.24 and p.z > 0.65:
                allowed = arm_set_R
            elif p.x >= 0.0:
                allowed = leg_set_L | {"Hips"}
            else:
                allowed = leg_set_R | {"Hips"}
        elif p.z > 1.44:
            allowed = {"UpperChest", "Neck", "Head"}
        else:
            # Upper body: separate outer arms cleanly from torso/pouch
            arm_boundary = 0.195 + max(0.0, (1.35 - p.z)) * 0.26
            if p.x > arm_boundary:
                allowed = arm_set_L
            elif p.x < -arm_boundary:
                allowed = arm_set_R
            else:
                allowed = torso_set | {"LeftShoulder", "RightShoulder"}

        scored = []
        for bname, h, t in bones:
            if bname not in allowed:
                continue
            d = point_seg_dist(p, h, t)
            scored.append((d, bname))
        scored.sort(key=lambda x: x[0])
        top = scored[:3]
        inv = [(1.0 / ((d + 0.018) ** 3), bname) for d, bname in top]
        s = sum(w for w, _ in inv)
        for w, bname in inv:
            vgs[bname].add([v.index], w / s, "REPLACE")
        fixed += 1
    return fixed


def bind_mesh_to_armature(mesh_obj, arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    auto_ok = False
    try:
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        weighted = sum(1 for v in mesh_obj.data.vertices if sum(g.weight for g in v.groups) > 0.01)
        cov = weighted / max(1, len(mesh_obj.data.vertices))
        print(f"[RAVELDIS_GLB] ARMATURE_AUTO coverage={cov*100:.2f}% ({weighted}/{len(mesh_obj.data.vertices)})")
        if cov >= 0.90:
            auto_ok = True
            if weighted < len(mesh_obj.data.vertices):
                filled = apply_fallback_anatomical_weights(mesh_obj, arm_obj, only_unweighted=True)
                print(f"[RAVELDIS_GLB] Filled {filled} remaining unweighted vertices cleanly.")
    except Exception as ex:
        print(f"[RAVELDIS_GLB] ARMATURE_AUTO exception: {ex}")

    if not auto_ok:
        bpy.ops.object.parent_set(type="ARMATURE_NAME")
        filled = apply_fallback_anatomical_weights(mesh_obj, arm_obj, only_unweighted=False)
        print(f"[RAVELDIS_GLB] Applied anatomical smooth fallback weights to {filled} vertices.")

    # Normalize & limit to max 4 bone influences per vertex (Unity SkinnedMeshRenderer requirement)
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)


def clear_nla(arm):
    if arm.animation_data:
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)


def key_bone(arm, name, frame, rot_deg=(0, 0, 0), loc=None):
    pb = arm.pose.bones.get(name)
    if not pb:
        return
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)
    if loc is not None:
        pb.location = loc
        pb.keyframe_insert(data_path="location", frame=frame)


def key_bone_armature_rot(arm, name, frame, world_rot_deg=(0, 0, 0), loc=None):
    pb = arm.pose.bones.get(name)
    b = arm.data.bones.get(name)
    if not pb or not b:
        return
    rest_rot = b.matrix_local.to_3x3()
    world_mat = Euler(tuple(math.radians(a) for a in world_rot_deg), "XYZ").to_matrix()
    local_mat = rest_rot.inverted() @ world_mat @ rest_rot
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = local_mat.to_euler("XYZ")
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)
    if loc is not None:
        pb.location = loc
        pb.keyframe_insert(data_path="location", frame=frame)


def build_idle(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-01_Idle")
    arm.animation_data.action = act
    clear_pose(arm)
    # Rest pose already has ~24 deg gentle A-pose; adduct +14 deg -> ~10 deg natural relaxed standing
    for f, breath, sway in ((1, 0.0, 0.0), (31, 1.5, 1.0), (61, 0.0, 0.0), (91, 1.4, -1.0), (121, 0.0, 0.0)):
        key_bone(arm, "Hips", f, (0, 0, sway), (0, 0, breath * 0.003))
        key_bone(arm, "Spine", f, (breath * 0.7, 0, -sway * 0.5))
        key_bone(arm, "Chest", f, (breath * 0.9, 0, 0))
        key_bone_armature_rot(arm, "LeftShoulder", f, (0.0, 2.0 - breath * 0.3, 0.0))
        key_bone_armature_rot(arm, "RightShoulder", f, (0.0, -2.0 + breath * 0.3, 0.0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-3.0 - breath * 0.4, 14.0 - breath * 0.4, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-3.0 - breath * 0.4, -14.0 + breath * 0.4, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-10.0 - breath * 0.4, 2.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-10.0 - breath * 0.4, -2.0, 0.0))
        key_bone(arm, "Head", f, (-breath * 0.4, 0, sway * 0.4))
    return act, 121


def build_cycle(arm, name, frames, leg_amp, knee_amp, arm_amp, lean_x, bob_z):
    arm.animation_data_create()
    act = bpy.data.actions.new(name)
    arm.animation_data.action = act
    clear_pose(arm)
    half = 1 + (frames - 1) // 2
    samples = [
        (1, 1.0, 0.2, -1.0, 0.6, -bob_z),
        (1 + (frames - 1) // 4, 0.0, 0.9, 0.0, 0.1, bob_z),
        (half, -1.0, 0.6, 1.0, 0.2, -bob_z),
        (1 + ((frames - 1) * 3) // 4, 0.0, 0.1, 0.0, 0.9, bob_z),
        (frames, 1.0, 0.2, -1.0, 0.6, -bob_z),
    ]
    elbow_bend = max(14.0, arm_amp * 0.75)
    for f, l_dir, l_k, r_dir, r_k, bz in samples:
        key_bone(arm, "Hips", f, (lean_x * 0.35, 0, l_dir * 3.5), (0, 0, bz))
        key_bone(arm, "Spine", f, (lean_x * 0.65, 0, -l_dir * 3.0))
        key_bone_armature_rot(arm, "LeftUpperLeg", f, (-l_dir * leg_amp, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerLeg", f, (l_k * knee_amp, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperLeg", f, (-r_dir * leg_amp, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerLeg", f, (r_k * knee_amp, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (l_dir * arm_amp, 12.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-elbow_bend - max(0.0, -l_dir) * 12.0, 2.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (r_dir * arm_amp, -12.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-elbow_bend - max(0.0, -r_dir) * 12.0, -2.0, 0.0))
    return act, frames


def build_airborne(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-09_Airborne")
    arm.animation_data.action = act
    clear_pose(arm)
    for f, lift in ((1, 0.0), (6, 4.0), (11, 0.0)):
        key_bone(arm, "Hips", f, (-4, 0, 0), (0, 0, 0.0))
        key_bone_armature_rot(arm, "LeftUpperLeg", f, (-28 - lift, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerLeg", f, (48 + lift, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperLeg", f, (-10 + lift * 0.5, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerLeg", f, (24, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-16.0 - lift, -6.0 - lift * 0.4, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-24.0, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-16.0 - lift, 6.0 + lift * 0.4, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-24.0, 0.0, 0.0))
    return act, 11


def build_landing(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-11_SoftLanding")
    arm.animation_data.action = act
    clear_pose(arm)
    for f, squat in ((1, 0.0), (3, 1.0), (6, 0.0)):
        key_bone(arm, "Hips", f, (squat * 7, 0, 0), (0, 0, -squat * 0.12))
        key_bone(arm, "Spine", f, (squat * 10, 0, 0))
        key_bone_armature_rot(arm, "LeftUpperLeg", f, (-squat * 34, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerLeg", f, (squat * 58, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperLeg", f, (-squat * 30, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerLeg", f, (squat * 52, 0.0, 0.0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-10.0 - squat * 12.0, 10.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-18.0 - squat * 8.0, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-10.0 - squat * 12.0, -10.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-18.0 - squat * 8.0, 0.0, 0.0))
    return act, 6


def select_char(arm, mesh_obj):
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm


def export_base(arm, mesh_obj, fbx_out_dir):
    os.makedirs(fbx_out_dir, exist_ok=True)
    clear_nla(arm)
    if arm.animation_data:
        arm.animation_data.action = None
    clear_pose(arm)
    select_char(arm, mesh_obj)
    out = os.path.join(fbx_out_dir, "CHR_Human_Prototype.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        mesh_smooth_type="FACE",
    )
    print(f"[RAVELDIS_GLB] BASE FBX EXPORTED: {out} | size={os.path.getsize(out)}B")


def export_clip(arm, mesh_obj, act, name, frame_end, anim_out_dir):
    os.makedirs(anim_out_dir, exist_ok=True)
    clear_nla(arm)
    tr = arm.animation_data.nla_tracks.new()
    tr.name = f"NLA_{name}"
    st = tr.strips.new(name, 1, act)
    st.frame_end = frame_end
    arm.animation_data.action = None
    clear_pose(arm)
    bpy.context.scene.frame_set(1)
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = frame_end
    select_char(arm, mesh_obj)
    out = os.path.join(anim_out_dir, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
    )
    print(f"[RAVELDIS_GLB] CLIP FBX EXPORTED: {out} | frames=1..{frame_end} | size={os.path.getsize(out)}B")


def render_pose_checks(arm, preview_out_dir, idle_act, walk_act):
    if not preview_out_dir:
        return
    os.makedirs(preview_out_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 640
    world = bpy.data.worlds.new("PrevW")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.25, 0.28, 0.32, 1.0)
    ld = bpy.data.lights.new("Sun", type="SUN")
    ld.energy = 3.0
    lo = bpy.data.objects.new("Sun", ld)
    bpy.context.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(45), 0, math.radians(30))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.ortho_scale = 2.15
    co = bpy.data.objects.new("Cam", cd)
    bpy.context.collection.objects.link(co)
    scene.camera = co

    for label, act, frame, cam_loc, cam_rot in (
        ("rig_idle_front.png", idle_act, 1, (0, -3.0, 0.88), (math.radians(90), 0, 0)),
        ("rig_walk_34.png", walk_act, 1, (2.2, -2.2, 0.88), (math.radians(90), 0, math.radians(45))),
    ):
        clear_nla(arm)
        arm.animation_data.action = act
        bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()
        lu = arm.pose.bones.get("LeftUpperArm")
        ldir = (lu.tail - lu.head).normalized()
        ang = math.degrees(math.acos(max(-1.0, min(1.0, ldir.dot(Vector((0, 0, -1)))))))
        co.location = cam_loc
        co.rotation_euler = cam_rot
        out = os.path.join(preview_out_dir, label)
        scene.render.filepath = out
        bpy.ops.render.render(write_still=True)
        print(f"[RAVELDIS_GLB] PREVIEW {out} | leftArmAngleFromDown={ang:.1f}deg")


def main():
    if not GLB_PATH or not FBX_OUT_DIR or not ANIM_OUT_DIR or not TEX_OUT_DIR:
        raise RuntimeError("Missing required args: --glb --fbx-out --anim-out --tex-out")
    clear_scene()
    bpy.context.scene.render.fps = FPS
    mesh_obj = import_and_normalize_mesh(GLB_PATH)
    extract_textures(TEX_OUT_DIR)
    arm = build_humanoid_armature()
    bind_mesh_to_armature(mesh_obj, arm)
    export_base(arm, mesh_obj, FBX_OUT_DIR)

    idle_act, idle_end = build_idle(arm)
    walk_act, walk_end = build_cycle(arm, "ANM-02_Walk", 31, leg_amp=26, knee_amp=34, arm_amp=22, lean_x=4, bob_z=0.020)
    jog_act, jog_end = build_cycle(arm, "ANM-03_Jog", 22, leg_amp=40, knee_amp=56, arm_amp=36, lean_x=10, bob_z=0.042)
    air_act, air_end = build_airborne(arm)
    land_act, land_end = build_landing(arm)

    for name, act, fend in (
        ("ANM-01_Idle", idle_act, idle_end),
        ("ANM-02_Walk", walk_act, walk_end),
        ("ANM-03_Jog", jog_act, jog_end),
        ("ANM-09_Airborne", air_act, air_end),
        ("ANM-11_SoftLanding", land_act, land_end),
    ):
        export_clip(arm, mesh_obj, act, name, fend, ANIM_OUT_DIR)

    render_pose_checks(arm, PREVIEW_OUT_DIR, idle_act, walk_act)
    print("[RAVELDIS_GLB] ALL DONE")


if __name__ == "__main__":
    main()
