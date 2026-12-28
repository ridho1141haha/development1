# Raveldis Blender Automation Toolkit (`P1.2-003`)

**Default CLI Engine:** `C:\Program Files\Blender Foundation\Blender 4.5\blender.exe` (`4.5.12 LTS`; `5.2.0 LTS` juga terinstal).

## Daftar Skrip
- `raveldis_asset_audit.py` — Audit triangle, vertex, UV, scale, dan material slot via JSON.
- `raveldis_export_fbx.py` — Export `.fbx` standar Unity (`-Z Forward / Y Up`, scale `1.0`).
- `raveldis_generate_lod.py` — Pembuat kandidat `LOD1`/`LOD2` non-destruktif (`Decimate`).
- `raveldis_validate_mesh.py` — Validator budget triangle, UV, scale, material, dan degenerate faces.
- `raveldis_render_preview.py` — Render preview PNG cepat memakai `BLENDER_WORKBENCH`.
- `raveldis_asset_manifest.py` — Penulis manifest JSON terstruktur.
- `raveldis_poc_assets.py` — Generator 3 aset bukti konsep (`ASSET-01` Peti kayu, `ASSET-02` Batu kapur + LOD, `ASSET-03` Pagar modular).

## Cara Menjalankan
```powershell
& "C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" --background --python tools\blender\raveldis_poc_assets.py
```
