import json
import math
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from median_observations import (
    EXPECTED_HEADERS,
    compute_median,
    format_summary_json,
    normalize_zero,
    summarize_file,
)
from validate_observations import validate_file

ROOT = Path(__file__).resolve().parent
MEDIAN_SCRIPT = ROOT / "median_observations.py"
VALIDATOR_SCRIPT = ROOT / "validate_observations.py"
TEMPLATE_CSV = ROOT / "observasi.csv"
HEADER_LINE = ",".join(EXPECTED_HEADERS)


def make_row(row_id="P01", detik_tujuan="10.0", detik_seberang="20.0", hambatan="tidak ada"):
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
        "lancar",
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


class MedianObservationsTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(tmp.cleanup)
        self.tmp_dir = Path(tmp.name)

    def run_cli(self, script, *args):
        return subprocess.run(
            [sys.executable, "-B", str(script), *args],
            cwd=ROOT,
            capture_output=True,
            text=True,
            timeout=10,
        )

    def write_bytes(self, name, payload):
        target = self.tmp_dir / name
        target.write_bytes(payload)
        return target

    def test_odd_and_even_samples(self):
        # Odd (3 samples): detik_tujuan = [30, 10, 20] -> 20.0
        # Even (2 samples): detik_sampai_seberang = [40, 10] -> (10+40)/2 = 25.0 (row 3 empty)
        rows = [
            HEADER_LINE,
            csv_join(make_row("P01", "30", "40")),
            csv_join(make_row("P02", "10", "10")),
            csv_join(make_row("P03", "20", "")),
        ]
        path = self.write_bytes("odd_even.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(MEDIAN_SCRIPT, str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stderr, "")
        data = json.loads(res.stdout)
        self.assertEqual(data["observations"], 3)
        self.assertEqual(data["columns"]["detik_tujuan"], {"median": 20.0, "samples": 3})
        self.assertEqual(data["columns"]["detik_sampai_seberang"], {"median": 25.0, "samples": 2})

        # Even (4 samples) with fractional average
        rows_even = [
            HEADER_LINE,
            csv_join(make_row("P01", "1.0", "2.0")),
            csv_join(make_row("P02", "2.0", "4.0")),
            csv_join(make_row("P03", "3.0", "6.0")),
            csv_join(make_row("P04", "4.0", "9.0")),
        ]
        path_even = self.write_bytes("even4.csv", ("\n".join(rows_even) + "\n").encode("utf-8"))
        res_even = self.run_cli(MEDIAN_SCRIPT, str(path_even))
        self.assertEqual(res_even.returncode, 0, res_even)
        self.assertEqual(res_even.stderr, "")
        data_even = json.loads(res_even.stdout)
        self.assertEqual(data_even["observations"], 4)
        self.assertEqual(data_even["columns"]["detik_tujuan"], {"median": 2.5, "samples": 4})
        self.assertEqual(data_even["columns"]["detik_sampai_seberang"], {"median": 5.0, "samples": 4})

    def test_single_sample(self):
        rows = [
            HEADER_LINE,
            csv_join(make_row("P01", "17.25", "   ")),
        ]
        path = self.write_bytes("single.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(MEDIAN_SCRIPT, str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stderr, "")
        data = json.loads(res.stdout)
        self.assertEqual(data["observations"], 1)
        self.assertEqual(data["columns"]["detik_tujuan"], {"median": 17.25, "samples": 1})
        self.assertEqual(data["columns"]["detik_sampai_seberang"], {"median": None, "samples": 0})

    def test_duplicate_values(self):
        rows = [
            HEADER_LINE,
            csv_join(make_row("P01", "15", "30")),
            csv_join(make_row("P02", "15", "30")),
            csv_join(make_row("P03", "15", "50")),
            csv_join(make_row("P04", "40", "50")),
        ]
        path = self.write_bytes("dup_vals.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(MEDIAN_SCRIPT, str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stderr, "")
        data = json.loads(res.stdout)
        self.assertEqual(data["columns"]["detik_tujuan"], {"median": 15.0, "samples": 4})
        self.assertEqual(data["columns"]["detik_sampai_seberang"], {"median": 40.0, "samples": 4})

    def test_negative_zero_normalized_to_positive_zero(self):
        self.assertEqual(math.copysign(1.0, normalize_zero(-0.0)), 1.0)
        self.assertEqual(math.copysign(1.0, compute_median([-0.0])), 1.0)
        self.assertEqual(math.copysign(1.0, compute_median([-0.0, -0.0])), 1.0)

        rows = [
            HEADER_LINE,
            csv_join(make_row("P01", "-0.0", "-0.0")),
            csv_join(make_row("P02", "-0.0", "0.0")),
        ]
        path = self.write_bytes("neg_zero.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res = self.run_cli(MEDIAN_SCRIPT, str(path))
        self.assertEqual(res.returncode, 0, res)
        self.assertEqual(res.stderr, "")
        self.assertNotIn("-0.0", res.stdout)
        data = json.loads(res.stdout)
        self.assertEqual(math.copysign(1.0, data["columns"]["detik_tujuan"]["median"]), 1.0)
        self.assertEqual(math.copysign(1.0, data["columns"]["detik_sampai_seberang"]["median"]), 1.0)
        self.assertEqual(data["columns"]["detik_tujuan"], {"median": 0.0, "samples": 2})
        self.assertEqual(data["columns"]["detik_sampai_seberang"], {"median": 0.0, "samples": 2})

    def test_header_only_and_template_csv(self):
        res_tpl = self.run_cli(MEDIAN_SCRIPT, str(TEMPLATE_CSV))
        self.assertEqual(res_tpl.returncode, 0, res_tpl)
        self.assertEqual(res_tpl.stderr, "")
        expected = {
            "observations": 0,
            "columns": {
                "detik_tujuan": {"median": None, "samples": 0},
                "detik_sampai_seberang": {"median": None, "samples": 0},
            },
        }
        self.assertEqual(json.loads(res_tpl.stdout), expected)

        # Header-only with UTF-8 BOM and blank physical lines
        bom_path = self.write_bytes("bom_header_only.csv", f"\ufeff\n{HEADER_LINE}\r\n\r\n".encode("utf-8"))
        res_bom = self.run_cli(MEDIAN_SCRIPT, str(bom_path))
        self.assertEqual(res_bom.returncode, 0, res_bom)
        self.assertEqual(res_bom.stderr, "")
        self.assertEqual(json.loads(res_bom.stdout), expected)

    def test_empty_file_follows_validator_rules(self):
        empty_path = self.write_bytes("empty.csv", b"")
        res = self.run_cli(MEDIAN_SCRIPT, str(empty_path))
        self.assertEqual(res.returncode, 1, res)
        self.assertEqual(res.stdout, "")
        self.assertIn("line 1: header_missing", res.stderr)

        blank_only = self.write_bytes("blank_only.csv", b"\n\r\n")
        res_blank = self.run_cli(MEDIAN_SCRIPT, str(blank_only))
        self.assertEqual(res_blank.returncode, 1, res_blank)
        self.assertEqual(res_blank.stdout, "")
        self.assertIn("line 1: header_missing", res_blank.stderr)

    def test_malformed_and_invalid_inputs_exit_1_stderr_only(self):
        # Malformed quote
        bad_quote = self.write_bytes(
            "bad_quote.csv",
            f'{HEADER_LINE}\n"P01"SECRET_QUOTE_BAD,rc2\n'.encode("utf-8"),
        )
        res_q = self.run_cli(MEDIAN_SCRIPT, str(bad_quote))
        self.assertEqual(res_q.returncode, 1, res_q)
        self.assertEqual(res_q.stdout, "")
        self.assertIn("line 2: csv_malformed", res_q.stderr)
        self.assertNotIn("SECRET_QUOTE_BAD", res_q.stdout + res_q.stderr)

        # Wrong row width
        bad_width = self.write_bytes("bad_width.csv", f"{HEADER_LINE}\nP01,only_two\n".encode("utf-8"))
        res_w = self.run_cli(MEDIAN_SCRIPT, str(bad_width))
        self.assertEqual(res_w.returncode, 1, res_w)
        self.assertEqual(res_w.stdout, "")
        self.assertIn("line 2: row_width_mismatch", res_w.stderr)

        # Duplicate ID
        dup_id = self.write_bytes(
            "dup_id.csv",
            "\n".join([HEADER_LINE, csv_join(make_row("P01")), csv_join(make_row(" p01 "))]).encode("utf-8"),
        )
        res_d = self.run_cli(MEDIAN_SCRIPT, str(dup_id))
        self.assertEqual(res_d.returncode, 1, res_d)
        self.assertEqual(res_d.stdout, "")
        self.assertIn("line 3 id: id_duplicate", res_d.stderr)

        # Negative seconds, comma decimal, underscore
        for bad_val in ("-0.5", "12,5", "1_000", "NA"):
            with self.subTest(bad_val=bad_val):
                bad_sec = self.write_bytes(
                    f"bad_{bad_val.replace(',', 'c')}.csv",
                    "\n".join([HEADER_LINE, csv_join(make_row("P01", bad_val, "10"))]).encode("utf-8"),
                )
                res_s = self.run_cli(MEDIAN_SCRIPT, str(bad_sec))
                self.assertEqual(res_s.returncode, 1, res_s)
                self.assertEqual(res_s.stdout, "")
                self.assertIn("line 2 detik_tujuan: invalid_seconds", res_s.stderr)

    def test_non_finite_inputs_and_non_finite_computed_median(self):
        # Direct helper rejection of NaN, +Inf, -Inf, and overflowed even median
        for bad_seq in ([float("nan")], [float("inf")], [float("-inf")], [1e308, 1e308]):
            with self.subTest(bad_seq=bad_seq):
                with self.assertRaises(ValueError):
                    compute_median(bad_seq)

        # CSV literal NaN and Infinity rejected by validator
        for bad_lit in ("NaN", "inf", "-inf", "Infinity"):
            with self.subTest(bad_lit=bad_lit):
                path = self.write_bytes(
                    f"nonfinite_{bad_lit}.csv",
                    "\n".join([HEADER_LINE, csv_join(make_row("P01", bad_lit, "10"))]).encode("utf-8"),
                )
                res = self.run_cli(MEDIAN_SCRIPT, str(path))
                self.assertEqual(res.returncode, 1, res)
                self.assertEqual(res.stdout, "")
                self.assertIn("line 2 detik_tujuan: invalid_seconds", res.stderr)

        # Two individually finite huge decimals whose even median overflows float to Infinity
        huge = "1" + ("0" * 308)
        overflow_rows = [
            HEADER_LINE,
            csv_join(make_row("P01", huge, "10")),
            csv_join(make_row("P02", huge, "20")),
        ]
        overflow_path = self.write_bytes(
            "overflow_median.csv",
            ("\n".join(overflow_rows) + "\n").encode("utf-8"),
        )
        res_ov = self.run_cli(MEDIAN_SCRIPT, str(overflow_path))
        self.assertEqual(res_ov.returncode, 1, res_ov)
        self.assertEqual(res_ov.stdout, "")
        self.assertIn("non_finite_result", res_ov.stderr)

    def test_json_determinism_and_stdout_stderr_separation(self):
        rows = [
            HEADER_LINE,
            csv_join(make_row("P01", "5.5", "30.0", hambatan="baris 1\n\nbaris 3")),
            csv_join(make_row("P02", "15.5", "10.0")),
        ]
        path = self.write_bytes("det.csv", ("\n".join(rows) + "\n").encode("utf-8"))
        res1 = self.run_cli(MEDIAN_SCRIPT, str(path))
        res2 = self.run_cli(MEDIAN_SCRIPT, str(path))
        self.assertEqual(res1.returncode, 0)
        self.assertEqual(res2.returncode, 0)
        self.assertEqual(res1.stderr, "")
        self.assertEqual(res2.stderr, "")
        self.assertEqual(res1.stdout, res2.stdout)

        _, _, summary = summarize_file(path)
        self.assertEqual(res1.stdout, format_summary_json(summary) + "\n")
        # Keys must be sorted deterministically (columns before observations; detik_sampai_seberang before detik_tujuan)
        self.assertLess(res1.stdout.index('"columns"'), res1.stdout.index('"observations"'))
        self.assertLess(res1.stdout.index('"detik_sampai_seberang"'), res1.stdout.index('"detik_tujuan"'))

    def test_exit_code_2_io_and_arguments_no_leak(self):
        missing_sentinel = "SECRET_MEDIAN_MISSING_9191"
        res_missing = self.run_cli(MEDIAN_SCRIPT, str(self.tmp_dir / f"{missing_sentinel}.csv"))
        self.assertEqual(res_missing.returncode, 2, res_missing)
        self.assertEqual(res_missing.stdout, "")
        self.assertIn("io_not_found", res_missing.stderr)
        self.assertNotIn(missing_sentinel, res_missing.stdout + res_missing.stderr)

        res_no_args = self.run_cli(MEDIAN_SCRIPT)
        self.assertEqual(res_no_args.returncode, 2, res_no_args)
        self.assertEqual(res_no_args.stdout, "")
        self.assertEqual(res_no_args.stderr.strip(), "argument_error")

        flag_sentinel = "SECRET_MEDIAN_FLAG_8282"
        res_flag = self.run_cli(MEDIAN_SCRIPT, f"--{flag_sentinel}")
        self.assertEqual(res_flag.returncode, 2, res_flag)
        self.assertEqual(res_flag.stdout, "")
        self.assertEqual(res_flag.stderr.strip(), "argument_error")
        self.assertNotIn(flag_sentinel, res_flag.stdout + res_flag.stderr)

    def test_existing_validator_regression_compatibility(self):
        # Verify validate_observations.py CLI and validate_file() API remain 100% compatible
        res_ok = self.run_cli(VALIDATOR_SCRIPT, str(TEMPLATE_CSV))
        self.assertEqual(res_ok.returncode, 0, res_ok)
        self.assertEqual(res_ok.stdout, "OK rows=0\n")
        self.assertEqual(res_ok.stderr, "")

        code, diags, count = validate_file(TEMPLATE_CSV)
        self.assertEqual((code, diags, count), (0, [], 0))

        bad_path = self.write_bytes(
            "validator_reg_bad.csv",
            "\n".join([HEADER_LINE, csv_join(make_row("P01", "-2.0", "10"))]).encode("utf-8"),
        )
        res_bad = self.run_cli(VALIDATOR_SCRIPT, str(bad_path))
        self.assertEqual(res_bad.returncode, 1, res_bad)
        self.assertEqual(res_bad.stdout, "")
        self.assertIn("line 2 detik_tujuan: invalid_seconds", res_bad.stderr)

        res_miss = self.run_cli(VALIDATOR_SCRIPT, str(self.tmp_dir / "absent_reg.csv"))
        self.assertEqual(res_miss.returncode, 2, res_miss)
        self.assertEqual(res_miss.stdout, "")
        self.assertIn("io_not_found", res_miss.stderr)


if __name__ == "__main__":
    unittest.main()
