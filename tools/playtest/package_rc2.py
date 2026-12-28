"""Package an existing P1.2 RC2 build without changing Unity outputs."""
import argparse
import hashlib
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
PREFIX = "Raveldis-P1.2-RC2"


def package(source, dest):
    dest = dest.resolve()
    source = source.resolve()
    if dest.exists() or source in dest.parents:
        raise ValueError("Choose a new folder outside the source tree")
    windows = source / "Windows/rc2-final"
    android = source / "Android/rc2-final/Raveldis.apk"
    dest.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=dest.parent) as scratch:
        stage = Path(scratch) / "package"
        stage.mkdir()
        archive = stage / (PREFIX + "-Windows.zip")
        apk = stage / (PREFIX + "-Android-arm64.apk")
        with ZipFile(archive, "x", ZIP_DEFLATED, compresslevel=5) as z:
            for f in sorted(windows.rglob("*")):
                rel = f.relative_to(windows)
                if "donotship" in rel.as_posix().lower():
                    continue
                if f.is_symlink() or windows not in f.resolve().parents:
                    raise ValueError("Unexpected link in build")
                if f.is_file() and f.suffix.lower() not in (".pdb", ".log"):
                    z.write(f, rel.as_posix())
            z.write(HERE / "MULAI.txt", "MULAI.txt")
        shutil.copyfile(android, apk)
        subprocess.run([sys.executable, str(HERE / "verify_rc2.py"),
                        str(archive), str(apk)], check=True)
        with ZipFile(archive) as z:
            for key in ("Raveldis_Data/Managed/Raveldis.P1.dll", "Raveldis_Data/level0"):
                if not z.getinfo(key).file_size:
                    raise ValueError(key)
        notes = stage / "Pendamping"
        notes.mkdir()
        shutil.copyfile(HERE / "observasi.csv", notes / "observasi.csv")
        shutil.copyfile(HERE.parents[1] / "docs/engineering/p1.2-rc2-playtest.md",
                        notes / "Panduan.md")
        lines = []
        for f in sorted(stage.rglob("*")):
            if f.is_file():
                with f.open("rb") as stream:
                    digest = hashlib.file_digest(stream, "sha256").hexdigest()
                lines.append(f"{digest}  {f.relative_to(stage).as_posix()}\n")
        (stage / "SHA256SUMS.txt").write_text("".join(lines), encoding="utf-8")
        stage.rename(dest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("dest", type=Path)
    args = parser.parse_args()
    package(args.source, args.dest)
