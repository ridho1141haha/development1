"""Raveldis FBX Exporter (Unity coordinate & scale compliant)."""
import bpy
import os
import sys


def export_fbx(filepath, apply_modifiers=True, selected_only=False):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=selected_only,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=apply_modifiers,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        object_types={"MESH"},
    )
    print(f"[RAVELDIS_FBX_EXPORT] Exported -> {filepath}")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--out" in args:
        idx = args.index("--out")
        if idx + 1 < len(args):
            export_fbx(args[idx + 1])
