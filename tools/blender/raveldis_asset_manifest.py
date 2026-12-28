"""Raveldis Asset Manifest JSON Writer."""
import datetime
import json
import os


def write_manifest(filepath, asset_id, name, category, source_blend, fbx_path, preview_path, validation, lods=None):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    data = {
        "asset_id": asset_id,
        "name": name,
        "category": category,
        "style_direction": "Hybrid B+E (80% Anime Cel-Shading + 20% Semi-Realistic Medieval)",
        "generated_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
        "source_blend": source_blend,
        "export_fbx": fbx_path,
        "preview_png": preview_path,
        "validation": validation,
        "lods": lods or [],
    }
    with open(filepath, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
    print(f"[RAVELDIS_MANIFEST] Wrote -> {filepath}")
