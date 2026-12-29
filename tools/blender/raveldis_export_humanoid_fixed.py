"""P1.2-005A.1 Root-Cause Fix: Re-export CHR_Human_Prototype & 5 core locomotion clips
with FBX_SCALE_ALL (eliminates Blender 100x Armature scale!) + identical skeleton+mesh hierarchy
so Unity 6 imports ALL 6 FBX files cleanly as Humanoid (humanMotion == true!).
Run:
  blender --background D:/Raveldis-Art/Characters/HumanPrototype01/Blender/CHR_Human_Prototype.blend --python tools/blender/raveldis_export_humanoid_fixed.py -- --out D:/Raveldis-Art/Characters/HumanPrototype01/FBX_Humanoid_V2
"""
import bpy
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


OUT_DIR = get_arg("--out", os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "artifacts", "FBX_Humanoid_V2"))
ANIM_DIR = get_arg("--anim-out", os.path.join(OUT_DIR, "Animations"))
ANIMS_ONLY = "--anims-only" in sys.argv
os.makedirs(ANIM_DIR, exist_ok=True)
FPS = 30
bpy.context.scene.render.fps = FPS


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)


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
    """Apply an armature-space Euler rotation (X=pitch/swing, Y=roll/adduct, Z=yaw)
    converted cleanly into the pose bone's local space so skewed A-pose bone axes
    never rotate around the wrong axis."""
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


def clear_nla(arm):
    if arm.animation_data:
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)


def select_char(arm, meshes):
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm


def export_base_model(arm, meshes):
    clear_nla(arm)
    if arm.animation_data:
        arm.animation_data.action = None
    clear_pose(arm)
    select_char(arm, meshes)
    out = os.path.join(OUT_DIR, "CHR_Human_Prototype.fbx")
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
    print(f"[RAVELDIS_FIX] BASE EXPORTED: {out} | size={os.path.getsize(out)}B")


def export_clip(arm, ref_mesh, act, name, frame_end):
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
    # Include the full armature + 1 lightweight torso mesh so Unity Humanoid avatar matches base model
    select_char(arm, [ref_mesh])
    out = os.path.join(ANIM_DIR, f"{name}.fbx")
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
    print(f"[RAVELDIS_FIX] CLIP EXPORTED: {out} | frames=1..{frame_end} | size={os.path.getsize(out)}B")


def build_idle(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-01_Idle")
    arm.animation_data.action = act
    clear_pose(arm)
    # Relaxed standing idle: arms adducted cleanly from 45-deg A-pose to ~11 deg from vertical,
    # subtle elbow bend forward, gentle chest breathing & weight sway, zero root motion drift.
    for f, breath, sway in ((1, 0.0, 0.0), (31, 1.8, 1.2), (61, 0.0, 0.0), (91, 1.6, -1.2), (121, 0.0, 0.0)):
        key_bone(arm, "Hips", f, (0, 0, sway), (0, 0, breath * 0.003))
        key_bone(arm, "Spine", f, (breath * 0.8, 0, -sway * 0.5))
        key_bone(arm, "Chest", f, (breath * 1.1, 0, 0))
        key_bone_armature_rot(arm, "LeftShoulder", f, (0.0, 4.0 - breath * 0.4, 0.0))
        key_bone_armature_rot(arm, "RightShoulder", f, (0.0, -4.0 + breath * 0.4, 0.0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-4.0 - breath * 0.5, 34.0 - breath * 0.6, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-4.0 - breath * 0.5, -34.0 + breath * 0.6, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-14.0 - breath * 0.5, 3.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-14.0 - breath * 0.5, -3.0, 0.0))
        key_bone(arm, "Head", f, (-breath * 0.5, 0, sway * 0.4))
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
    elbow_bend = max(18.0, arm_amp * 0.85)
    for f, l_dir, l_k, r_dir, r_k, bz in samples:
        key_bone(arm, "Hips", f, (lean_x * 0.35, 0, l_dir * 4.0), (0, 0, bz))
        key_bone(arm, "Spine", f, (lean_x * 0.65, 0, -l_dir * 3.5))
        key_bone(arm, "LeftUpperLeg", f, (l_dir * leg_amp, 0, 0))
        key_bone(arm, "LeftLowerLeg", f, (-l_k * knee_amp, 0, 0))
        key_bone(arm, "RightUpperLeg", f, (r_dir * leg_amp, 0, 0))
        key_bone(arm, "RightLowerLeg", f, (-r_k * knee_amp, 0, 0))
        key_bone_armature_rot(arm, "LeftShoulder", f, (0.0, 3.0, 0.0))
        key_bone_armature_rot(arm, "RightShoulder", f, (0.0, -3.0, 0.0))
        # Opposite arm swings forward (-X in armature space) when leg swings forward
        key_bone_armature_rot(arm, "LeftUpperArm", f, (l_dir * arm_amp, 31.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-elbow_bend - max(0.0, -l_dir) * 14.0, 2.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (r_dir * arm_amp, -31.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-elbow_bend - max(0.0, -r_dir) * 14.0, -2.0, 0.0))
    return act, frames


def build_airborne(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-09_Airborne")
    arm.animation_data.action = act
    clear_pose(arm)
    for f, lift in ((1, 0.0), (6, 4.0), (11, 0.0)):
        key_bone(arm, "Hips", f, (-4, 0, 0), (0, 0, 0.0))
        key_bone(arm, "LeftUpperLeg", f, (32 + lift, 0, 0))
        key_bone(arm, "LeftLowerLeg", f, (-52 - lift, 0, 0))
        key_bone(arm, "RightUpperLeg", f, (12 - lift * 0.5, 0, 0))
        key_bone(arm, "RightLowerLeg", f, (-26, 0, 0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-18.0 - lift, 12.0 - lift * 0.5, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-28.0, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-18.0 - lift, -12.0 + lift * 0.5, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-28.0, 0.0, 0.0))
    return act, 11


def build_landing(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-11_SoftLanding")
    arm.animation_data.action = act
    clear_pose(arm)
    for f, squat in ((1, 0.0), (3, 1.0), (6, 0.0)):
        key_bone(arm, "Hips", f, (squat * 8, 0, 0), (0, 0, -squat * 0.14))
        key_bone(arm, "Spine", f, (squat * 12, 0, 0))
        key_bone(arm, "LeftUpperLeg", f, (squat * 38, 0, 0))
        key_bone(arm, "LeftLowerLeg", f, (-squat * 64, 0, 0))
        key_bone(arm, "RightUpperLeg", f, (squat * 34, 0, 0))
        key_bone(arm, "RightLowerLeg", f, (-squat * 58, 0, 0))
        key_bone_armature_rot(arm, "LeftUpperArm", f, (-12.0 - squat * 14.0, 28.0 - squat * 6.0, 0.0))
        key_bone_armature_rot(arm, "LeftLowerArm", f, (-22.0 - squat * 10.0, 0.0, 0.0))
        key_bone_armature_rot(arm, "RightUpperArm", f, (-12.0 - squat * 14.0, -28.0 + squat * 6.0, 0.0))
        key_bone_armature_rot(arm, "RightLowerArm", f, (-22.0 - squat * 10.0, 0.0, 0.0))
    return act, 6


def verify_pose_arm_bounds(arm, clip_name, sample_frame):
    bpy.context.scene.frame_set(sample_frame)
    bpy.context.view_layer.update()
    lu = arm.pose.bones.get("LeftUpperArm")
    ll = arm.pose.bones.get("LeftLowerArm")
    lh = arm.pose.bones.get("LeftHand")
    ru = arm.pose.bones.get("RightUpperArm")
    rh = arm.pose.bones.get("RightHand")
    if lu and ll and lh and ru and rh:
        l_dir = (lu.tail - lu.head).normalized()
        angle_from_down_deg = math.degrees(math.acos(max(-1.0, min(1.0, l_dir.dot(Vector((0, 0, -1)))))))
        print(
            f"[RAVELDIS_POSE_VERIFY] {clip_name}@f{sample_frame} | "
            f"upperArmAngleFromDown={angle_from_down_deg:.1f}deg | "
            f"LHand={tuple(round(v, 3) for v in lh.tail)} | RHand={tuple(round(v, 3) for v in rh.tail)}"
        )


def main():
    arm = bpy.data.objects.get("Armature")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    ref_mesh = bpy.data.objects.get("CHR_Body_Torso") or meshes[0]
    if not ANIMS_ONLY:
        export_base_model(arm, meshes)
    for builder in (
        lambda: ("ANM-01_Idle",) + build_idle(arm),
        lambda: ("ANM-02_Walk",) + build_cycle(arm, "ANM-02_Walk", 31, 26, 34, 22, 4, 0.022),
        lambda: ("ANM-03_Jog",) + build_cycle(arm, "ANM-03_Jog", 22, 42, 58, 38, 11, 0.048),
        lambda: ("ANM-09_Airborne",) + build_airborne(arm),
        lambda: ("ANM-11_SoftLanding",) + build_landing(arm),
    ):
        name, act, fend = builder()
        verify_pose_arm_bounds(arm, name, 1)
        if fend >= 30:
            verify_pose_arm_bounds(arm, name, min(31, fend))
        export_clip(arm, ref_mesh, act, name, fend)
    print("[RAVELDIS_FIX] ALL HUMANOID FBX FILES EXPORTED CLEANLY")


if __name__ == "__main__":
    main()
