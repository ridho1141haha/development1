"""Raveldis Blender Asset Audit Utility (CLI).
Usage: blender --background <file.blend> --python raveldis_asset_audit.py -- --out <report.json>
"""
import bpy
import json
import sys


def get_arg(flag, default=None):
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        for i, a in enumerate(args):
            if a == flag and i + 1 < len(args):
                return args[i + 1]
    return default


def audit_scene():
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    total_tris = 0
    total_verts = 0
    items = []
    for obj in meshes:
        mesh = obj.data
        mesh.calc_loop_triangles()
        tris = len(mesh.loop_triangles)
        verts = len(mesh.vertices)
        total_tris += tris
        total_verts += verts
        has_uv = len(mesh.uv_layers) > 0
        scale_applied = all(abs(s - 1.0) < 1e-4 for s in obj.scale)
        mats = [m.name for m in mesh.materials if m]
        items.append({
            "name": obj.name,
            "triangles": tris,
            "vertices": verts,
            "has_uv": has_uv,
            "scale": [round(s, 4) for s in obj.scale],
            "scale_applied": scale_applied,
            "materials": mats,
            "material_slots": len(mesh.materials),
        })
    return {
        "blender_version": bpy.app.version_string,
        "mesh_count": len(meshes),
        "total_triangles": total_tris,
        "total_vertices": total_verts,
        "objects": items,
    }


def main():
    report = audit_scene()
    out_path = get_arg("--out")
    if out_path:
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump(report, f, indent=2)
    print("[RAVELDIS_BLENDER_AUDIT]", json.dumps(report))


if __name__ == "__main__":
    main()
