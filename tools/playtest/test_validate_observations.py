import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from validate_observations import EXPECTED_HEADERS, is_valid_optional_seconds, validate_file

ROOT = Path(__file__).resolve().parent
SCRIPT = ROOT / "validate_observations.py"
TEMPLATE_CSV = ROOT / "observasi.csv"
HEADER_LINE = ",".join(EXPECTED_HEADERS)


def make_row(
    row_id="P01",
    detik_tujuan="12.5",
    detik_seberang="45.0",
    hambatan="tidak ada",
    ucapan="lancar",
):
    values = [
        row_id,
        "p1.2-rc2",
        "Windows",
        "KB+Mouse",
        "kincir",
        detik_tujuan,
        "jembatan",
        detik_seberang,
        "0",
        "batu",
        "tidak",
        "ya",
        "tidak",
        hambatan,
        ucapan,
        "kincir",
    ]
    assert len(values) == len(EXPECTED_HEADERS)
    return values


def csv_join(fields):
    escaped = []
    for field in fields:
        if any(ch in field for ch in (",", '"', "\n", "\r")):
            escaped.append('"' + field.replace('"', '""') + '"')
        else:
            escaped.append(field)
    return ",".join(escaped)


class ValidateObservationsTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(tmp.cleanup)
        self.tmp_dir = Path(tmp.name)

    def run_cli(self, *args):
        return subprocess.run(
            [sys.executable, "-B", str(SCRIPT), *args],
            cwd=ROOT,
            capture_output=True,
            text=True,
            timeout=10,
        )

    def write_bytes(self, name, payload):
        target = self.tmp_dir / name
        target.write_bytes(payload)
        return target

    def test_template_csv_valid_and_read_only(self):
        before = TEMPLATE_CSV.read_bytes()
        res = self.run_cli(str(TEMPLATE_CSV))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stdout, "OK rows=0\n")
        self.assertEqual(res.stderr, "")
        self.assertEqual(TEMPLATE_CSV.read_bytes(), before)

    def test_header_only_and_empty_physical_lines(self):
        content = f"\n\n{HEADER_LINE}\r\n\r\n\n"
        path = self.write_bytes("header_only.csv", content.encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stdout, "OK rows=0\n")
        self.assertEqual(res.stderr, "")

    def test_utf8_bom_and_valid_seconds(self):
        rows = [
            HEADER_LINE,
            csv_join(make_row(row_id="P01", detik_tujuan="", detik_seberang="   ")),
            csv_join(make_row(row_id="P02", detik_tujuan="-0.0", detik_seberang="0")),
            csv_join(make_row(row_id="P03", detik_tujuan="0.25", detik_seberang="120.75")),
        ]
        payload = ("\ufeff" + "\n".join(rows) + "\n").encode("utf-8")
        path = self.write_bytes("bom_valid.csv", payload)
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stdout, "OK rows=3\n")
        self.assertEqual(res.stderr, "")

    def test_quoted_multiline_and_physical_line_numbers(self):
        sentinel = "SENTINEL_MULTILINE_NOTE_991"
        multiline_row = csv_join(
            make_row(
                row_id="P01",
                detik_tujuan="10.5",
                detik_seberang="33.0",
                hambatan=f"baris 1 {sentinel}\n\nbaris 3",
            )
        )
        bad_row = csv_join(make_row(row_id="P02", detik_tujuan="-1.5"))
        # Line 1: header
        # Line 2: empty physical line
        # Lines 3-5: quoted multiline P01
        # Line 6: empty physical line
        # Line 7: bad_row P02
        content = f"{HEADER_LINE}\n\n{multiline_row}\n\n{bad_row}\n"
        path = self.write_bytes("multiline.csv", content.encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 7 detik_tujuan: invalid_seconds", res.stderr)
        self.assertNotIn(sentinel, res.stdout + res.stderr)
        self.assertNotIn("P02", res.stdout + res.stderr)
        self.assertNotIn("-1.5", res.stdout + res.stderr)

    def test_duplicate_and_empty_ids_casefold_strip_no_leak(self):
        sentinel_a = "SENTINEL_PLAYER_ALPHA_42"
        sentinel_b = "SENTINEL_PLAYER_BETA_84"
        rows = [
            HEADER_LINE,
            csv_join(make_row(row_id=f"  {sentinel_a}  ")),
            csv_join(make_row(row_id=sentinel_a.lower())),
            csv_join(make_row(row_id="   ", ucapan=sentinel_b)),
            csv_join(make_row(row_id="Straße")),
            csv_join(make_row(row_id="STRASSE")),
        ]
        path = self.write_bytes("dups.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 3 id: id_duplicate", res.stderr)
        self.assertIn("line 4 id: id_empty", res.stderr)
        self.assertIn("line 6 id: id_duplicate", res.stderr)
        combined = res.stdout + res.stderr
        for secret in (sentinel_a, sentinel_a.lower(), sentinel_b, "Straße", "STRASSE", path.name):
            self.assertNotIn(secret, combined)

    def test_seconds_edge_cases_and_no_leak(self):
        for good in ("", " ", "\t", "0", "0.0", "-0.0", "-0.00", "0.5", "12", "12.345", ".5", "5."):
            with self.subTest(good=good):
                self.assertTrue(is_valid_optional_seconds(good))

        bad_values = (
            "NaN",
            "nan",
            "inf",
            "-inf",
            "Infinity",
            "12,5",
            "1_000",
            "1_2.3",
            "-0.1",
            "-1",
            "-0.00000000000000000001",
            "NA",
            "1e2",
            "9" * 400,
            "SENTINEL_BAD_SECONDS_777",
        )
        for bad in bad_values:
            with self.subTest(bad=bad):
                self.assertFalse(is_valid_optional_seconds(bad))

        rows = [HEADER_LINE]
        for idx, bad in enumerate(bad_values, start=1):
            rows.append(csv_join(make_row(row_id=f"P{idx:02d}", detik_tujuan=bad, detik_seberang=bad)))
        path = self.write_bytes("bad_seconds.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 2 detik_tujuan: invalid_seconds", res.stderr)
        self.assertIn("line 2 detik_sampai_seberang: invalid_seconds", res.stderr)
        combined = res.stdout + res.stderr
        self.assertNotIn("SENTINEL_BAD_SECONDS_777", combined)
        self.assertNotIn("NaN", combined)
        self.assertNotIn("Infinity", combined)

    def test_header_mismatch_order_width_and_empty_file_no_leak(self):
        sentinel_hdr = "SENTINEL_HEADER_LEAK_555"
        wrong_headers = list(EXPECTED_HEADERS)
        wrong_headers[3] = sentinel_hdr
        path = self.write_bytes("bad_hdr.csv", (",".join(wrong_headers) + "\n").encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 1 input: header_mismatch", res.stderr)
        self.assertNotIn(sentinel_hdr, res.stdout + res.stderr)

        swapped = list(EXPECTED_HEADERS)
        swapped[0], swapped[1] = swapped[1], swapped[0]
        path_swap = self.write_bytes("swap_hdr.csv", (",".join(swapped) + "\n").encode("utf-8"))
        code, diags, _ = validate_file(path_swap)
        self.assertEqual(code, 1)
        self.assertEqual([(d.line, d.column, d.code) for d in diags], [
            (1, "id", "header_mismatch"),
            (1, "build", "header_mismatch"),
        ])

        short_hdr = self.write_bytes("short_hdr.csv", b"id,build\n")
        res_short = self.run_cli(str(short_hdr))
        self.assertEqual(res_short.returncode, 1)
        self.assertIn("line 1: header_width_mismatch", res_short.stderr)

        empty_file = self.write_bytes("empty.csv", b"\n\r\n")
        res_empty = self.run_cli(str(empty_file))
        self.assertEqual(res_empty.returncode, 1)
        self.assertIn("line 1: header_missing", res_empty.stderr)

    def test_row_width_mismatch_no_leak(self):
        sentinel = "SENTINEL_WIDTH_VAL_321"
        content = f"{HEADER_LINE}\nP01,{sentinel}\n"
        path = self.write_bytes("bad_width.csv", content.encode("utf-8"))
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 2: row_width_mismatch", res.stderr)
        self.assertNotIn(sentinel, res.stdout + res.stderr)

    def test_malformed_quote_strict_no_leak(self):
        sentinel_a = "SENTINEL_BAD_QUOTE_111"
        sentinel_b = "SENTINEL_UNCLOSED_QUOTE_222"

        bad_mid = self.write_bytes(
            "bad_mid_quote.csv",
            f'{HEADER_LINE}\n"P01"{sentinel_a},rc2\n'.encode("utf-8"),
        )
        res_mid = self.run_cli(str(bad_mid))
        self.assertEqual(res_mid.returncode, 1, res_mid)
        self.assertEqual(res_mid.stdout, "")
        self.assertIn("line 2: csv_malformed", res_mid.stderr)
        self.assertNotIn(sentinel_a, res_mid.stdout + res_mid.stderr)

        unclosed = self.write_bytes(
            "unclosed_quote.csv",
            f'{HEADER_LINE}\n"P01,{sentinel_b}\nsecond line'.encode("utf-8"),
        )
        res_unclosed = self.run_cli(str(unclosed))
        self.assertEqual(res_unclosed.returncode, 1, res_unclosed)
        self.assertEqual(res_unclosed.stdout, "")
        self.assertIn("line 2: csv_malformed", res_unclosed.stderr)
        self.assertNotIn(sentinel_b, res_unclosed.stdout + res_unclosed.stderr)

    def test_invalid_utf8_no_leak(self):
        sentinel = b"SENTINEL_RAW_UTF8_666"
        path = self.write_bytes(
            "bad_utf8.csv",
            HEADER_LINE.encode("utf-8") + b"\n" + sentinel + b"\xff\xfe\n",
        )
        res = self.run_cli(str(path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 2: invalid_utf8", res.stderr)
        self.assertNotIn(sentinel.decode("ascii"), res.stdout + res.stderr)

    def test_missing_path_directory_and_bad_args_privacy_sentinel(self):
        missing_sentinel = "SENTINEL_MISSING_PATH_9090"
        missing_path = self.tmp_dir / f"{missing_sentinel}.csv"
        res_missing = self.run_cli(str(missing_path))
        self.assertEqual(res_missing.returncode, 2, res_missing)
        self.assertEqual(res_missing.stdout, "")
        self.assertIn("io_not_found", res_missing.stderr)
        self.assertNotIn(missing_sentinel, res_missing.stdout + res_missing.stderr)

        dir_sentinel = "SENTINEL_DIR_PATH_8080"
        sub_dir = self.tmp_dir / dir_sentinel
        sub_dir.mkdir()
        res_dir = self.run_cli(str(sub_dir))
        self.assertEqual(res_dir.returncode, 2, res_dir)
        self.assertEqual(res_dir.stdout, "")
        self.assertIn("io_", res_dir.stderr)
        self.assertNotIn(dir_sentinel, res_dir.stdout + res_dir.stderr)

        res_no_args = self.run_cli()
        self.assertEqual(res_no_args.returncode, 2, res_no_args)
        self.assertEqual(res_no_args.stdout, "")
        self.assertEqual(res_no_args.stderr.strip(), "argument_error")

        arg_sentinel = "SENTINEL_EXTRA_ARG_7070"
        res_extra = self.run_cli(str(TEMPLATE_CSV), arg_sentinel)
        self.assertEqual(res_extra.returncode, 2, res_extra)
        self.assertEqual(res_extra.stdout, "")
        self.assertEqual(res_extra.stderr.strip(), "argument_error")
        self.assertNotIn(arg_sentinel, res_extra.stdout + res_extra.stderr)

        flag_sentinel = "SENTINEL_BAD_FLAG_6060"
        res_flag = self.run_cli(f"--{flag_sentinel}=1")
        self.assertEqual(res_flag.returncode, 2, res_flag)
        self.assertEqual(res_flag.stdout, "")
        self.assertEqual(res_flag.stderr.strip(), "argument_error")
        self.assertNotIn(flag_sentinel, res_flag.stdout + res_flag.stderr)


if __name__ == "__main__":
    unittest.main()
