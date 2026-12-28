import subprocess
import sys
import tempfile
import unittest
import warnings
from pathlib import Path
from zipfile import BadZipFile, ZipFile

from verify_rc2 import ANDROID, WINDOWS, verify

ROOT = Path(__file__).resolve().parent


def make(path, names, empty=None):
    with ZipFile(path, "w") as archive:
        for name in names:
            archive.writestr(name, b"" if name == empty or name.endswith("/") else b"data")


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(tmp.cleanup)
        self.win = Path(tmp.name) / "synthetic.zip"
        self.apk = Path(tmp.name) / "synthetic.apk"
        make(self.win, WINDOWS)
        make(self.apk, ANDROID)

    def cli(self, expected):
        result = subprocess.run(
            [sys.executable, "-B", str(ROOT / "verify_rc2.py"), self.win, self.apk],
            cwd=self.win.parent, capture_output=True, text=True, timeout=10)
        self.assertEqual(result.returncode, expected, result)
        self.assertEqual(result.stderr, "")
        return result.stdout

    def test_valid_cli_no_extraction(self):
        self.assertEqual(self.cli(0), "Windows PASS\nAndroid PASS\n")
        self.assertEqual(set(self.win.parent.iterdir()), {self.win, self.apk})

    def test_missing_and_empty(self):
        for path, required in ((self.win, WINDOWS), (self.apk, ANDROID)):
            for name in required:
                with self.subTest(name=name):
                    make(path, [n for n in required if n != name])
                    with self.assertRaisesRegex(ValueError, "missing"):
                        verify(path, required)
                    make(path, required, empty=name)
                    with self.assertRaisesRegex(ValueError, "empty"):
                        verify(path, required)

    def test_wrong_layout(self):
        make(self.win, ["nested/" + n for n in WINDOWS])
        make(self.apk, [n.replace("arm64-v8a", "x86") for n in ANDROID])
        output = self.cli(1)
        self.assertIn("Windows FAIL", output)
        self.assertIn("Android FAIL", output)

    def test_unsafe_and_debug_paths(self):
        for extra in ("../file", "a/../b", "a/./b", "/root", "C:/x", "a//b",
                      r"a\..\b", "DoNotShip/", "nested/Game_BurstDebugInformation_DoNotShip/a"):
            with self.subTest(extra=extra):
                make(self.win, WINDOWS + (extra,))
                with self.assertRaises(ValueError):
                    verify(self.win, WINDOWS)

    def test_duplicates(self):
        for name in ("AndroidManifest.xml", "androidmanifest.xml"):
            with warnings.catch_warnings():
                warnings.simplefilter("ignore", UserWarning)
                make(self.apk, ANDROID + (name,))
            with self.assertRaisesRegex(ValueError, "duplicate"):
                verify(self.apk, ANDROID)

    def test_resource_case(self):
        make(self.apk, ANDROID + ("res/GR.xml", "res/gR.xml"))
        verify(self.apk, ANDROID)
        make(self.win, WINDOWS + ("res/GR.xml", "res/gR.xml"))
        with self.assertRaisesRegex(ValueError, "duplicate"):
            verify(self.win, WINDOWS)

    def test_optional_member_crc(self):
        with ZipFile(self.apk, "a") as archive:
            archive.writestr("extra", b"unique-payload")
        self.apk.write_bytes(self.apk.read_bytes().replace(b"unique-payload", b"broken-payload"))
        with self.assertRaisesRegex(BadZipFile, "CRC"):
            verify(self.apk, ANDROID)
        self.assertIn("Android FAIL - CRC mismatch", self.cli(1))

    def test_invalid_archive(self):
        self.win.write_bytes(b"invalid")
        self.assertIn("Windows FAIL", self.cli(1))


if __name__ == "__main__":
    unittest.main()
