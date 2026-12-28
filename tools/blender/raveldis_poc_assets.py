"""Build 3 Proof-of-Concept Assets for Raveldis P1.2-003 (Hybrid B+E):
  ASSET-01: Peti kayu (ENV_Laren_WoodCrate, <=500 tris)
  ASSET-02: Batu kapur (ENV_Laren_LimestoneRock, <=800 tris + LOD1/LOD2)
  ASSET-03: Pagar kayu modular (ENV_Laren_ModularFence, <=1000 tris)
Run: blender --background --python raveldis_poc_assets.py
"""
import bpy
import bmesh
import math
import os
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from raveldis_export_fbx import export_fbx
from raveldis_validate_mesh import validate_object
from raveldis_generate_lod import generate_lods
from raveldis_render_preview import render_preview
from raveldis_asset_manifest import write_manifest

ROOT = os.environ.get(
    "RAVELDIS_ASSET_PIPELINE_ROOT",
    os.path.join(os.path.dirname(os.path.dirname(SCRIPT_DIR)), "artifacts", "AssetPipeline"),
)
if "--root" in sys.argv:
    idx = sys.argv.index("--root")
    if idx + 1 < len(sys.argv):
        ROOT = sys.argv[idx + 1]
BLEND_DIR = os.path.join(ROOT, "Source", "Blender")
FBX_DIR = os.path.join(ROOT, "Export", "FBX")
PREV_DIR = os.path.join(ROOT, "Previews")
VAL_DIR = os.path.join(ROOT, "Validation")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, rgba):
    mat = bpy.data.materials.new(name=name)
    mat.diffuse_color = rgba
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = 0.72
    return mat


def setup_camera(loc, target):
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = loc
    import mathutils
    direction = mathutils.Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj


def finalize_uv_and_join(objs, final_name, mat):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    main = bpy.context.view_layer.objects.active
    main.name = final_name
    main.data.materials.clear()
    main.data.materials.append(mat)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    return main


def build_crate():
    clear_scene()
    wood = make_mat("MAT_Laren_WeatheredWood", (0.52, 0.34, 0.19, 1.0))
    parts = []
    # Main body box (0.85m x 0.75m x 0.85m, pivot at ground y=0 -> z=0 in Blender)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.375))
    body = bpy.context.active_object
    body.scale = (0.85, 0.85, 0.75)
    parts.append(body)
    # 4 corner trim planks
    for sx in (-0.40, 0.40):
        for sy in (-0.40, 0.40):
            bpy.ops.mesh.primitive_cube_add(size=1.0, location=(sx, sy, 0.375))
            p = bpy.context.active_object
            p.scale = (0.09, 0.09, 0.79)
            parts.append(p)
    # Top & bottom cross slats
    for sz in (0.05, 0.70):
        for sy in (-0.425, 0.425):
            bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, sy, sz))
            s = bpy.context.active_object
            s.scale = (0.89, 0.04, 0.09)
            parts.append(s)

    obj = finalize_uv_and_join(parts, "ENV_Laren_WoodCrate_LOD0", wood)
    val = validate_object(obj, max_tris=500)
    blend_p = os.path.join(BLEND_DIR, "ENV_Laren_WoodCrate.blend")
    fbx_p = os.path.join(FBX_DIR, "ENV_Laren_WoodCrate.fbx")
    prev_p = os.path.join(PREV_DIR, "ASSET-01-wood-crate.png")
    man_p = os.path.join(VAL_DIR, "ASSET-01-wood-crate.json")
    bpy.ops.wm.save_as_mainfile(filepath=blend_p)
    export_fbx(fbx_p, selected_only=False)
    setup_camera((1.9, -1.8, 1.35), (0, 0, 0.38))
    render_preview(prev_p)
    write_manifest(man_p, "ASSET-01", "ENV_Laren_WoodCrate", "Props", blend_p, fbx_p, prev_p, val)


def build_limestone():
    clear_scene()
    stone = make_mat("MAT_Laren_Limestone", (0.74, 0.70, 0.59, 1.0))
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.65, location=(0, 0, 0.25))
    obj = bpy.context.active_object
    # Slightly flatten into a stepping-stone/boulder shape
    obj.scale = (1.35, 1.15, 0.42)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for v in bm.verts:
        # Deterministic natural weathering ripple
        n = math.sin(v.co.x * 4.5 + v.co.y * 3.1) * 0.045
        v.co.x += n * 0.6
        v.co.z = max(-0.02, v.co.z + n * 0.4)
    bm.to_mesh(obj.data)
    bm.free()

    obj = finalize_uv_and_join([obj], "ENV_Laren_LimestoneRock_LOD0", stone)
    lods = generate_lods(obj, ratios=(0.55, 0.30))
    val = validate_object(obj, max_tris=800)
    lod_info = [validate_object(l, max_tris=500) for l in lods]

    blend_p = os.path.join(BLEND_DIR, "ENV_Laren_LimestoneRock.blend")
    fbx_p = os.path.join(FBX_DIR, "ENV_Laren_LimestoneRock.fbx")
    prev_p = os.path.join(PREV_DIR, "ASSET-02-limestone-rock.png")
    man_p = os.path.join(VAL_DIR, "ASSET-02-limestone-rock.json")
    bpy.ops.wm.save_as_mainfile(filepath=blend_p)
    export_fbx(fbx_p, selected_only=False)
    for l in lods:
        l.hide_render = True
    setup_camera((2.2, -2.0, 1.3), (0, 0, 0.25))
    render_preview(prev_p)
    write_manifest(man_p, "ASSET-02", "ENV_Laren_LimestoneRock", "Nature", blend_p, fbx_p, prev_p, val, lod_info)


def build_fence():
    clear_scene()
    wood = make_mat("MAT_Laren_WeatheredWood", (0.50, 0.33, 0.19, 1.0))
    parts = []
    # 2m modular span: 2 vertical posts + 2 horizontal rails + 1 diagonal brace
    for sx in (-1.0, 1.0):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(sx, 0, 0.55))
        p = bpy.context.active_object
        p.scale = (0.14, 0.14, 1.10)
        parts.append(p)
    for sz in (0.40, 0.85):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, sz))
        r = bpy.context.active_object
        r.scale = (2.10, 0.08, 0.10)
        parts.append(r)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.62))
    brace = bpy.context.active_object
    brace.scale = (1.95, 0.06, 0.08)
    brace.rotation_euler = (0, math.radians(14), 0)
    parts.append(brace)

    obj = finalize_uv_and_join(parts, "ENV_Laren_ModularFence_LOD0", wood)
    val = validate_object(obj, max_tris=1000)
    blend_p = os.path.join(BLEND_DIR, "ENV_Laren_ModularFence.blend")
    fbx_p = os.path.join(FBX_DIR, "ENV_Laren_ModularFence.fbx")
    prev_p = os.path.join(PREV_DIR, "ASSET-03-modular-fence.png")
    man_p = os.path.join(VAL_DIR, "ASSET-03-modular-fence.json")
    bpy.ops.wm.save_as_mainfile(filepath=blend_p)
    export_fbx(fbx_p, selected_only=False)
    setup_camera((2.6, -2.9, 1.3), (0, 0, 0.55))
    render_preview(prev_p)
    write_manifest(man_p, "ASSET-03", "ENV_Laren_ModularFence", "Architecture", blend_p, fbx_p, prev_p, val)


if __name__ == "__main__":
    build_crate()
    build_limestone()
    build_fence()
    print("[RAVELDIS_POC] All 3 PoC assets built, validated, exported & previewed.")
