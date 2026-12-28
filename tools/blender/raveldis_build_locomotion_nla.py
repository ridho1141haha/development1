"""P1.2-005A Recovery: Author 5 core original locomotion animations using explicit NLA strips
and export standalone Unity-ready Humanoid FBX clips into a NEW directory (preserving previous FBX).
Run:
  blender --background D:/Raveldis-Art/Characters/HumanPrototype01/Blender/CHR_Human_Prototype.blend --python tools/blender/raveldis_build_locomotion_nla.py -- --out D:/Raveldis-Art/Characters/HumanPrototype01/FBX/Animations_NLA
"""
import bpy
import json
import math
import os
import sys


def get_arg(flag, default=None):
    if flag in sys.argv:
        i = sys.argv.index(flag)
        if i + 1 < len(sys.argv):
            return sys.argv[i + 1]
    return default


OUT_DIR = get_arg("--out", os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "artifacts", "Animations_NLA"))
os.makedirs(OUT_DIR, exist_ok=True)
FPS = 30
bpy.context.scene.render.fps = FPS
DIAG = []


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


def clear_nla(arm):
    if arm.animation_data:
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)


def push_nla_and_export(arm, act, action_name, frame_end):
    # Push active action into an explicit NLA strip so Blender FBX emits an Animation Stack
    clear_nla(arm)
    track = arm.animation_data.nla_tracks.new()
    track.name = f"NLA_{action_name}"
    strip = track.strips.new(action_name, 1, act)
    strip.frame_end = frame_end
    arm.animation_data.action = None

    fcurves = len(act.fcurves) if hasattr(act, "fcurves") else -1
    DIAG.append({
        "action": action_name,
        "frame_range": [1, frame_end],
        "duration_s": round((frame_end - 1) / float(FPS), 3),
        "fcurves": fcurves,
        "nla_tracks": len(arm.animation_data.nla_tracks),
        "armature": arm.name,
    })

    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = frame_end
    out_path = os.path.join(OUT_DIR, f"{action_name}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={"ARMATURE"},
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
    )
    print(f"[RAVELDIS_NLA] EXPORTED {out_path} | fcurves={fcurves} | frames=1..{frame_end} | size={os.path.getsize(out_path)}B")


def build_idle(arm):
    arm.animation_data_create()
    act = bpy.data.actions.new("ANM-01_Idle")
    arm.animation_data.action = act
    clear_pose(arm)
    for f, breath, sway in ((1, 0.0, 0.0), (31, 1.8, 1.2), (61, 0.0, 0.0), (91, 1.6, -1.2), (121, 0.0, 0.0)):
        key_bone(arm, "Hips", f, (0, 0, sway), (0, 0, breath * 0.004))
        key_bone(arm, "Spine", f, (breath * 0.8, 0, -sway * 0.5))
        key_bone(arm, "Chest", f, (breath * 1.1, 0, 0))
        key_bone(arm, "LeftUpperArm", f, (0, -26 - breath * 0.7, 0))
        key_bone(arm, "RightUpperArm", f, (0, 26 + breath * 0.7, 0))
        key_bone(arm, "Head", f, (-breath * 0.5, 0, sway * 0.4))
    push_nla_and_export(arm, act, "ANM-01_Idle", 121)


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
    for f, l_dir, l_k, r_dir, r_k, bz in samples:
        key_bone(arm, "Hips", f, (lean_x * 0.35, 0, l_dir * 4.0), (0, 0, bz))
        key_bone(arm, "Spine", f, (lean_x * 0.65, 0, -l_dir * 3.5))
        key_bone(arm, "LeftUpperLeg", f, (l_dir * leg_amp, 0, 0))
        key_bone(arm, "LeftLowerLeg", f, (-l_k * knee_amp, 0, 0))
        key_bone(arm, "RightUpperLeg", f, (r_dir * leg_amp, 0, 0))
        key_bone(arm, "RightLowerLeg", f, (-r_k * knee_amp, 0, 0))
        key_bone(arm, "LeftUpperArm", f, (-l_dir * arm_amp, -24, 0))
        key_bone(arm, "LeftLowerArm", f, (-max(10, arm_amp * 0.65), 0, 0))
        key_bone(arm, "RightUpperArm", f, (-r_dir * arm_amp, 24, 0))
        key_bone(arm, "RightLowerArm", f, (-max(10, arm_amp * 0.65), 0, 0))
    push_nla_and_export(arm, act, name, frames)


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
        key_bone(arm, "LeftUpperArm", f, (-12, 18 + lift, 0))
        key_bone(arm, "RightUpperArm", f, (-12, -18 - lift, 0))
    push_nla_and_export(arm, act, "ANM-09_Airborne", 11)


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
        key_bone(arm, "LeftUpperArm", f, (squat * 14, -22, 0))
        key_bone(arm, "RightUpperArm", f, (squat * 14, 22, 0))
    push_nla_and_export(arm, act, "ANM-11_SoftLanding", 6)


def main():
    arm = bpy.data.objects.get("Armature")
    if not arm:
        raise RuntimeError("Armature not found")
    build_idle(arm)
    build_cycle(arm, "ANM-02_Walk", 31, leg_amp=26, knee_amp=34, arm_amp=22, lean_x=4, bob_z=0.022)
    build_cycle(arm, "ANM-03_Jog", 22, leg_amp=42, knee_amp=58, arm_amp=38, lean_x=11, bob_z=0.048)
    build_airborne(arm)
    build_landing(arm)
    diag_path = os.path.join(OUT_DIR, "nla-export-diagnostics.json")
    with open(diag_path, "w") as f:
        json.dump(DIAG, f, indent=2)
    print("[RAVELDIS_NLA] ALL 5 NLA CLIPS EXPORTED ->", diag_path)


if __name__ == "__main__":
    main()
