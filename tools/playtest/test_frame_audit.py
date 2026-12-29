import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from frame_audit import audit


class FrameAuditTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        (self.root / "summary.csv").write_text(
            "run_tag,resolution,samples,worst_ms,focus_lost\nT,960x540,3,800,0\n")
        (self.root / "T-memory.csv").write_text(
            "label,go_count\npost_warmup,280\nend,351\n")

    def check_rows(self, text):
        (self.root / "T-frames.csv").write_text("frame_index,frame_ms\n" + text)
        return audit(self.root)

    def test_first_and_later(self):
        r = self.check_rows("0,800\n1,33\n2,78\n")
        self.assertEqual((r["first_ms"], r["later_max_ms"], r["later_over_33"]),
                         (800, 78, 1))

    def test_late_peak(self):
        r = self.check_rows("0,4\n1,800\n2,50\n")
        self.assertEqual(r["later_over_33"], 2)

    def test_incomplete_or_invalid(self):
        for rows in ["0,800\n1,3\n", "0,800\n2,3\n3,4\n",
                     "0,800\n1,nan\n2,3\n", "0,3\n1,4\n2,5\n"]:
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                self.check_rows(rows)
