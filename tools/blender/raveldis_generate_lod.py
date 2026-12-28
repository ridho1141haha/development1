"""Raveldis LOD Candidate Generator (non-destructive copy)."""
import bpy


def generate_lods(source_obj, ratios=(0.5, 0.25)):
    created = []
    for idx, r in enumerate(ratios, start=1):
        copy = source_obj.copy()
        copy.data = source_obj.data.copy()
        copy.name = f"{source_obj.name}_LOD{idx}"
        bpy.context.collection.objects.link(copy)
        mod = copy.modifiers.new(name=f"Decimate_LOD{idx}", type="DECIMATE")
        mod.ratio = r
        bpy.ops.object.select_all(action="DESELECT")
        copy.select_set(True)
        bpy.context.view_layer.objects.active = copy
        bpy.ops.object.modifier_apply(modifier=mod.name)
        created.append(copy)
    return created
