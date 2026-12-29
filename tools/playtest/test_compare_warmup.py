import csv
import tempfile
import unittest
from pathlib import Path

if __package__:
    from .compare_warmup import compare
else:
    from compare_warmup import compare


class ComparisonTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent)
        self.addCleanup(tmp.cleanup)
        self.paths = [Path(tmp.name) / name for name in "abcd"]
        for i in range(4):
            self.write(i)

    def write(self, i, frames=None, warmup=None, duration=10, log=True, **changes):
        path = self.paths[i]
        path.mkdir(exist_ok=True)
        tag = path.name
        frames = frames or [3379, 33, 34, 54] + [10] * 650
        row = dict(run_tag=tag, scenario_id="PERF-08", scenario="Mixed", resolution="960x540",
                   preset="Original", preset_desc="Original (test)", cap_fps=0, vsync=0,
                   samples=len(frames), worst_ms=max(frames), focus_lost=0, gpu_api="D3D11")
        row.update(changes)
        with (path / "summary.csv").open("w", newline="", encoding="utf-8") as f:
            writer = csv.DictWriter(f, fieldnames=row)
            writer.writeheader()
            writer.writerow(row)
        (path / f"{tag}-frames.csv").write_text(
            "frame_index,frame_ms\n" + "".join(f"{n},{v}\n" for n, v in enumerate(frames)))
        (path / f"{tag}-memory.csv").write_text("label,go_count\npost_warmup,2\nend,2\n")
        logfile = path / "player.log"
        if not log:
            logfile.unlink(missing_ok=True)
            return
        if warmup is None:
            warmup = 2 if i < 2 else 5
        logfile.write_text(
            "[RAVELDIS_PERF] Started {run_tag} | {scenario_id} ({scenario}) | "
            "{resolution} | capFps={cap_fps} | preset={preset_desc} | ".format_map(row)
            + f"warmup={warmup}s | duration={duration}s\n")

    def check(self):
        return compare(self.paths[:2], self.paths[2:])

    def test_separate_spikes(self):
        run = self.check()[0]
        self.assertEqual(run["first_ms"], 3379)
        self.assertEqual(run["spikes"], [(2, 34), (3, 54)])
        self.assertEqual(run["seconds"], 10)
        self.assertEqual(run["logged"], (2, 10))

    def test_metadata_and_focus(self):
        for key, value in dict(scenario_id="PERF-02", scenario="Other", resolution="1x1",
                               preset="Low", cap_fps=60, gpu_api="Vulkan", focus_lost=1,
                               samples=42, vsync=1).items():
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.write(0, **{key: value})
                self.check()

    def test_group_size_and_duplicates(self):
        for paths in (self.paths[:1], self.paths[1:3]):
            with self.assertRaises(ValueError):
                compare(paths, self.paths[2:])

    def test_missing_log_and_five_percent_boundary(self):
        self.write(0, frames=[10] * 1050, log=False)
        self.assertIsNone(self.check()[0]["logged"])
        self.write(0, frames=[10] * 1051, log=False)
        with self.assertRaisesRegex(ValueError, "5%"):
            self.check()

    def test_wrong_log(self):
        for change in (dict(warmup=3), dict(warmup="bad"), dict(duration=20),
                       dict(duration=10.1), dict(warmup=0)):
            with self.subTest(change=change), self.assertRaises(ValueError):
                self.write(0, **change)
                self.check()

    def test_reversed_or_equal(self):
        with self.assertRaises(ValueError):
            compare(self.paths[2:], self.paths[:2])
        for i in (0, 1):
            self.write(i, warmup=5)
        with self.assertRaises(ValueError):
            self.check()

    def test_log_identity(self):
        log = self.paths[0] / "player.log"
        log.write_text(log.read_text().replace("Started a", "Started wrong"))
        with self.assertRaises(ValueError):
            self.check()


if __name__ == "__main__":
    unittest.main()