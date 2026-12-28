"""Raveldis Mesh Validator (triangles, UV, scale, degenerate faces, material slots)."""
import bmesh
import bpy


def validate_object(obj, max_tris=1000):
    issues = []
    mesh = obj.data
    mesh.calc_loop_triangles()
    tris = len(mesh.loop_triangles)
    if tris > max_tris:
        issues.append(f"Triangle count {tris} exceeds budget {max_tris}")
    if len(mesh.uv_layers) == 0:
        issues.append("Missing UV layer")
    if any(abs(s - 1.0) > 1e-4 for s in obj.scale):
        issues.append(f"Unapplied scale: {[round(s, 3) for s in obj.scale]}")
    if len(mesh.materials) == 0:
        issues.append("No material assigned")

    bm = bmesh.new()
    bm.from_mesh(mesh)
    degen = sum(1 for f in bm.faces if f.calc_area() < 1e-7)
    bm.free()
    if degen > 0:
        issues.append(f"Degenerate faces detected: {degen}")

    return {
        "name": obj.name,
        "triangles": tris,
        "budget": max_tris,
        "degenerate_faces": degen,
        "pass": len(issues) == 0,
        "issues": issues,
    }
