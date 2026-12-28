"""Check Unity release archives in place without extracting files."""
import argparse
from pathlib import Path
from zipfile import BadZipFile, ZipFile

WINDOWS = (
    "Raveldis.exe",
    "Raveldis_Data/Managed/Raveldis.P1.dll",
    "Raveldis_Data/level0",
    "UnityPlayer.dll",
    "Raveldis_Data/globalgamemanagers",
    "Raveldis_Data/Managed/Assembly-CSharp.dll",
    "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll",
)
ANDROID = (
    "AndroidManifest.xml",
    "lib/arm64-v8a/libil2cpp.so",
    "lib/arm64-v8a/libunity.so",
)


def verify(path, required):
    seen = set()
    missing = set(required)
    with ZipFile(path) as archive:
        for entry in archive.infolist():
            name = entry.orig_filename
            parts = name.removesuffix("/").split("/")
            if ("\x00" in name or "\\" in name or ":" in name
                    or any(p in ("", ".", "..") or p.endswith((" ", ".")) for p in parts)):
                raise ValueError("unsafe archive path")
            folders = parts if entry.is_dir() else parts[:-1]
            if any("donotship" in p.casefold() for p in folders):
                raise ValueError("DoNotShip folder")
            # Android resource names can differ by case inside the APK.
            path_key = "/".join(parts)
            key = (path_key if required == ANDROID and name.startswith("res/")
                   else path_key.casefold())
            if key in seen:
                raise ValueError("duplicate archive path")
            seen.add(key)
            if name in missing:
                if not entry.file_size:
                    raise ValueError("empty " + name)
                missing.remove(name)

        if missing:
            raise ValueError("missing " + ", ".join(sorted(missing)))
        # Reading every member to EOF verifies CRCs, including optional files.
        for entry in archive.infolist():
            with archive.open(entry) as stream:
                while stream.read(1024 * 1024):
                    pass


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("WINDOWS_ZIP", type=Path)
    parser.add_argument("ANDROID_APK", type=Path)
    args = parser.parse_args()
    failed = False
    for label, path, required in (("Windows", args.WINDOWS_ZIP, WINDOWS),
                                  ("Android", args.ANDROID_APK, ANDROID)):
        try:
            verify(path, required)
        except Exception as exc:
            # Decoders may raise format-specific errors for corrupt input.
            reason = str(exc) if type(exc) is ValueError else type(exc).__name__
            if isinstance(exc, BadZipFile):
                reason = "CRC mismatch" if "CRC" in str(exc) else "invalid ZIP"
            print(f"{label} FAIL - {reason}")
            failed = True
        else:
            print(f"{label} PASS")
    return int(failed)


if __name__ == "__main__":
    raise SystemExit(main())
