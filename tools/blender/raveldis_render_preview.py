"""Raveldis Preview Renderer (lightweight Workbench/EEVEE preview PNG)."""
import bpy
import os


def render_preview(filepath, width=640, height=360):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = filepath
    bpy.ops.render.render(write_still=True)
    print(f"[RAVELDIS_PREVIEW] Rendered -> {filepath}")
